using System.Net;
using ILink;
using System.Text;
using TouchMirror;
using System.Security.Cryptography;

static class ShareChecks
{
    static void Check(bool good,string label){
        if(!good)throw new InvalidOperationException(label);
    }
    internal static async Task Run(bool browser){
        Check(ClipboardTyping.TryEncode("aA@Z9! ~",out var reports)&&reports.Count==8&&
            reports[0].SequenceEqual(new byte[]{4})&&reports[1].SequenceEqual(new byte[]{225,4})&&
            reports[2].SequenceEqual(new byte[]{225,31})&&reports[6].SequenceEqual(new byte[]{44})&&
            reports[7].SequenceEqual(new byte[]{225,53}),"HID keyboard mapping");
        Check(ClipboardTyping.TryEncode(string.Concat(Enumerable.Range(32,95).Select(i=>(char)i)),out var keys)&&
            keys.All(k=>k.Last()!=0x28&&k.Last()!=0x2b),"ASCII paste");
        foreach(var bad in new[]{"\t","x\ny","x\r","日本語",new string('a',513)})
            Check(!ClipboardTyping.TryEncode(bad,out var partial)&&partial.Count==0,"Invalid paste must be atomic");
        var dir=Directory.CreateTempSubdirectory("ilink-test-");
        string path=Path.Combine(dir.FullName,"Trip notes.txt");
        try{
            await File.WriteAllTextAsync(path,"Sample file");
            await using var session=new ShareSession();
            session.Offer(path);session.ShareText("Bring the camera!");
            await session.Start(IPAddress.Loopback);
            if(browser){
                Console.WriteLine(session.Link);
                await Console.In.ReadLineAsync();
                Check(session.ReceivedText=="Test from iPhone"&&session.Inbox?.Name=="iPhone.txt","Browser transfer");
                return;
            }
            var uri=new Uri(session.Link);
            using var c=new HttpClient{BaseAddress=uri};
            Check((await c.GetAsync("state")).StatusCode==HttpStatusCode.Forbidden,"Missing token");
            c.DefaultRequestHeaders.Add("X-iLink",uri.Fragment[1..]);
            c.DefaultRequestHeaders.Add("Origin","http://wrong.invalid");
            Check((await c.GetAsync("state")).StatusCode==HttpStatusCode.Forbidden,"Wrong origin");
            c.DefaultRequestHeaders.Remove("Origin");
            Check((await c.GetStringAsync("state")).Contains("Trip notes.txt"),"Listing");
            var f=session.Offers.Single();
            Task<HttpResponseMessage> Download(string id)=>c.PostAsync("download",new FormUrlEncodedContent(
                new Dictionary<string,string>{{"id",id},{"session",uri.Fragment[1..]}}));
            Check(await (await Download(f.Id)).Content.ReadAsStringAsync()=="Sample file","Download bytes");
            Check((await Download("../other")).StatusCode==HttpStatusCode.NotFound,"Invalid file");
            session.ClearOffers();
            Check((await Download(f.Id)).StatusCode==HttpStatusCode.NotFound,"Revoked file");
            var posted=await c.PostAsync("text",new StringContent("Hello\n🌲"));
            Check(posted.IsSuccessStatusCode&&session.ReceivedText=="Hello\n🌲","Text upload");
            Check((await c.PostAsync("text",new StringContent(new string('x',65537)))).StatusCode==HttpStatusCode.RequestEntityTooLarge,"Text limit");
            var bytes=RandomNumberGenerator.GetBytes(201259);
            Task<HttpResponseMessage> Send(string name){
                var data=new ByteArrayContent(bytes);
                data.Headers.Add("X-File-Name",Uri.EscapeDataString(name));
                return c.PostAsync("upload",data);
            }
            Check((await Send("../bad")).StatusCode==HttpStatusCode.BadRequest,"Path traversal");
            Check((await Send("café.pdf")).IsSuccessStatusCode&&session.Inbox?.Name=="café.pdf","File upload");
            Check((await Send("second")).StatusCode==HttpStatusCode.Conflict,"No overwriting inbox");
            var stream=session.Inbox!.Stream;
            Check((await SHA256.HashDataAsync(stream)).SequenceEqual(SHA256.HashData(bytes)),"Incoming bytes");
            session.Discard();Check(!File.Exists(stream.Name),"Temp cleanup");
            Check(!ShareSession.PrivateAddress(IPAddress.Parse("8.8.8.8")),"Refuse public address");
            Console.WriteLine("PASS: paste encoding, transfer permissions, bidirectional files and text, limits and cleanup.");
        }finally{File.Delete(path);dir.Delete();}
    }
    internal static void Window(string preview){
        using var w=new ShareWindow(IPAddress.Loopback){ShowInTaskbar=false,Opacity=0};
        w.Show();
        var timeout=Environment.TickCount64+6000;
        while(Environment.TickCount64<timeout&&!w.Controls.OfType<PictureBox>().Any(p=>p.Image!=null)){
            Application.DoEvents();Thread.Sleep(20);
        }
        Check(w.Controls.OfType<PictureBox>().Single().Image!=null,"QR failed");
        // Preview images must never contain a working link or pairing secret.
        var qr=w.Controls.OfType<PictureBox>().Single();
        qr.Image?.Dispose();
        using var mock=QRCoder.QRCodeGenerator.GenerateQrCode("iLink demo only",QRCoder.QRCodeGenerator.ECCLevel.M);
        using var graphic=new QRCoder.QRCode(mock);
        qr.Image=graphic.GetGraphic(6);
        qr.Image.Save(Path.Combine(preview,"demo-code.png"),System.Drawing.Imaging.ImageFormat.Png);
        using var bmp=new Bitmap(w.Width,w.Height);
        w.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
        bmp.Save(Path.Combine(preview,"share.png"),System.Drawing.Imaging.ImageFormat.Png);
        w.Close();Application.DoEvents();
    }
}
