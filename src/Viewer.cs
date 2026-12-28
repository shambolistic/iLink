using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using TouchMirror;
namespace ILink;

sealed partial class Viewer : Form, IMessageFilter
{
    static readonly Color bg=Color.FromArgb(12,17,27),bar=Color.FromArgb(20,28,43),ink=Color.FromArgb(235,241,252),sub=Color.FromArgb(160,178,202),mint=Color.FromArgb(103,233,202),blue=Color.FromArgb(134,190,255);
    readonly Mirror video=new();
    readonly Panel top=new(){BackColor=bar},canvas=new(){BackColor=Color.Black};
    readonly Label status=new(){TextAlign=ContentAlignment.MiddleCenter,BackColor=bar,ForeColor=sub};
    readonly Card card=new();
    readonly Button audio=new(),pair=new(),control=new(),pin=new(),full=new(),setup=new(),power=new();
    readonly ToolTip hints=new();
    readonly System.Windows.Forms.Timer clock=new(){Interval=420};
    readonly HashSet<byte> pressed=[];
    BluetoothHid? hid;
    CancellationTokenSource? pairing;
    bool armed,fullscreen,closing,closed,busy;
    string btError="",appError="";
    Rectangle normal;
    FormWindowState previous;
    long generation;
    byte buttons;
    Size lastFrame;
    readonly string diag=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"iLink","session.txt");
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    public Viewer(EventWaitHandle wake){
        Text="iLink   ·   iPhone viewer";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=bg;ForeColor=ink;Font=new("Segoe UI",9);StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        Controls.AddRange([card,canvas,top,status]);
        canvas.Resize+=(_,_)=>video.Refresh();
        canvas.Paint+=(_,_)=>video.Refresh();
        void Add(Button b,string title,string hint,Action action){
            b.Text=title;b.ForeColor=ink;b.BackColor=Color.FromArgb(31,43,63);
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.FromArgb(50,65,88);
            b.FlatAppearance.MouseOverBackColor=Color.FromArgb(42,66,94);
            b.Cursor=Cursors.Hand;b.TabStop=false;
            hints.SetToolTip(b,hint);b.Click+=(_,_)=>{action();if(armed)canvas.Focus();};
            top.Controls.Add(b);
        }
        Add(audio,"Sound on","Toggle iPhone audio",()=>{video.ToggleSound();UpdateUi();});
        Add(pair,"Pairing","Show Bluetooth pairing steps or stop Bluetooth",BluetoothMenu);
        Add(control,"Control","Start or release control  ·  F8",Arm);
        Add(pin,"Pin","Keep iLink on top",()=>{TopMost=!TopMost;UpdateUi();});
        Add(full,"Full","Toggle full screen  ·  F11",ToggleFull);
        Add(setup,"Setup","Open the setup guide",()=>OpenGuide(true));
        Add(power,"Stop","Stop or restart video and Bluetooth",()=>_=Power());
        canvas.MouseDown+=(_,e)=>Pointer(e,1);
        canvas.MouseUp+=(_,e)=>Pointer(e,-1);
        canvas.MouseMove+=(_,e)=>Pointer(e,0);
        canvas.MouseWheel+=(_,e)=>Pointer(e,0,Math.Sign(e.Delta));
        canvas.MouseCaptureChanged+=(_,_)=>{if(buttons!=0&&!canvas.Capture)Release();};
        Deactivate+=(_,_)=>Release();
        Resize+=(_,_)=>{if(WindowState==FormWindowState.Minimized)Release();Arrange();};
        DpiChanged+=(_,_)=>Arrange();
        Shown+=async (_,_)=>{
            int yes=1;DwmSetWindowAttribute(Handle,20,ref yes,4);
            MinimumSize=new(Px(506),Px(515));
            var area=Screen.FromControl(this).WorkingArea;
            Size=new(Px(550),Math.Min(area.Height-24,Px(826)));CenterToScreen();
            Arrange();Application.AddMessageFilter(this);
            clock.Tick+=(_,_)=>Tick();clock.Start();
            await FirstLaunch();
        };
        SetupTray(wake);
        FormClosing+=CloseApp;
    }
    int Px(int v)=>(int)Math.Round(v*DeviceDpi/96d);
    void Arrange(){
        if(WindowState==FormWindowState.Minimized)return;
        var w=ClientSize.Width;var h=ClientSize.Height;
        int t=fullscreen?0:Px(56),b=fullscreen?0:Px(35);
        top.Visible=status.Visible=!fullscreen && guide==null;
        top.SetBounds(0,0,w,t);status.SetBounds(0,h-b,w,b);
        canvas.SetBounds(0,t,w,Math.Max(1,h-t-b));card.Bounds=canvas.Bounds;
        var all=new[]{audio,pair,control,pin,full,setup,power};int[] ws=[77,83,77,43,44,57,55];
        int x=Px(12),span=w-2*x-6*Px(5);
        for(int i=0;i<all.Length;i++){
            int width=span*ws[i]/436;
            all[i].SetBounds(x,Px(11),width,Px(34));x+=width+Px(5);
        }
    }
    async Task Power(){
        if(busy||closing)return;
        busy=true;power.Enabled=false;
        try{
            Release();
            if(video.Enabled){video.Stop();await StopBt();}
            else{
                appError="";video.Start(canvas.Handle);Tick();
                if(hid==null&&!viewOnly&&guide==null)await StartBt();
            }
        }catch(Exception ex){appError=ex is DllNotFoundException or BadImageFormatException?
            "Missing video components. Check Windows Media Feature Pack and reinstall iLink.":ex.Message;}
        finally{busy=false;if(!closing){power.Enabled=true;UpdateUi();}}
    }
    async Task StartBt(bool battery=false){
        if(hid!=null||closing)return;
        btError="";
        var next=hid=new();
        try{await next.StartAsync(battery);}
        catch(Exception ex){
            if(next==hid){btError=ex is InvalidOperationException?ex.Message:"Bluetooth unavailable. Check your adapter and turn on Bluetooth in Windows.";hid=null;}
            next.Dispose();
        }
        if(!closing)UpdateUi();
    }
    async Task StopBt(){
        pairing?.Cancel();
        Release();var old=hid;hid=null;
        if(old!=null)await old.DisposeAsync();
    }
    void BluetoothMenu(){
        Release();
        var menu=new ContextMenuStrip();
        menu.Items.Add("Pair mouse and keyboard",null,(_,_)=>MessageBox.Show(this,
            $"On the iPhone turn on Settings → Accessibility → Touch → AssistiveTouch. In Settings → Bluetooth look for {hid?.Radio??Environment.MachineName} under My Devices or Other Devices. You can also check AssistiveTouch → Devices → Bluetooth Devices. Confirm matching pairing prompts on both devices.\n\nOnce video is live and the mouse and keyboard connect, click the phone image to control it. Your first click also taps the phone. F8 toggles control. Losing focus releases control. Press F11 for full screen.",
            "iLink   ·   Bluetooth setup"));
        menu.Items.Add(pairing!=null?"Cancel Windows pairing": "Pair connected iPhone in Windows…",null,async (_,_)=>{
            if(pairing!=null){pairing.Cancel();return;}
            if(hid==null)await StartBt();
            if(hid==null || closing)return;
            string message=await RequestPairing();
            if(!closing && message!="" && hid?.Ready!=true)MessageBox.Show(this,message,"iLink   ·   Windows pairing");
        });
        void Retry(string label,bool battery) => menu.Items.Add(label,null,async (_,_)=>{
            if(busy || closing)return;
            busy=true;pair.Enabled=false;
            try{await StopBt();await Task.Delay(800);if(!closing)await StartBt(battery);}
            finally{busy=false;if(!closing)pair.Enabled=true;}
        });
        Retry("Restart pairing • input only",false);
        Retry("Restart pairing • include battery",true);
        menu.Items.Add(hid==null?"Start Bluetooth":"Stop Bluetooth",null,async (_,_)=>{
            if(hid!=null)await StopBt();else await StartBt();UpdateUi();
        });
        menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);
        menu.Show(pair,0,pair.Height);
    }
    void Tick(){
        if(closing)return;
        try{
            video.Tick();
            if(inTray&&!video.Live){QuitViewer();return;}
            if(armed&&(!video.Live||hid?.Ready!=true||generation!=hid.SessionGeneration))Release();
            if(video.Frame!=lastFrame){
                Release();lastFrame=video.Frame;
                if(video.Live&&guide==null&&!fullscreen&&WindowState==FormWindowState.Normal)Fit();
            }
            if(!video.Live && fullscreen)ToggleFull();
            UpdateUi();
        }catch(Exception ex){
            Release();appError=ex.Message;video.Stop();
            if(inTray)QuitViewer();else UpdateUi();
        }
    }
    void Fit(){
        var area=Screen.FromControl(this).WorkingArea;
        var ratio=lastFrame.Width/(double)Math.Max(1,lastFrame.Height);
        var maxH=Math.Min(Px(910),area.Height-Px(156));
        int w=Math.Clamp((int)(maxH*ratio),Px(500),Math.Max(Px(500),area.Width-Px(48)));
        var center=Left+Width/2;
        ClientSize=new(w,Math.Min(maxH,(int)(w/ratio))+Px(91));
        Left=Math.Clamp(center-Width/2,area.Left,Math.Max(area.Left,area.Right-Width));
        Top=Math.Clamp(Top,area.Top,Math.Max(area.Top,area.Bottom-Height));
    }
    void UpdateUi(){
        UpdateGuide();
        bool connected=hid?.Ready==true,adv=hid?.Running==true;
        var bt=connected?"Paired":pairing!=null?"Listening":adv?"Pairing":hid!=null?"Starting":"BT off";
        pair.Text=bt;pair.ForeColor=connected?mint:blue;
        audio.Text=video.Muted?"Muted":"Sound on";
        power.Text=video.Enabled?"Stop":"Start";
        power.ForeColor=video.Enabled?Color.FromArgb(255,167,156):mint;
        control.Enabled=video.Live&&connected;
        control.Text=armed?"Release":"Control";control.ForeColor=armed?mint:ink;
        pin.ForeColor=TopMost?mint:ink;full.Enabled=video.Live;
        if(card.Visible==video.Live){card.Visible=!video.Live;if(video.Live)video.Refresh();}
        var usb=video.Wired?"USB capture ready":video.Cable?"USB data only":"No cable";
        var state=video.Ready?"AirPlay ready":video.Enabled?"Starting video":"Stopped";
        var err=appError!=""?appError:video.Error!=""?video.Error:btError;
        var title=err!=""?err:!video.Enabled?"Session stopped":video.Ready?"Mirror your iPhone":"Starting iLink";
        var radio=hid?.Radio??Environment.MachineName;
        card.Set(title,video.Enabled,video.Ready,connected,adv,usb,radio);
        status.Text=video.Live?$"{(video.StreamingUsb?"USB":"AirPlay")}    •    {video.Frame.Width} × {video.Frame.Height}    •    {video.Fps:0} fps    •    {(armed?"Control active   F8 to release":connected?"Click the phone to control":viewOnly&&hid==null?"View only":adv?(pairing!=null?"Tap ":"Pair with ")+radio:bt)}"
            :$"{state}     •     {usb}     •     {bt}";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(diag)!);
            File.WriteAllText(diag,$"{DateTime.UtcNow:O}  {status.Text}  tray={inTray} muted={video.Muted} Bluetooth={adv} paired={connected} {hid?.Diagnostics} frames={video.Frames} audioPackets={video.Samples} {err}");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void ToggleFull(){
        if(!video.Live&&!fullscreen)return;
        Release();fullscreen=!fullscreen;
        if(fullscreen){
            normal=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;previous=WindowState;
            var bounds=Screen.FromControl(this).Bounds;
            WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=bounds;
        }else{
            FormBorderStyle=FormBorderStyle.Sizable;Bounds=normal;WindowState=previous;
        }
        Arrange();video.Refresh();
    }
    void Arm(){
        if(armed)Release();
        else BeginControl();
        UpdateUi();
    }
    void BeginControl(){
        if(guide!=null||armed||closing||inTray||!video.Live||hid?.Ready!=true)return;
        canvas.Focus();
        if(!ContainsFocus)return;
        generation=hid.SessionGeneration;
        armed=true;
    }
    bool CanSend=>armed&&ContainsFocus&&video.Live&&hid?.Ready==true&&generation==hid.SessionGeneration;
    void Release(){
        bool notify=armed||buttons!=0||pressed.Count>0;
        armed=false;pressed.Clear();buttons=0;
        if(canvas.Capture)canvas.Capture=false;
        if(notify)hid?.Release();
    }
    void Pointer(MouseEventArgs e,int edge,int wheel=0){
        // A new press on the picture both takes control and starts the
        // original gesture. Never arm on hover, wheel or a stray release.
        bool activate=!armed && edge>0 && e.Button==MouseButtons.Left;
        if(!armed&&!activate)return;
        var content=HidReports.FitVideo(canvas.ClientRectangle,video.Frame);
        if(!content.Contains(e.Location)&&buttons==0)return;
        if(activate)BeginControl();
        if(!CanSend)return;
        var (x,y)=HidReports.MapPoint(e.Location,content);
        if(edge!=0){
            int flag=e.Button switch{MouseButtons.Left=>1,MouseButtons.Right=>2,MouseButtons.Middle=>4,_=>0};
            buttons=(byte)(edge>0?buttons|flag:buttons&~flag);
            canvas.Capture=buttons!=0;
            if(!hid!.SendMouseState(buttons,x,y))Release();
            if(activate)UpdateUi();
        }else if(!hid!.SendMousePosition(buttons,x,y,wheel))Release();
    }
    public bool PreFilterMessage(ref Message m){
        if(guide!=null||!ContainsFocus||m.Msg is not (0x100 or 0x101 or 0x104 or 0x105))return false;
        var key=(Keys)m.WParam.ToInt32();
        bool down=m.Msg is 0x100 or 0x104;
        var data=(long)m.LParam;
        if(key is Keys.F8 or Keys.F11 || (key==Keys.Escape&&fullscreen)){
            if(down&&(data&(1L<<30))==0){if(key==Keys.F8)Arm();else ToggleFull();}
            return true;
        }
        if(!CanSend || (key==Keys.F4&&m.Msg==0x104))return false;
        byte code=HidReports.ScanCode((uint)(data>>16)&255,(data&(1<<24))!=0);
        if(code==0)return false;
        if((down?pressed.Add(code):pressed.Remove(code))&&!hid!.SendKeyboard(pressed))Release();
        return true;
    }
    async void CloseApp(object? sender,FormClosingEventArgs e){
        if(closed)return;
        e.Cancel=true;if(closing)return;
        if(!quitRequested&&!inTray&&video.Live&&e.CloseReason==CloseReason.UserClosing){
            HideInTray();
            return;
        }
        closing=true;pairing?.Cancel();clock.Stop();Release();Application.RemoveMessageFilter(this);
        CleanupTray();
        try{await StopBt();}finally{
            video.Dispose();clock.Dispose();hints.Dispose();closed=true;BeginInvoke(Close);
        }
    }


    sealed class Card:Control{
        string title="",cable="",radio="";
        bool enabled,ready,paired,adv;
        public Card(){DoubleBuffered=true;BackColor=bg;}
        public void Set(string t,bool en,bool r,bool p,bool a,string u,string name){
            if((title,enabled,ready,paired,adv,cable)==(t,en,r,p,a,u)&&radio==name)return;
            radio=name;
            (title,enabled,ready,paired,adv,cable)=(t,en,r,p,a,u);
            AccessibleName=t+". Control Centre, Screen Mirroring, iLink. Pair in AssistiveTouch, Devices, Bluetooth Devices, "+radio;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            float k=DeviceDpi/96f;g.ScaleTransform(k,k);
            int w=(int)(Width/k),h=(int)(Height/k),cx=w/2;
            using var center=new StringFormat{Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center};
            using var left=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center};
            void TextAt(string text,float size,Color color,int x,int y,int width,int height,bool bold=false,bool middle=true){
                using var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
                using var brush=new SolidBrush(color);
                g.DrawString(text,font,brush,new RectangleF(x,y,width,height),middle?center:left);
            }
            int row=Math.Min(452,w-38),a=(w-row)/2;
            int y=Math.Max(6,(h-510)/2);
            if(h>495){
                using var halo=new SolidBrush(Color.FromArgb(22,126,182,255));
                g.FillEllipse(halo,cx-49,y,98,98);
                using var pen=new Pen(mint,3.5f){StartCap=LineCap.Round,EndCap=LineCap.Round};
                g.DrawRoundedRectangle(pen,new Rectangle(cx-19,y+17,38,64),new Size(8,8));
                g.DrawLine(pen,cx-5,y+24,cx+5,y+24);
                g.DrawLine(pen,cx-5,y+74,cx+5,y+74);
                using var accent=new Pen(blue,3.5f){LineJoin=LineJoin.Round};
                g.DrawLines(accent,new Point[]{new(cx-10,y+54),new(cx,y+44),new(cx+10,y+54)});
                y+=108;
            }
            TextAt(title,title.Length>32?17:26,ink,12,y,w-24,53,true);
            y+=51;
            TextAt(enabled?(ready?"Use the same local network as this PC.":"Waiting for the local receiver…"):"Click Start to open the receiver again.",15,sub,8,y,w-16,24);
            if(!enabled)return;
            y+=45;
            void Step(int index,string label,string body,Color color){
                using var fill=new SolidBrush(bar);
                g.FillRoundedRectangle(fill,new Rectangle(a,y,row,110),new Size(13,13));
                using var dot=new SolidBrush(Color.FromArgb(30,color));
                g.FillEllipse(dot,a+17,y+18,32,32);
                TextAt(index.ToString(),16,color,a+17,y+17,32,32,true);
                TextAt(label,17,ink,a+64,y+11,row-75,32,true,false);
                TextAt(body,14,sub,a+64,y+40,row-79,60,false,false); y+=121;
            }
            Step(1,"Share the screen","Swipe down from the top right. Tap Screen Mirroring, then choose iLink.",blue);
            Step(2,paired?"Mouse and keyboard paired":adv?"Pair mouse and keyboard":"Bluetooth control",paired?"Click the phone image to start control. Press F8 to release.":adv?
                $"Turn on AssistiveTouch in Accessibility → Touch. In Settings → Bluetooth choose {radio}.":"Use the Bluetooth menu above to start pairing.",mint);
            TextAt(cable=="USB data only"?"Cable detected. This PC needs a compatible driver for wired video.":"F8   Control     ·     F11   Full screen",13,sub,a,y,row,44);
        }
    }
}
