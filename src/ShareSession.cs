using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;

namespace ILink;

// A temporary, explicit transfer session. No access to desktop input, the
// system clipboard, or files outside the collection the user selected.
internal sealed class ShareSession : IAsyncDisposable
{
    internal record Outgoing(string Id,string Name,string Path,long Bytes);
    internal record Received(string Name,FileStream Stream);
    internal const int MaxUpload=256*1024*1024;
    internal const int TextLimit=65536;
    readonly object gate=new();
    readonly Dictionary<string,Outgoing> files=new();
    WebApplication? host;
    string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
    string sentText="",receivedText="";
    IPAddress? paired;
    Received? incoming;
    bool uploading,closed;
    long started;
    internal string Link {get;private set;}="";
    internal bool Paired {get{lock(gate)return paired!=null;}}
    internal string ReceivedText {get{lock(gate)return receivedText;}}
    internal Received? Inbox {get{lock(gate)return incoming;}}
    internal bool Uploading {get{lock(gate)return uploading;}}
    internal int SecondsLeft=>Math.Max(0,1200-(int)((Environment.TickCount64-started)/1000));
    internal Outgoing[] Offers {get{lock(gate)return files.Values.ToArray();}}
    internal static bool PrivateAddress(IPAddress address){
        var b=address.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    internal static IEnumerable<IPAddress> Addresses()=>NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
        .Select(n=>n.GetIPProperties()).Where(n=>n.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork))
        .SelectMany(n=>n.UnicastAddresses).Select(a=>a.Address).Where(PrivateAddress).Distinct();
    internal void Offer(string path){
        if(path.StartsWith(@"\\")||!Path.IsPathFullyQualified(path)||!File.Exists(path))throw new IOException("Choose a local file.");
        var info=new FileInfo(path);
        if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a local file rather than a link.");
        string id=Guid.NewGuid().ToString("N");
        var offer=new Outgoing(id,info.Name,info.FullName,info.Length);
        lock(gate){
            if(closed)throw new ObjectDisposedException(nameof(ShareSession));
            if(files.Values.Any(f=>f.Path==offer.Path))return;
            if(files.Count>=20)throw new IOException("Share up to 20 files at a time.");
            files.Add(id,offer);
        }
    }
    internal void ShareText(string text){
        if(Encoding.UTF8.GetByteCount(text)>TextLimit)throw new ArgumentException("Share up to 64 KB of text.");
        lock(gate)sentText=text;
    }
    internal void ClearOffers(){lock(gate){files.Clear();sentText="";}}
    internal void Discard(){lock(gate){incoming?.Stream.Dispose();incoming=null;}}
    internal void ClearText(){lock(gate)receivedText="";}

    internal async Task Start(IPAddress address){
        if(!PrivateAddress(address)&&!IPAddress.IsLoopback(address))throw new ArgumentException("Choose a local network.");
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[],ContentRootPath=AppContext.BaseDirectory});
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k=>{
            k.AddServerHeader=false;
            k.Limits.MaxRequestBodySize=MaxUpload;
            k.Limits.MaxConcurrentConnections=12;
            k.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);
            k.Listen(address,0,o=>o.Protocols=HttpProtocols.Http1);
        });
        host=builder.Build();
        host.Run(Handle);
        started=Environment.TickCount64;
        await host.StartAsync();
        Link=host.Urls.Single()+"/#"+key;
    }
    async Task Handle(HttpContext context){
        var r=context.Request;
        var resp=context.Response;
        var abort=context.RequestAborted;
        var h=resp.Headers;
        h.CacheControl="no-store";h["Referrer-Policy"]="same-origin";
        h["X-Content-Type-Options"]="nosniff";
        h["Content-Security-Policy"]="default-src 'none'; script-src 'self'; connect-src 'self'; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
        var peer=context.Connection.RemoteIpAddress;
        var endpoint=context.Connection.LocalIpAddress+":"+context.Connection.LocalPort;
        if(peer==null||(!PrivateAddress(peer)&&!IPAddress.IsLoopback(peer))||
           r.Host.Value!=endpoint||r.Headers.Origin.Count!=0&&r.Headers.Origin.ToString()!="http://"+endpoint){
            resp.StatusCode=403;return;
        }
        if(closed||SecondsLeft==0){resp.StatusCode=410;return;}
        string route=r.Path.Value??"";
        if(HttpMethods.IsGet(r.Method)&&route is "/" or "/share.js"){
            resp.ContentType=route=="/"?"text/html; charset=utf-8":"text/javascript; charset=utf-8";
            await resp.WriteAsync(route=="/"?SharePage.Html:SharePage.Script,abort);
            return;
        }
        string credential=r.Headers["X-iLink"].ToString();
        // A normal form submission gives Safari a native streaming download.
        bool download=route=="/download"&&HttpMethods.IsPost(r.Method);
        if(download){
            if(r.ContentLength is null or >512||r.ContentType!="application/x-www-form-urlencoded"){resp.StatusCode=400;return;}
            credential=(await r.ReadFormAsync(abort))["session"].ToString();
        }
        lock(gate){
            if(closed||credential.Length!=key.Length||!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(credential),Encoding.UTF8.GetBytes(key))||
                (paired==null&&route!="/state")||(paired!=null&&!peer.Equals(paired))){
                resp.StatusCode=403;return;
            }
            if(route=="/state"&&HttpMethods.IsGet(r.Method))paired??=peer;
        }
        if(route=="/state"&&HttpMethods.IsGet(r.Method)){
            object state;
            lock(gate)state=new {text=sentText,files=files.Values.Select(f=>new {id=f.Id,name=f.Name,bytes=f.Bytes}).ToArray(),busy=uploading||incoming!=null};
            await resp.WriteAsJsonAsync(state,abort);return;
        }
        if(!HttpMethods.IsPost(r.Method)){resp.StatusCode=405;return;}
        if(download){
            string id=r.Form["id"].ToString();
            Outgoing? entry;
            lock(gate)files.TryGetValue(id,out entry);
            if(entry==null){resp.StatusCode=404;return;}
            try{
                var info=new FileInfo(entry.Path);
                if(!info.Exists||info.Length!=entry.Bytes||(info.Attributes&FileAttributes.ReparsePoint)!=0){resp.StatusCode=410;return;}
                await Results.File(entry.Path,"application/octet-stream",entry.Name).ExecuteAsync(context);
            }catch(IOException) when(!resp.HasStarted){resp.StatusCode=410;}
            return;
        }
        if(route=="/text"){
            if(r.ContentLength is null or >TextLimit){resp.StatusCode=413;return;}
            using var reader=new StreamReader(r.Body,Encoding.UTF8);
            var text=await reader.ReadToEndAsync(abort);
            if(text.Contains('\0')){resp.StatusCode=400;return;}
            lock(gate)receivedText=text;
            resp.StatusCode=204;return;
        }
        if(route!="/upload"){resp.StatusCode=404;return;}
        if(r.ContentLength is null or >MaxUpload){resp.StatusCode=413;return;}
        string name=Uri.UnescapeDataString(r.Headers["X-File-Name"].ToString());
        if(name.Length is <1 or >240||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           name is "." or ".."||name.EndsWith('.')||name.EndsWith(' ')||name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)){
            resp.StatusCode=400;return;
        }
        lock(gate){
            if(incoming!=null||uploading){resp.StatusCode=409;return;}
            uploading=true;
        }
        FileStream? temp=null;
        try{
            temp=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),FileMode.CreateNew,
                FileAccess.ReadWrite,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.DeleteOnClose);
            await r.Body.CopyToAsync(temp,abort);
            if(temp.Length!=r.ContentLength){resp.StatusCode=400;return;}
            temp.Position=0;
            lock(gate){if(!closed){incoming=new(name,temp);temp=null;}}
            resp.StatusCode=204;
        }catch(IOException) when(!abort.IsCancellationRequested){resp.StatusCode=507;}
        finally{temp?.Dispose();lock(gate)uploading=false;}
    }
    public async ValueTask DisposeAsync(){
        lock(gate){
            if(closed)return;
            closed=true;sentText=receivedText=key=Link="";files.Clear();Discard();
        }
        if(host!=null){
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try{await host.StopAsync(stop.Token);}catch(OperationCanceledException){}
            finally{await host.DisposeAsync();}
        }
    }
}
