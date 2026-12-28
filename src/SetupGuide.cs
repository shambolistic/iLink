namespace ILink;

// All controls are local to this panel. No phone input is forwarded during setup.
internal sealed class SetupGuide : Panel
{
    readonly Label heading=TextBlock(20,true), intro=TextBlock(10.5f),
        status=TextBlock(11,true), detail=TextBlock(10), note=TextBlock(9.5f);
    readonly Illustration art=new();
    readonly Group box=new();
    internal readonly SoftButton Next=new(){Primary=true,BackColor=Style.Blue,ForeColor=Color.White},
        Other=new(), Help=new(){Link=true,ForeColor=Style.Blue}, Back=new();
    sealed class Illustration:Control{
        internal int Step;
        public Illustration(){DoubleBuffered=true;ResizeRedraw=true;}
        protected override void OnPaint(PaintEventArgs e){
            Style.Hero(e.Graphics,Step switch{0=>Symbol.Phone,1=>Symbol.Screens,_=>Symbol.Keyboard},
                       (Width-Height)/2,0,Height);
        }
    }
    sealed class Group:Panel{
        internal bool Success;
        public Group(){DoubleBuffered=true;BackColor=Color.White;ResizeRedraw=true;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Style.Ground);
            float k=DeviceDpi/96f;
            Style.Round(g,Color.White,ClientRectangle,18*k);
            var c=Success?Style.Green:Style.Blue;
            Style.Round(g,Color.FromArgb(26,c),new(17*k,16*k,32*k,32*k),16*k);
            Style.Glyph(g,Success?Symbol.Check:Symbol.Info,c,23*k,22*k,20*k);
        }
    }
    int page=-1;
    internal int Page=>page;
    internal bool Pending;
    internal string Network="Checking your local network…", Bluetooth="Checking Bluetooth…", PairResult="";
    internal bool Media,Online;
    internal bool ControlAvailable;
    internal bool Checked;
    internal string Problem="";
    internal bool Returning;
    public SetupGuide(){
        BackColor=Style.Ground;DoubleBuffered=true;ResizeRedraw=true;AutoScroll=true;TabStop=false;
        Controls.AddRange([art,heading,intro,box,note,Help,Back,Other,Next]);
        box.Controls.AddRange([status,detail]);
        heading.TextAlign=intro.TextAlign=note.TextAlign=ContentAlignment.MiddleCenter;
        intro.ForeColor=note.ForeColor=detail.ForeColor=Style.Secondary;
        Next.TabIndex=0;Other.TabIndex=1;Help.TabIndex=2;Back.TabIndex=3;
        Go(0);
    }
    static Label TextBlock(float size,bool bold=false)=>new(){
        ForeColor=Style.Ink,Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size),
        AutoSize=false,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
    internal void Go(int step){
        page=step;AutoScrollPosition=Point.Empty;
        art.Step=step;art.Invalidate();Invalidate();AccessibleName=$"iLink setup, step {step+1} of 3";
        heading.Text=step switch{0=>"Connect your iPhone",1=>"Share your screen",_=>"Mouse and keyboard"};
        Render(false,false,false,false,"",false);
    }
    internal void Render(bool ready,bool live,bool running,bool paired,string radio,bool listening){
        SuspendLayout();
        bool ok=false;
        Back.Text=page==0?"Cancel":"Back";Back.Visible=page!=0||Returning;
        Back.Enabled=!Pending;
        Next.Visible=true;
        Other.Text="View only";Other.Visible=page>0&&live; Other.Enabled=!Pending;
        Help.Visible=true; Help.Enabled=!Pending;
        switch(page){
        case 0:
            intro.Text="Connect your iPhone to Wi-Fi on the same network as this PC. Your PC can also use Ethernet.";
            status.Text=!Checked?"Checking this PC…":!Media?"Windows media support is missing":
                !Online?"Connect to your home network":
                ControlAvailable?"Ready to mirror and control":"Screen viewing is available";
            detail.Text=Media?Network+"\n"+Bluetooth:
                "Install the Media Feature Pack in Windows Optional features, then restart Windows and open iLink again.";
            note.Text="Anyone on this network can request mirroring without a PIN. Only allow iLink through Windows Firewall on trusted private networks.";
            Help.Text=Media?"Run checks again":"Open Optional features";
            Next.Text=live?"Continue":ready?"Show instructions":"Start receiver";
            Next.Enabled=!Pending && Checked && Media && (Online||live);
            ok=Checked&&Media&&Online&&ControlAvailable;
            break;
        case 1:
            intro.Text="On the iPhone, open Control Centre. Swipe down from the top right, or swipe up from the bottom on a phone with a Home button.";
            status.Text=live?"Screen connected":ready?"Waiting for your iPhone":Problem!=""?"Receiver needs attention":"Starting the receiver…";
            detail.Text=live?"Your picture is coming through. Set up Bluetooth for mouse and keyboard control, or choose View only to leave control off.":
                !ready&&Problem!=""?Problem:"Tap Screen Mirroring (two overlapping rectangles), then choose iLink. Leave the phone unlocked while you finish setup.";
            note.Text=live?"Screen sharing and Bluetooth connect separately. Pair only the phone you’re mirroring.":
                "Can’t see iLink? Check that both devices are on the same private network. Avoid guest Wi-Fi. Allow iPhoneMirror.WirelessHost on private networks in Windows Firewall.";
            Help.Text="Open Windows Firewall";Help.Visible=!live;
            Next.Text=live?"Set up control":ready?"Waiting for video…":"Retry receiver";
            Next.Enabled=!Pending&&(live||!ready);
            ok=live;
            break;
        default:
            intro.Text="On the iPhone, turn on Settings → Accessibility → Touch → AssistiveTouch. Keep it on for mouse control.";
            status.Text=!live?"Screen sharing ended":paired?"Mouse and keyboard connected":running?"Pair with this PC":"Waiting for Bluetooth";
            detail.Text=!live?"Go back to Screen Mirroring and select iLink again.":paired?
                "Check that the paired phone is the one you’re mirroring. Click the picture to tap and take control. Press F8 to release.":
                running?"Open Settings → Bluetooth and tap “"+radio+"”. Confirm matching prompts on both devices.":
                Problem!=""?Problem:Bluetooth+" Turn Bluetooth on and retry, or choose View only.";
            note.Text=paired?"X keeps sharing in the Windows tray and mutes playback. Use Stop to disconnect. To hide the AssistiveTouch button while connected, turn off Always Show Menu.":
                listening?"Keep Bluetooth open and tap the PC on your phone. Windows will check for a connected iPhone for up to 90 seconds.":
                PairResult!=""?PairResult:"If only the phone prompts you, choose Pair in Windows. You can also look under AssistiveTouch → Devices → Bluetooth Devices.";
            Help.Text="Open Bluetooth settings"; Help.Visible=!paired&&live;
            Next.Text=!live?"Share again":paired?"Open viewer":listening?"Cancel pairing":running?"Pair in Windows":"Retry Bluetooth";
            Next.Enabled=!Pending; ok=live&&paired;
            break;
        }
        if(box.Success!=ok){box.Success=ok;box.Invalidate();}
        ResumeLayout(false);Arrange();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(page>=0)Arrange();}
    bool arranging;
    void Arrange(){
        if(arranging)return;
        arranging=true;
        try{
            int D(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
            int w=Math.Min(ClientSize.Width-D(58),D(456)),x=(ClientSize.Width-w)/2;
            if(w<D(300))return;
            int H(Label s,int width)=>TextRenderer.MeasureText(s.Text,s.Font,new Size(width,0),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+D(6);
            int inside=w-D(80),sh=H(status,inside),dh=H(detail,inside);
            int title=H(heading,w),ih=H(intro,w),nh=H(note,w),bh=sh+dh+D(37);
            int help=Help.Visible?D(48):D(20);
            int baseline=title+ih+nh+bh+help+D(146);
            int icon=Math.Clamp(ClientSize.Height-baseline-D(36),D(48),D(86));
            int height=baseline+icon;
            AutoScrollMinSize=new Size(0,height+D(24));
            int y=Math.Max(D(12),(ClientSize.Height-height)/2)+AutoScrollPosition.Y;
            art.SetBounds(x,y,w,icon);y+=icon+D(12);
            heading.SetBounds(x,y,w,title);y+=title+D(4);
            intro.SetBounds(x,y,w,ih);y+=ih+D(21);
            box.SetBounds(x,y,w,bh);
            status.SetBounds(D(60),D(15),inside,sh);detail.SetBounds(D(60),D(19)+sh,inside,dh);
            y+=bh+D(16);
            note.SetBounds(x,y,w,nh);y+=nh+D(3);
            Help.SetBounds(x,y,w,D(35));y+=help;
            int gap=D(9),left=x;
            int side=Math.Min(D(108),(w-D(179))/2);
            if(Back.Visible){Back.SetBounds(left,y,side,D(43));left+=side+gap;}else Back.Bounds=Rectangle.Empty;
            if(Other.Visible){Other.SetBounds(left,y,side,D(43));left+=side+gap;}else Other.Bounds=Rectangle.Empty;
            Next.SetBounds(left,y,x+w-left,D(43));
        }finally{arranging=false;}
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float k=DeviceDpi/96f;
        for(int i=0;i<3;i++){
            float x=ClientSize.Width/2f+(i-1)*15*k;
            Style.Round(g,i==page?Style.Blue:Color.FromArgb(195,197,206),new(x-3.5f*k,Next.Bottom+21*k,7*k,7*k),3.5f*k);
        }
    }
}
