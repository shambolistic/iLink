using System.Drawing.Drawing2D;

namespace ILink;

internal enum Symbol { Sound, Silent, Bluetooth, Pointer, Pin, Expand, Settings, Stop, Start, Screens, Phone, Check, Keyboard, Info, Share }
internal static class Style
{
    internal static readonly Color Ground=Color.FromArgb(243,244,248), Ink=Color.FromArgb(29,29,32),
        Secondary=Color.FromArgb(93,95,105), Blue=Color.FromArgb(0,101,218), Green=Color.FromArgb(15,127,70),
        Red=Color.FromArgb(203,46,48), Line=Color.FromArgb(225,226,233), Tint=Color.FromArgb(228,239,255);
    internal static void Round(Graphics g,Color c,RectangleF r,float radius){
        using var brush=new SolidBrush(c);
        g.FillRoundedRectangle(brush,r,new SizeF(2*radius,2*radius));
    }
    internal static void Hero(Graphics g,Symbol symbol,int x,int y,int size){
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(x,y);g.ScaleTransform(size/80f,size/80f);
        var rect=new RectangleF(2,1,76,76);
        Round(g,Color.FromArgb(32,32,76,201),new RectangleF(2,4,76,76),20);
        using var fill=new LinearGradientBrush(rect,Color.FromArgb(54,190,255),Color.FromArgb(83,66,237),58f);
        fill.InterpolationColors=new ColorBlend{
            Colors=[Color.FromArgb(65,199,255),Color.FromArgb(15,128,255),Color.FromArgb(95,68,235)],Positions=[0,.55f,1]};
        g.FillRoundedRectangle(fill,rect,new SizeF(40,40));
        Glyph(g,symbol,Color.White,15,14,50);
        g.Restore(state);
    }
    internal static void Glyph(Graphics g,Symbol s,Color color,float x,float y,float size){
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(x,y);g.ScaleTransform(size/24f,size/24f);
        using var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        using var b=new SolidBrush(color);
        void Lines(params PointF[] points)=>g.DrawLines(p,points);
        void Box(float l,float t,float w,float h,float r)=>g.DrawRoundedRectangle(p,new RectangleF(l,t,w,h),new SizeF(r,r));
        switch(s){
            case Symbol.Sound:case Symbol.Silent:
                Lines(new(11,4),new(5.5f,9),new(2,9),new(2,15),new(5.5f,15),new(11,20),new(11,4));
                if(s==Symbol.Sound){g.DrawArc(p,7,6,10,12,-48,96);g.DrawArc(p,3,2,18,20,-46,92);}
                else{g.DrawLine(p,16,9,22,15);g.DrawLine(p,16,15,22,9);}break;
            case Symbol.Bluetooth:Lines(new(5,6),new(18,17),new(11,22),new(11,2),new(18,7),new(5,18));break;
            case Symbol.Pointer:Lines(new(4,3),new(20,12),new(13,14),new(10,21),new(4,3));break;
            case Symbol.Pin:
                Lines(new(9,3),new(21,15),new(15,15),new(11,19),new(5,13),new(9,9),new(9,3));
                g.DrawLine(p,8,16,3,21);break;
            case Symbol.Expand:
                for(int i=0;i<4;i++){Lines(new(4,10),new(4,4),new(10,4));g.TranslateTransform(24,0);g.RotateTransform(90);}break;
            case Symbol.Settings:
                g.DrawEllipse(p,4.5f,4.5f,15,15);g.DrawEllipse(p,9,9,6,6);g.TranslateTransform(12,12);
                p.Width=2.7f;
                for(int i=0;i<8;i++){g.DrawLine(p,0,-7.6f,0,-9.5f);g.RotateTransform(45);}break;
            case Symbol.Stop:g.DrawEllipse(p,2,2,20,20);Round(g,color,new(8,8,8,8),1.6f);break;
            case Symbol.Start:g.FillPolygon(b,new Point[]{new(6,3),new(21,12),new(6,21)});break;
            case Symbol.Screens:
                p.Width=1.5f;Box(1.5f,8.5f,15,12,2.4f);
                using(var path=new GraphicsPath()){
                    path.AddRoundedRectangle(new RectangleF(7.5f,3.5f,15,12),new SizeF(2.4f,2.4f));
                    g.ExcludeClip(new Rectangle(0,7,18,16));g.DrawPath(p,path);
                }break;
            case Symbol.Phone:Box(5.6f,1.5f,12.8f,21,3);g.DrawLine(p,10.5f,4.5f,13.5f,4.5f);g.DrawLine(p,10,19.5f,14,19.5f);break;
            case Symbol.Check:Lines(new(4,12),new(10,18),new(20,6));break;
            case Symbol.Keyboard:Box(1,5,22,14,2);
                for(int i=0;i<5;i++)for(int j=0;j<2;j++)g.FillEllipse(b,4+i*3.5f,8+j*3,1.8f,1.8f);
                g.DrawLine(p,8,15.5f,16,15.5f);break;
            case Symbol.Share:
                Lines(new(7,9),new(4,9),new(4,21),new(20,21),new(20,9),new(17,9));
                Lines(new(8,6),new(12,2),new(16,6));g.DrawLine(p,12,2,12,15);break;
            case Symbol.Info:g.DrawEllipse(p,2,2,20,20);g.DrawLine(p,12,11,12,17);g.FillEllipse(b,10.8f,6,2.4f,2.4f);break;
        }
        g.Restore(state);
    }
}

// Keep native button semantics, keyboard navigation and UI Automation.
internal sealed class SoftButton : Button
{
    internal Symbol? IconKind {get; private set;}
    internal bool Caption=true, Primary, Link;
    bool over,down;
    public SoftButton(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseMnemonic=false;
        Cursor=Cursors.Hand;DoubleBuffered=true;
        Font=new Font("Segoe UI Semibold",10);BackColor=Color.White;ForeColor=Style.Ink;
    }
    internal void ShowIcon(Symbol symbol,bool caption=false){
        if(IconKind==symbol&&Caption==caption)return;
        IconKind=symbol;Caption=caption;Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor??Style.Ground);
        float k=DeviceDpi/96f;
        bool tool=IconKind!=null;
        var bg=!Enabled&&!tool?Style.Line:BackColor;
        var fg=!Enabled?(tool?Color.FromArgb(155,157,164):Style.Secondary):ForeColor;
        float radius=Height/2f-1;
        var rect=new RectangleF(1,1,Width-2,Height-2);
        if(!Link)Style.Round(g,bg,rect,radius);
        if(Enabled&&(over||down))Style.Round(g,Color.FromArgb(down?34:15,Primary?Color.White:Style.Ink),rect,radius);
        int inset=0;
        if(IconKind is {} icon){
            float size=21*k;
            Style.Glyph(g,icon,fg,Caption?11*k:(Width-size)/2,(Height-size)/2,size);
            if(Caption)inset=(int)(25*k);
        }
        if(Caption)TextRenderer.DrawText(g,Text,Font,new Rectangle(inset,0,Width-inset,Height),fg,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-7,-6),fg,bg);
    }
}
