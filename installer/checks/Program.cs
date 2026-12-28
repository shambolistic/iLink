using ILink;
using System.Drawing.Imaging;

static class SetupChecks {
    static void Require(bool passed,string detail){
        if(!passed)throw new InvalidOperationException(detail);
    }
    [STAThread] static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args.Contains("--browser-test")){Task.Run(()=>ShareChecks.Run(true)).GetAwaiter().GetResult();return;}
        Task.Run(()=>ShareChecks.Run(false)).GetAwaiter().GetResult();
        Viewer.CheckOnboarding(args.Length==1?args[0]:null);
        if(args.Length==1)ShareChecks.Window(args[0]);
        foreach(int width in new[]{534,492,770}){
            using var g=new SetupGuide{Size=new Size(width,width==492?465:655),Pending=false,Returning=false};
            // Render only the panel, using fictional device data.
            g.CreateControl();
            void Check(string label,string next,bool canAdvance,bool viewOnly){
                Require(g.Next.Text==next&&g.Next.Enabled==canAdvance,label);
                Require(g.Other.Visible==viewOnly,"View only visibility in "+label);
                Require(!g.Next.Bounds.IntersectsWith(g.Other.Bounds)&&
                    !g.Other.Bounds.IntersectsWith(g.Back.Bounds),"Buttons overlap");
                Require(g.Next.Right<=g.ClientSize.Width&&g.Next.Bottom<=Math.Max(g.Height,g.AutoScrollMinSize.Height),"Navigation outside page");
                if(args.Length==1){
                    Directory.CreateDirectory(args[0]);
                    using var bmp=new Bitmap(g.Width,g.Height);
                    g.DrawToBitmap(bmp,g.ClientRectangle);
                    bmp.Save(Path.Combine(args[0],label+"-"+width+".png"),ImageFormat.Png);
                }
            }
            g.Media=true;g.Checked=true;g.Online=true;g.ControlAvailable=true;
            g.Network="Network connection detected";g.Bluetooth="Bluetooth LE ready   •   Studio PC";
            g.Go(0);Check("check","Start receiver",true,false);
            g.Online=false;g.Go(0);Check("offline","Start receiver",false,false);g.Online=true;
            g.Media=false;g.Go(0);Check("missing","Start receiver",false,false);
            g.Media=true;g.Go(1);
            g.Render(true,false,false,false,"",false);Check("mirror","Waiting for video…",false,false);
            g.Render(true,true,false,false,"",false);Check("live","Set up control",true,true);
            g.Go(2);
            g.Render(true,true,false,false,"",false);Check("unsupported","Retry Bluetooth",true,true);
            g.Render(true,true,true,false,"Studio PC",false);Check("pair","Pair in Windows",true,true);
            g.Render(true,true,true,false,"Studio PC",true);Check("listening","Cancel pairing",true,true);
            g.Render(true,true,true,true,"Studio PC",false);Check("connected","Open viewer",true,true);
            g.Render(true,false,true,true,"Studio PC",false);Check("lost","Share again",true,false);
        }
        Console.WriteLine("PASS: ten guide states at three window sizes.");
    }
}
