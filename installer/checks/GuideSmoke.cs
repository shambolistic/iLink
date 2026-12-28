namespace ILink;

sealed partial class Viewer
{
    internal static void CheckOnboarding(string? preview){
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var v=new Viewer(signal);
        v.ClientSize=new Size(534,655);
        _=v.Handle;
        v.Arrange();
        v.OpenGuide(false);
        var g=v.guide??throw new Exception("Missing setup panel");
        long deadline=Environment.TickCount64+14000;
        while(!g.Checked && Environment.TickCount64<deadline){
            Application.DoEvents();
            Thread.Sleep(10);
        }
        if(!g.Checked||g.Page!=0||v.Controls.GetChildIndex(g)!=0||v.armed||
           v.video.Enabled||v.hid!=null||g.Size!=v.ClientSize)
            throw new InvalidOperationException("The guide must run hardware checks before starting a session.");
        Console.WriteLine($"PC check passed. Media={g.Media}, Network={g.Online}, Bluetooth={g.ControlAvailable}.");
        // Exercise frame changes with synthetic sizes. No phone or receiver is used.
        v.Controls.Remove(g);g.Dispose();v.guide=null;
        v.Arrange();
        v.card.Set("Mirror your iPhone",true,true,true,true,"No cable","Studio PC","");
        v.status.UpdateState("AirPlay ready","","Bluetooth connected",true);
        v.power.ForeColor=Style.Red;v.pair.ForeColor=Style.Green;
        v.pair.BackColor=Color.FromArgb(220,245,230);v.full.Enabled=v.control.Enabled=false;
        foreach(int width in new[]{490,534,1150}){
            v.ClientSize=new Size(width,width==490?476:655);
            v.Arrange();
            if(v.control.Right>v.phone.Left||v.power.Right>v.ClientSize.Width)throw new Exception("Toolbar overflow");
            if(preview!=null){
                Directory.CreateDirectory(preview);
                using var bmp=new Bitmap(v.ClientSize.Width,v.ClientSize.Height);
                using var graphics=Graphics.FromImage(bmp);
                foreach(Control element in new Control[]{v.top,v.card,v.status}){
                    using var part=new Bitmap(element.Width,element.Height);
                    element.DrawToBitmap(part,element.ClientRectangle);
                    graphics.DrawImageUnscaled(part,element.Location);
                }
                // The hidden form does not recursively paint its button children.
                foreach(Control button in v.top.Controls){
                    using var part=new Bitmap(button.Width,button.Height);
                    button.DrawToBitmap(part,button.ClientRectangle);
                    graphics.DrawImageUnscaled(part,button.Location);
                }
                bmp.Save(Path.Combine(preview,$"viewer-{width}.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        v.lastFrame=new Size(500,1080);v.Fit();var narrow=v.ClientSize;
        v.lastFrame=new Size(1440,1080);v.Fit();
        if(v.ClientSize.Width<=narrow.Width||v.power.Right>v.ClientSize.Width)
            throw new Exception("Unfolded viewer must expand");
        v.lastFrame=new Size(500,1080);v.Fit();
        if(v.ClientSize!=narrow)throw new Exception("Folded viewer must restore original dimensions");
        Console.WriteLine("PASS: toolbar layout and automatic resize on fold and unfold.");
        var previewHandle=v.canvas.Handle;
        void CheckFrame(string label){
            v.Arrange();
            var area=v.canvas.Bounds;
            var screen=v.canvas.ClientRectangle;
            var fit=TouchMirror.HidReports.FitVideo(screen,v.lastFrame);
            if(!v.bezel.Bounds.Contains(area)||v.canvas.Region==null||!v.canvas.Region.IsVisible(screen.Width/2,screen.Height/2))
                throw new Exception("Invalid bezel bounds "+label);
            if(v.canvas.Handle!=previewHandle)throw new Exception("Native display handle changed "+label);
            if(Math.Abs(fit.Width-screen.Width)>1||Math.Abs(fit.Height-screen.Height)>1)
                throw new Exception("Aspect ratio lost "+label);
            if(v.phoneOnly&&(v.Region==null||!v.Region.IsVisible(area.Left+area.Width/2,area.Top+area.Height/2)||v.Region.IsVisible(0,0)))
                throw new Exception("Phone outline "+label);
            var origin=new Point(fit.Left,fit.Top+fit.Height/2);
            if(TouchMirror.HidReports.MapPoint(origin,fit).X!=0||
               TouchMirror.HidReports.MapPoint(new(fit.Right-1,origin.Y),fit).X!=32767)throw new Exception("Pointer extent");
            if(preview==null)return;
            using var bmp=new Bitmap(v.ClientSize.Width,v.ClientSize.Height);
            using var graphics=Graphics.FromImage(bmp);
            void Draw(Control child){
                using var part=new Bitmap(child.Width,child.Height);
                child.DrawToBitmap(part,child.ClientRectangle);
                graphics.DrawImageUnscaled(part,child.Location);
            }
            if(!v.phoneOnly){
                var dimensions=v.lastFrame;
                v.status.UpdateState("AirPlay",$"{dimensions.Width} × {dimensions.Height}    ·    60 fps",v.armed?"F8 to release control":"Click the screen to control",true);
                v.control.Enabled=v.full.Enabled=v.phone.Enabled=true;
                Draw(v.top);Draw(v.status);
                foreach(Control button in v.top.Controls)Draw(button);
            }else graphics.SetClip(v.Region!,System.Drawing.Drawing2D.CombineMode.Replace);
            Draw(v.bezel);
            graphics.TranslateTransform(area.Left,area.Top);
            graphics.SetClip(v.canvas.Region,System.Drawing.Drawing2D.CombineMode.Intersect);
            using var fill=new System.Drawing.Drawing2D.LinearGradientBrush(screen,Color.FromArgb(80,190,255),Color.FromArgb(92,74,210),60f);
            graphics.FillRectangle(fill,screen);
            bmp.Save(Path.Combine(preview,label+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        if(preview!=null){
            v.lastFrame=new Size(499,1080);
            v.ClientSize=new Size(500,981);
            CheckFrame("framed");
            v.control.Text="Release";v.control.ForeColor=Color.White;v.control.BackColor=Style.Blue;
            v.armed=true;
            CheckFrame("active");
            v.armed=false;
            v.control.Text="Control";v.control.ForeColor=Style.Ink;v.control.BackColor=Color.White;
        }
        v.lastFrame=new Size(742,1080);v.Fit();CheckFrame("portrait");
        v.SwitchFrame(true);CheckFrame("phone");
        v.lastFrame=new Size(1440,1080);v.Fit();CheckFrame("duo");
        v.SwitchFrame(false);CheckFrame("window");
        if(v.Region!=null)throw new Exception("Normal window still clipped");
        v.fullscreen=true;v.Arrange();
        if(v.canvas.Region!=null||v.canvas.Bounds!=v.ClientRectangle)throw new Exception("Full screen still framed");
        v.fullscreen=false;v.lastFrame=Size.Empty;v.Arrange();
        if(v.canvas.Region!=null||v.Region!=null)throw new Exception("Disconnected view clipped");
        Console.WriteLine("PASS: window, phone, Duo, fullscreen, disconnect and same native handle.");
        v.CleanupTray();
        v.clock.Dispose();
        v.hints.Dispose();
    }
}
