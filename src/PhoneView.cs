using TouchMirror;

namespace ILink;

sealed partial class Viewer
{
    readonly PhoneFrame bezel=new();
    readonly SoftButton phone=new();
    bool phoneOnly;
    Rectangle framedBounds;
    Size originalFrame;
    Point compactLocation;
    FormWindowState framedState;
    Point? dragPoint;
    (Rectangle Screen,int Dpi,bool Compact) layoutKey;

    void InitFrame(){
        hints.SetToolTip(bezel,"F10 for phone view. Drag the rim to move. Esc returns to the toolbar.");
        bezel.MouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Left||WindowState!=FormWindowState.Normal)return;
            Release();
            var mouse=Cursor.Position;
            dragPoint=new Point(mouse.X-Left,mouse.Y-Top);
            bezel.Capture=true;
        };
        bezel.MouseMove+=(_,_)=>{
            if(dragPoint is not {} offset||!bezel.Capture)return;
            var mouse=Cursor.Position;
            Location=new Point(mouse.X-offset.X,mouse.Y-offset.Y);
        };
        bezel.MouseUp+=(_,_)=>{dragPoint=null;bezel.Capture=false;};
        bezel.MouseCaptureChanged+=(_,_)=>{if(!bezel.Capture)dragPoint=null;};
    }

    void ArrangeDisplay(Rectangle area){
        card.Bounds=area;
        bool framed=!fullscreen&&!lastFrame.IsEmpty&&area.Width>Px(60)&&area.Height>Px(60);
        if(!framed){
            if(layoutKey!=default){
                canvas.Region=null;Region=null;layoutKey=default;
            }
            bezel.Visible=false;
            canvas.Bounds=area;
            return;
        }
        var host=Rectangle.Inflate(new Rectangle(Point.Empty,area.Size),-Px(26),-Px(23));
        var screen=HidReports.FitVideo(host,lastFrame);
        bezel.Bounds=area;
        var key=(screen,DeviceDpi,phoneOnly);
        if(layoutKey!=key){
            layoutKey=key;
            bezel.LayoutDisplay(screen);
            var rect=screen;
            rect.Offset(area.Location);
            canvas.Bounds=rect;
            canvas.Region=bezel.GlassRegion();
            Region=phoneOnly?bezel.Outline():null;
        }
        bezel.Visible=true;
    }

    void TogglePhone(){
        if(!phoneOnly&&(!video.Live||fullscreen||guide!=null))return;
        SwitchFrame(!phoneOnly);
    }

    void SwitchFrame(bool compact){
        Release();dragPoint=null;
        if(compact){
            originalFrame=lastFrame;
            framedState=WindowState;
            framedBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            WindowState=FormWindowState.Normal;
            MinimumSize=Size.Empty;
            phoneOnly=true;
            FormBorderStyle=FormBorderStyle.None;
            Fit();
            compactLocation=Location;
        }else{
            bool moved=Location!=compactLocation;
            var area=Screen.FromControl(this).WorkingArea;
            int center=Left+Width/2,topEdge=Top;
            phoneOnly=false;Region=null;
            FormBorderStyle=FormBorderStyle.Sizable;
            MinimumSize=new(Px(506),Px(515));
            if(moved){
                framedBounds.X=Math.Clamp(center-framedBounds.Width/2,area.Left,Math.Max(area.Left,area.Right-framedBounds.Width));
                framedBounds.Y=Math.Clamp(topEdge,area.Top,Math.Max(area.Top,area.Bottom-framedBounds.Height));
            }
            Bounds=framedBounds;
            WindowState=framedState;
            if(WindowState==FormWindowState.Normal&&!lastFrame.IsEmpty&&lastFrame!=originalFrame)Fit();
        }
        Arrange();video.Refresh();
    }
}
