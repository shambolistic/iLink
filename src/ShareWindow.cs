using QRCoder;
using System.Net;

namespace ILink;

sealed class ShareWindow : Form
{
    readonly ShareSession link=new();
    readonly PictureBox qr=new(){BackColor=Color.White,SizeMode=PictureBoxSizeMode.Zoom};
    readonly System.Windows.Forms.Timer timer=new(){Interval=500};
    readonly Label state,description,expire,sent,received,phoneText,message;
    readonly SoftButton copy,save,dismiss,clear;
    readonly IPAddress address;
    bool saving,starting=true,closing,started,hasText;
    public ShareWindow(IPAddress ip){
        address=ip;
        Text="iLink   ·   Share";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ForeColor=Style.Ink;BackColor=Style.Ground;Font=new Font("Segoe UI",10);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        MaximizeBox=false;MinimizeBox=false;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        AutoScroll=true;ClientSize=new Size(480,654);
        Label LabelAt(string text,int x,int y,int w,int h,int size=10,bool bold=false){
            var l=new Label{Text=text,AutoSize=false,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
                ForeColor=bold?Style.Ink:Style.Secondary,Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size)};
            l.SetBounds(x,y,w,h);Controls.Add(l);return l;
        }
        SoftButton ActionAt(string title,int x,int y,int width,Action action,bool primary=false){
            var b=new SoftButton{Text=title,Primary=primary,BackColor=primary?Style.Blue:Color.White,ForeColor=primary?Color.White:Style.Blue};
            b.SetBounds(x,y,width,40);b.Click+=(_,_)=>action();Controls.Add(b);return b;
        }
        SuspendLayout();
        LabelAt("Share",22,10,200,46,21,true);
        expire=LabelAt("",246,16,208,34);expire.TextAlign=ContentAlignment.MiddleRight;
        qr.SetBounds(24,66,172,172);Controls.Add(qr);
        state=LabelAt("Starting…",212,68,245,34,14,true);
        description=LabelAt("Open Camera on your iPhone and scan the code. Keep the Safari tab open for more drops.",212,103,245,92);
        var network=LabelAt(ip.ToString(),212,202,245,28,9);network.ForeColor=Style.Blue;
        LabelAt("To iPhone",22,249,430,30,13,true);
        sent=LabelAt("Drag files onto iLink or select them below.",22,280,436,39);
        ActionAt("Add files",22,325,129,PickFiles,true);
        ActionAt("Send clipboard text",158,325,193,SendClipboard);
        clear=ActionAt("Clear",358,325,100,()=>{link.ClearOffers();hasText=false;RefreshState();});
        LabelAt("From iPhone",22,381,430,30,13,true);
        received=LabelAt("",22,414,265,40);
        save=ActionAt("Save as",288,414,98,SaveIncoming,true);
        dismiss=ActionAt("Skip",392,414,66,()=>{link.Discard();RefreshState();});
        phoneText=LabelAt("",22,463,317,40);
        copy=ActionAt("Copy",347,463,111,CopyIncoming);
        message=LabelAt("",22,510,435,44,9);
        message.ForeColor=Style.Blue;
        LabelAt("Trusted Wi-Fi only. Transfers use unencrypted local HTTP. Closing this window stops sharing and discards unsaved items.",22,556,436,46,9);
        ActionAt("End sharing",23,604,434,Close);
        AllowDrop=true;
        DragEnter+=Viewer.CheckDrop;
        DragDrop+=(_,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] paths)Offer(paths);};
        timer.Tick+=(_,_)=>RefreshState();
        Shown+=async (_,_)=>await BeginSession();
        FormClosing+=(_,e)=>{if(saving&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        FormClosed+=async (_,_)=>{
            closing=true;timer.Dispose();qr.Image?.Dispose();
            if(!starting)await link.DisposeAsync();
        };
        ResumeLayout();
        RefreshState();
    }
    async Task BeginSession(){
        try{
            await link.Start(address);
            if(closing)return;
            using var code=QRCodeGenerator.GenerateQrCode(link.Link,QRCodeGenerator.ECCLevel.M);
            using var picture=new QRCode(code);
            qr.Image=picture.GetGraphic(6);
            started=true;timer.Start();RefreshState();
        }catch(Exception){
            if(!closing){state.Text="Unavailable";description.Text="Check your connection, then close Share and try again.";}
        }finally{
            starting=false;
            if(closing||!started)await link.DisposeAsync();
        }
    }
    internal void Offer(string[] paths){
        if(closing)return;
        try{
            foreach(var path in paths)link.Offer(path);
            message.Text="Open the iLink page in Safari and tap Download.";
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){
            message.Text="Choose up to 20 local files. Folders and links can’t be shared.";
        }
        RefreshState();
    }
    void PickFiles(){
        using var pick=new OpenFileDialog{Multiselect=true,Title="Share with your iPhone",CheckFileExists=true};
        if(pick.ShowDialog(this)==DialogResult.OK)Offer(pick.FileNames);
    }
    void SendClipboard(){
        try{
            string text=Clipboard.GetText();
            if(text.Length==0){message.Text="Copy some text on your PC first.";return;}
            link.ShareText(text);hasText=true;message.Text="Tap Copy text in Safari.";RefreshState();
        }catch(Exception){message.Text="Couldn’t read clipboard text. The limit is 64 KB.";}
    }
    void CopyIncoming(){
        try{
            var text=link.ReceivedText;
            if(text.Length==0)return;
            Clipboard.SetText(text);message.Text="Copied to the Windows clipboard.";
        }catch(Exception){message.Text="Clipboard is busy. Try again.";}
    }
    async void SaveIncoming(){
        if(saving||link.Inbox is not {} item)return;
        saving=true;RefreshState();
        try{
            using var picker=new SaveFileDialog{Title="Save from iPhone",FileName=item.Name,OverwritePrompt=true,
                Filter="All files|*.*",RestoreDirectory=true};
            if(picker.ShowDialog(this)!=DialogResult.OK||closing)return;
            string path=picker.FileName;
            string temp=Path.Combine(Path.GetDirectoryName(path)!,Path.GetRandomFileName());
            bool created=false;
            try{
                await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                    created=true;item.Stream.Position=0;await item.Stream.CopyToAsync(output);
                }
                // Preserve the downloaded-file warning on file systems with NTFS streams.
                try{File.WriteAllText(temp+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");}
                catch(Exception ex) when(ex is IOException or NotSupportedException or UnauthorizedAccessException){}
                File.Move(temp,path,true);
                link.Discard();message.Text="File saved.";
            }finally{if(created&&File.Exists(temp))File.Delete(temp);}
        }catch(Exception){message.Text="Couldn’t save that file. Try a different folder.";}
        finally{saving=false;if(!closing)RefreshState();}
    }
    void RefreshState(){
        if(closing)return;
        if(started){
            int left=link.SecondsLeft;
            if(left==0&&!saving){Close();return;}
            expire.Text=$"Ends in {left/60}:{left%60:00}";
            state.Text=link.Paired?"Connected":"Scan to connect";
            if(link.Paired){
                state.ForeColor=Style.Green;
                description.Text="Return to this Safari tab to get new files, send a photo or exchange text.";
            }
        }
        var files=link.Offers;
        sent.Text=files.Length switch{0=>"",1=>files[0].Name,_=>$"{files.Length} files"};
        if(hasText)sent.Text=(sent.Text==""?"":sent.Text+"   ·   ")+"Clipboard text";
        clear.Enabled=sent.Text!="";
        if(!clear.Enabled)sent.Text="Drag files onto iLink or select them below.";
        var file=link.Inbox;
        save.Enabled=dismiss.Enabled=file!=null&&!saving;
        received.Text=saving?"Saving…":file?.Name??(link.Uploading?"Receiving…":"Waiting for a file");
        var text=link.ReceivedText;
        copy.Enabled=text.Length>0;
        phoneText.Text=copy.Enabled?text[..Math.Min(text.Length,90)].ReplaceLineEndings(" "):"Waiting for text";
    }
}
