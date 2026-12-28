using System.Net;

namespace ILink;
sealed partial class Viewer
{
    readonly SoftButton share=new();
    ShareWindow? sharing;

    internal static void CheckDrop(object? sender,DragEventArgs e){
        e.Effect=e.Data?.GetDataPresent(DataFormats.FileDrop)==true&&(e.AllowedEffect&DragDropEffects.Copy)!=0
            ?DragDropEffects.Copy:DragDropEffects.None;
    }
    void InitSharing(){
        foreach(Control target in new Control[]{this,top,card,canvas,bezel,status}){
            target.AllowDrop=true;target.DragEnter+=CheckDrop;
            target.DragDrop+=(_,e)=>{
                if(e.Data?.GetData(DataFormats.FileDrop) is string[] paths)ShowSharing(paths);
            };
        }
    }
    void ShowSharing(string[]? paths=null){
        if(closing||guide!=null||inTray)return;
        Release();
        if(sharing is {IsDisposed:false} open){
            if(paths!=null)open.Offer(paths);
            open.WindowState=FormWindowState.Normal;open.Activate();return;
        }
        void Open(IPAddress address){
            var window=sharing=new ShareWindow(address);
            window.FormClosed+=(_,_)=>{if(sharing==window)sharing=null;};
            if(paths!=null)window.Offer(paths);
            window.Show(this);
        }
        IPAddress[] addresses;
        try{addresses=ShareSession.Addresses().ToArray();}catch(Exception){addresses=[];}
        if(addresses.Length==0){
            MessageBox.Show(this,"Connect to your trusted home Wi-Fi or Ethernet network first.","iLink sharing");return;
        }
        if(addresses.Length==1){Open(addresses[0]);return;}
        var menu=new ViewerMenu();
        menu.Items.Add("Choose the network shared with your phone").Enabled=false;
        foreach(var ip in addresses)menu.Items.Add(ip.ToString(),null,(_,_)=>Open(ip));
        menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);
        menu.Show(Cursor.Position);
    }
}
