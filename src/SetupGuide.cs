namespace ILink;

// All controls are local to this panel. No phone input is forwarded during setup.
internal sealed class SetupGuide : Panel
{
    static readonly Color Ground=Color.FromArgb(12,17,27), Surface=Color.FromArgb(22,32,49),
        Accent=Color.FromArgb(117,226,205), Light=Color.FromArgb(238,244,255),
        Soft=Color.FromArgb(177,196,220), Blue=Color.FromArgb(145,196,255);
    readonly Label counter=TextBlock(10,true), brand=TextBlock(10,true), heading=TextBlock(20,true), intro=TextBlock(10),
        status=TextBlock(11,true), detail=TextBlock(10), note=TextBlock(10);
    readonly Panel[] line=[new(),new(),new()];
    readonly Panel box=new(){BackColor=Surface};
    internal readonly Button Next=ActionButton(true), Other=ActionButton(false),
        Help=ActionButton(false), Back=ActionButton(false);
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
        BackColor=Ground;DoubleBuffered=true;AutoScroll=true;TabStop=false;
        Controls.AddRange([brand,counter,heading,intro,box,note,Help,Back,Other,Next,..line]);
        box.Controls.AddRange([status,detail]);
        counter.TextAlign=ContentAlignment.MiddleRight;counter.ForeColor=Soft;
        brand.ForeColor=Blue;intro.ForeColor=note.ForeColor=detail.ForeColor=Soft;
        Help.ForeColor=Blue;Help.BackColor=Ground;
        Next.TabIndex=0;Other.TabIndex=1;Help.TabIndex=2;Back.TabIndex=3;
        Go(0);
    }
    static Label TextBlock(int size,bool bold=false)=>new(){
        ForeColor=Light,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),
        AutoSize=false,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
    static Button ActionButton(bool main){
        var b=new Button {FlatStyle=FlatStyle.Flat,BackColor=main?Accent:Surface,ForeColor=main?Ground:Light,
            Cursor=Cursors.Hand,Font=new Font("Segoe UI",9.5f,FontStyle.Bold),UseMnemonic=false};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=main?Color.FromArgb(157,242,221):Color.FromArgb(39,57,83);
        return b;
    }
    internal void Go(int step){
        page=step; AutoScrollPosition=Point.Empty;
        brand.Text="iLink    /    SETUP";counter.Text=(step+1)+"  OF  3";
        for(int i=0;i<3;i++)line[i].BackColor=i<=step?Accent:Color.FromArgb(42,57,76);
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
            intro.Text="Use a trusted home network. Connect the iPhone to Wi-Fi on the same network as this PC. Ethernet is fine for the PC.";
            status.Text=!Checked?"Checking this PC…":!Media?"Windows media support is missing":
                !Online?"Connect to your home network":
                ControlAvailable?"Ready for screen and control":"Screen viewing is available";
            detail.Text=Media?Network+"\n\n"+Bluetooth:
                "Install the Media Feature Pack in Windows Optional features, then restart Windows and open iLink again.";
            note.Text="When started, iLink is visible on your local network. Anyone on that network can request mirroring without a PIN. Only allow Windows Firewall access on private networks.";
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
        status.ForeColor=ok?Accent:Blue;
        ResumeLayout(false);Arrange();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(page>=0)Arrange();}
    bool arranging;
    void Arrange(){
        if(arranging)return;
        arranging=true;
        try{
            int D(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
            int w=Math.Min(ClientSize.Width-D(54),D(518)),x=(ClientSize.Width-w)/2;
            if(w<D(300))return;
            int H(Label s,int width)=>TextRenderer.MeasureText(s.Text,s.Font,new Size(width,0),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+D(6);
            int inside=w-D(40),sh=H(status,inside),dh=H(detail,inside);
            int title=H(heading,w),ih=H(intro,w),nh=H(note,w),bh=sh+dh+D(42);
            int height=D(197)+title+ih+nh+bh;
            AutoScrollMinSize=new Size(0,height+D(46));
            int y=Math.Max(D(18),(ClientSize.Height-height)/2)+AutoScrollPosition.Y;
            brand.SetBounds(x,y,w-D(90),D(24));counter.SetBounds(x+w-D(90),y,D(90),D(24)); y+=D(38);
            int third=(w-D(12))/3;
            for(int i=0;i<3;i++)line[i].SetBounds(x+i*(third+D(6)),y,third,D(4));
            y+=D(23);
            heading.SetBounds(x,y,w,title); y+=title+D(5);
            intro.SetBounds(x,y,w,ih); y+=ih+D(16);
            box.SetBounds(x,y,w,bh);
            status.SetBounds(D(20),D(15),inside,sh);detail.SetBounds(D(20),D(23)+sh,inside,dh);
            y+=bh+D(14);
            note.SetBounds(x,y,w,nh);y+=nh+D(9);
            Help.SetBounds(x,y,w,D(35));y+=D(50);
            Back.SetBounds(x,y,D(84),D(42));
            Next.SetBounds(x+w-D(174),y,D(174),D(42));
            Other.SetBounds(Next.Left-D(120),y,D(110),D(42));
        }finally{arranging=false;}
    }
}
