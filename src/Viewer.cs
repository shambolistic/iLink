using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using TouchMirror;
namespace ILink;

sealed partial class Viewer : Form, IMessageFilter
{
    static readonly Color bg=Style.Ground,bar=Style.Ground,ink=Style.Ink,sub=Style.Secondary;
    readonly Mirror video=new();
    readonly Panel top=new(){BackColor=bar},canvas=new(){BackColor=Color.Black};
    readonly SessionBar status=new(){BackColor=bar};
    readonly Card card=new();
    readonly SoftButton audio=new(),pair=new(),control=new(),pin=new(),full=new(),setup=new(),power=new();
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
        Text="iLink";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=bg;ForeColor=ink;Font=new("Segoe UI",9);StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        Controls.AddRange([card,canvas,top,status,bezel]);
        InitFrame();
        InitSharing();
        canvas.Resize+=(_,_)=>video.Refresh();
        canvas.Paint+=(_,_)=>video.Refresh();
        void Add(SoftButton b,string title,string hint,Symbol icon,Action action){
            b.Text=title;b.AccessibleName=title;b.AccessibleDescription=hint;b.ShowIcon(icon,b==control);
            b.TabStop=false;
            hints.SetToolTip(b,hint);b.Click+=(_,_)=>{action();if(armed)canvas.Focus();};
            top.Controls.Add(b);
        }
        Add(audio,"Sound on","Toggle iPhone audio",Symbol.Sound,()=>{video.ToggleSound();UpdateUi();});
        Add(pair,"Pairing","Show Bluetooth pairing steps or stop Bluetooth",Symbol.Bluetooth,BluetoothMenu);
        Add(control,"Control","Start or release control  ·  F8",Symbol.Pointer,Arm);
        Add(share,"Share","Share files and text  ·  Drop files here  ·  Ctrl+V types into the phone",Symbol.Share,()=>ShowSharing());
        Add(phone,"Phone view","Show only the phone  ·  F10  ·  Esc to return",Symbol.Phone,TogglePhone);
        Add(pin,"Pin","Keep iLink on top",Symbol.Pin,()=>{TopMost=!TopMost;UpdateUi();});
        Add(full,"Full","Toggle full screen  ·  F11",Symbol.Expand,ToggleFull);
        Add(setup,"Setup","Open the setup guide",Symbol.Settings,()=>OpenGuide(true));
        Add(power,"Stop","Stop or restart video and Bluetooth",Symbol.Stop,()=>_=Power());
        canvas.MouseDown+=(_,e)=>Pointer(e,1);
        canvas.MouseUp+=(_,e)=>Pointer(e,-1);
        canvas.MouseMove+=(_,e)=>Pointer(e,0);
        canvas.MouseWheel+=(_,e)=>Pointer(e,0,Math.Sign(e.Delta));
        canvas.MouseCaptureChanged+=(_,_)=>{if(buttons!=0&&!canvas.Capture)Release();};
        Deactivate+=(_,_)=>Release();
        Resize+=(_,_)=>{if(WindowState==FormWindowState.Minimized)Release();Arrange();};
        DpiChanged+=(_,_)=>Arrange();
        Shown+=async (_,_)=>{
            int caption=ColorTranslator.ToWin32(bg);DwmSetWindowAttribute(Handle,35,ref caption,4);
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
        bool bare=fullscreen||phoneOnly;
        int t=bare?0:Px(56),b=bare?0:Px(35);
        top.Visible=status.Visible=!bare && guide==null;
        top.SetBounds(0,0,w,t);status.SetBounds(0,h-b,w,b);
        ArrangeDisplay(new Rectangle(0,t,w,Math.Max(1,h-t-b)));
        if(bare)return;
        // Keep the targets compact even on a wide, unfolded display.
        int x=Px(14),side=Px(38),gap=Px(6);
        void Place(SoftButton button,int width){
            button.SetBounds(x,(t-side)/2,width,side);x+=width+gap;
        }
        Place(audio,side);Place(pair,side);Place(control,Px(105));Place(share,side);
        x=Math.Max(x,w-Px(14)-5*side-4*gap);
        Place(phone,side);Place(pin,side);Place(full,side);Place(setup,side);Place(power,side);
    }
    async Task Power(){
        if(busy||closing)return;
        busy=true;power.Enabled=false;
        try{
            Release();
            if(video.Enabled){sharing?.Close();video.Stop();await StopBt();}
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
        var menu=new ViewerMenu();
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
        menu.Items.Add(new ToolStripSeparator());
        Retry("Restart pairing without battery",false);
        Retry("Restart pairing with battery",true);
        menu.Items.Add(new ToolStripSeparator());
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
            var current=video.Live?video.Frame:Size.Empty;
            if(current!=lastFrame){
                Release();lastFrame=current;
                if(current.IsEmpty&&phoneOnly)SwitchFrame(false);
                if(video.Live&&guide==null&&!fullscreen&&WindowState==FormWindowState.Normal)Fit();
                Arrange();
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
        if(lastFrame.IsEmpty)return;
        int bars=phoneOnly?0:Px(56)+Px(35);
        int border=phoneOnly?0:SizeFromClientSize(Size.Empty).Height;
        int maxH=Math.Max(1,Math.Min(Px(910),area.Height-border-bars-2*Px(23)-Px(14)));
        int maxW=Math.Max(1,area.Width-2*Px(26)-Px(38));
        var fit=HidReports.FitVideo(new Rectangle(0,0,maxW,maxH),lastFrame);
        var center=Left+Width/2;
        int width=fit.Width+2*Px(26);
        ClientSize=new(phoneOnly?width:Math.Max(Px(500),width),fit.Height+2*Px(23)+bars);
        Left=Math.Clamp(center-Width/2,area.Left,Math.Max(area.Left,area.Right-Width));
        Top=Math.Clamp(Top,area.Top,Math.Max(area.Top,area.Bottom-Height));
    }
    void UpdateUi(){
        UpdateGuide();
        bool connected=hid?.Ready==true,adv=hid?.Running==true;
        var bt=connected?"Paired":pairing!=null?"Listening":adv?"Pairing":hid!=null?"Starting":"BT off";
        pair.AccessibleName="Bluetooth, "+bt;pair.Text=bt;pair.ForeColor=connected?Style.Green:Style.Blue;
        pair.BackColor=connected?Color.FromArgb(220,245,230):Color.White;
        audio.AccessibleName=audio.Text=video.Muted?"Muted":"Sound on";
        audio.ShowIcon(video.Muted?Symbol.Silent:Symbol.Sound);
        audio.ForeColor=video.Muted?sub:ink;
        power.AccessibleName=power.Text=video.Enabled?"Stop":"Start";
        power.ShowIcon(video.Enabled?Symbol.Stop:Symbol.Start);
        power.ForeColor=video.Enabled?Style.Red:Style.Green;
        control.Enabled=video.Live&&connected;
        control.AccessibleName=control.Text=armed?"Release":"Control";control.ForeColor=armed?Color.White:ink;
        control.BackColor=armed?Style.Blue:Color.White;
        pin.ForeColor=TopMost?Style.Blue:ink;pin.BackColor=TopMost?Style.Tint:Color.White;
        phone.Enabled=full.Enabled=video.Live;
        if(!video.Live&&!lastFrame.IsEmpty){
            lastFrame=Size.Empty;
            if(phoneOnly)SwitchFrame(false);
            Arrange();
        }
        if(card.Visible==video.Live){card.Visible=!video.Live;if(video.Live)video.Refresh();}
        var usb=video.Wired?"USB capture ready":video.Cable?"USB data only":"No cable";
        var state=video.Ready?"AirPlay ready":video.Enabled?"Starting video":"Stopped";
        var err=appError!=""?appError:video.Error!=""?video.Error:btError;
        var videoError=appError!=""?appError:video.Error;
        var title=videoError!=""?videoError:!video.Enabled?"Session stopped":video.Ready?"Mirror your iPhone":"Starting iLink";
        var radio=hid?.Radio??Environment.MachineName;
        card.Set(title,video.Enabled,video.Ready,connected,adv,usb,radio,videoError);
        var hint=armed?"F8 to release control":connected?"Click the screen to control":viewOnly&&hid==null?"View only":
            adv?(pairing!=null?"Tap ":"Pair with ")+radio:bt;
        if(video.Live)
            status.UpdateState(video.StreamingUsb?"USB":"AirPlay",$"{video.Frame.Width} × {video.Frame.Height}    ·    {video.Fps:0} fps",hint,true);
        else
            status.UpdateState(state,video.Cable?usb:"",connected?"Bluetooth connected":adv?"Bluetooth pairing":bt,video.Ready);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(diag)!);
            File.WriteAllText(diag,$"{DateTime.UtcNow:O}  {status.Text}  tray={inTray} muted={video.Muted} Bluetooth={adv} paired={connected} {hid?.Diagnostics} frames={video.Frames} audioPackets={video.Samples} {err}");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void ToggleFull(){
        if(!video.Live&&!fullscreen)return;
        if(phoneOnly)SwitchFrame(false);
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
        typing?.Cancel();
        bool notify=armed||buttons!=0||pressed.Count>0;
        armed=false;pressed.Clear();buttons=0;
        if(canvas.Capture)canvas.Capture=false;
        if(notify)hid?.Release();
    }
    void Pointer(MouseEventArgs e,int edge,int wheel=0){
        // A new press on the picture both takes control and starts the
        // original gesture. Never arm on hover, wheel or a stray release.
        if(typing!=null&&edge>0){Release();return;}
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
        if(typing!=null&&CanSend){
            if(down&&key is not (Keys.ControlKey or Keys.V)){Release();UpdateUi();}
            return true;
        }
        if(CanSend&&down&&key==Keys.V&&Control.ModifierKeys==Keys.Control){
            if((data&(1L<<30))==0)PasteWindows();
            return true;
        }
        if((key==Keys.F10&&!fullscreen&&video.Live)||(key==Keys.Escape&&phoneOnly)){
            if(down&&(data&(1L<<30))==0)TogglePhone();
            return true;
        }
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
        sharing?.Close();CleanupTray();
        try{await StopBt();}finally{
            video.Dispose();clock.Dispose();hints.Dispose();closed=true;BeginInvoke(Close);
        }
    }


    sealed class Card:Control{
        string title="",cable="",radio="",error="";
        bool enabled,ready,paired,adv;
        public Card(){DoubleBuffered=true;BackColor=bg;}
        public void Set(string t,bool en,bool r,bool p,bool a,string u,string name,string problem){
            if((title,enabled,ready,paired,adv,cable)==(t,en,r,p,a,u)&&radio==name&&error==problem)return;
            radio=name;error=problem;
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
            int row=Math.Min(432,w-44),a=(w-row)/2;
            bool compact=h<455;
            int hero=h<380?0:compact?54:88;
            bool steps=enabled&&error=="";
            int block=steps?(compact?286:370):180;
            int y=Math.Max(0,(h-block-hero)/2);
            if(hero>0){
                Style.Hero(g,error!=""?Symbol.Info:Symbol.Screens,cx-hero/2,y,hero);
                y+=hero+(compact?6:15);
            }
            TextAt(error!=""?"Connection issue":title,compact?23:28,ink,8,y,w-16,40,true);
            y+=42;
            if(error!=""){
                TextAt(error,15,sub,a,y,row,120);return;
            }
            TextAt(enabled?(ready?"Connect your iPhone and PC to the same network.":"Waiting for the local receiver…"):"Select Start in the toolbar to reconnect.",15,sub,8,y,w-16,24);
            if(!steps)return;
            y+=compact?36:50;
            int rh=compact?87:103;
            Style.Round(g,Style.Line,new(a,y+1,row,rh*2),19);
            Style.Round(g,Color.White,new(a,y,row,rh*2),19);
            using var separator=new Pen(Style.Line,1);
            g.DrawLine(separator,a+68,y+rh,a+row-16,y+rh);
            void Step(Symbol icon,string label,string body,Color tint){
                int baseline=y+(rh-76)/2;
                Style.Round(g,Color.FromArgb(24,tint),new(a+16,baseline+7,38,38),12);
                Style.Glyph(g,icon,tint,a+23,baseline+14,24);
                TextAt(label,16,ink,a+67,baseline,row-78,27,true,false);
                TextAt(body,14,sub,a+67,baseline+26,row-83,54,false,false);
                y+=rh;
            }
            Step(Symbol.Screens,"Share your screen","Open Control Centre on your iPhone. Tap Screen Mirroring, then choose iLink.",Style.Blue);
            Step(paired?Symbol.Check:Symbol.Keyboard,paired?"Mouse and keyboard connected":adv?"Pair your mouse and keyboard":"Mouse and keyboard",paired?"Click the mirrored screen to take control. Press F8 to release.":adv?
                $"Turn on AssistiveTouch, then choose {radio} in Bluetooth settings.":"Select Bluetooth in the toolbar to set up control.",paired?Style.Green:Color.FromArgb(108,79,211));
            if(cable=="USB data only")TextAt("A compatible driver is required for wired video.",13,sub,a,y,row,42);
            else if(!compact){
                int keyY=y+26;
                void Shortcut(int x,string key,string text,int width){
                    Style.Round(g,Color.White,new(x,keyY,36,23),6);
                    TextAt(key,12,sub,x,keyY,36,23,true);
                    TextAt(text,13,sub,x+42,keyY,width,23,false,false);
                }
                Shortcut(cx-117,"F8","Control",65);Shortcut(cx-4,"F11","Full screen",86);
            }
        }
    }
}
