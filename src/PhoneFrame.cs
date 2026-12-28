using System.Drawing.Drawing2D;

// An independent, non-video surface. The receiver keeps its original HWND and
// paints directly into the adjacent canvas, even when the window changes shape.
namespace ILink;

internal sealed class PhoneFrame : Control
{
    Rectangle display;
    float unit;
    public PhoneFrame(){
        BackColor=Style.Ground;
        DoubleBuffered=true;ResizeRedraw=true;
        AccessibleName="iPhone frame. Press F10 for phone view.";
        TabStop=false;
    }

    internal void LayoutDisplay(Rectangle screen){
        display=screen;
        unit=Math.Min(DeviceDpi/96f,Math.Min(screen.Width,screen.Height)/340f);
        Invalidate();
    }
    internal RectangleF Shell=>RectangleF.Inflate(display,14*unit,14*unit);
    internal float ScreenRadius=>Math.Min(28*unit,Math.Min(display.Width,display.Height)*.067f);
    static GraphicsPath Shape(RectangleF bounds,float radius){
        var path=new GraphicsPath();
        path.AddRoundedRectangle(bounds,new SizeF(radius*2,radius*2));
        return path;
    }
    internal Region GlassRegion(){
        using var path=Shape(new RectangleF(0,0,display.Width,display.Height),ScreenRadius);
        return new Region(path);
    }
    IEnumerable<RectangleF> KeysOnSide(){
        var r=Shell;
        foreach(var (left,at,length) in new[]{(true,.185f,28),(true,.275f,54),(true,.39f,54),(false,.297f,80)}){
            float h=Math.Min(length*unit,r.Height*length/640f);
            yield return new(left?r.Left-3*unit:r.Right-2*unit,r.Top+at*r.Height,5*unit,h);
        }
    }
    internal Region Outline(){
        using var shell=Shape(Shell,ScreenRadius+14*unit);
        var region=new Region(shell);
        foreach(var key in KeysOnSide()){
            using var path=Shape(key,2*unit);
            region.Union(path);
        }
        return region;
    }
    static LinearGradientBrush Titanium(RectangleF rect,float angle){
        var metal=new LinearGradientBrush(rect,Color.White,Color.Black,angle);
        metal.InterpolationColors=new ColorBlend{
            Colors=[Color.FromArgb(67,68,72),Color.FromArgb(227,227,230),Color.FromArgb(126,128,135),
                Color.FromArgb(89,91,98),Color.FromArgb(182,184,192),Color.FromArgb(85,86,90),Color.FromArgb(213,214,220)],
            Positions=[0,.095f,.22f,.49f,.76f,.91f,1]};
        return metal;
    }
    protected override void OnPaint(PaintEventArgs e){
        if(display.IsEmpty||unit<=0)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var body=Shell;
        float k=unit, radius=ScreenRadius+14*k;
        void Layer(float inset,Brush brush){
            using var path=Shape(RectangleF.Inflate(body,-inset*k,-inset*k),radius-inset*k);
            g.FillPath(brush,path);
        }
        for(int i=7;i>0;i--){
            var r=RectangleF.Inflate(body,k*i,k*i*.7f);r.Y+=k*2;
            Style.Round(g,Color.FromArgb(4+(7-i)*2,15,17,27),r,radius+i*k);
        }
        foreach(var key in KeysOnSide()){
            using var keyPath=Shape(key,2*k);
            using var brush=Titanium(key,0);
            using var edge=new Pen(Color.FromArgb(64,64,69),.8f*k);
            g.FillPath(brush,keyPath);g.DrawPath(edge,keyPath);
        }
        using var dark=new SolidBrush(Color.FromArgb(35,36,39));
        using var edgeLight=new SolidBrush(Color.FromArgb(217,219,223));
        using var metal=Titanium(body,78);
        using var glint=Titanium(body,161);
        Layer(0,dark);Layer(.9f,edgeLight);Layer(1.6f,metal);Layer(3.4f,glint);
        // Thin antenna breaks on the rim, mirrored on each side.
        foreach(float y in new[]{body.Top+radius+18*k,body.Bottom-radius-18*k}){
            foreach(float x in new[]{body.Left+k,body.Right-5*k})
                g.FillRectangle(dark,x,y,4*k,2*k);
        }
        Layer(4.5f,dark);Layer(5.5f,Brushes.Black);
        using var glass=new SolidBrush(Color.FromArgb(15,15,17));
        Layer(7,glass);
        // Earpiece stays entirely within the bezel, outside the stream.
        float cx=body.Left+body.Width/2;
        Style.Round(g,Color.FromArgb(54,55,58),new(cx-32*k,body.Top+7*k,64*k,3.6f*k),1.8f*k);
        Style.Round(g,Color.Black,new(cx-31*k,body.Top+7.3f*k,62*k,2.6f*k),1.3f*k);
        for(int i=-14;i<=14;i++)g.FillEllipse(dark,cx+(2*i-.5f)*k,body.Top+8*k,k,k);
    }
}
