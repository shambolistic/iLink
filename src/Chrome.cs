using System.Drawing.Drawing2D;
namespace ILink;

// Keep the native popup's keyboard navigation and dismissal behavior.
sealed class ViewerMenu : ContextMenuStrip
{
    public ViewerMenu(){
        ShowImageMargin=false;
        Renderer=new RendererStyle();
        Font=new Font("Segoe UI",10);
        ForeColor=Style.Ink;
        BackColor=Color.White;
    }
    protected override void OnItemAdded(ToolStripItemEventArgs e){
        base.OnItemAdded(e);
        if(e.Item is ToolStripMenuItem item){
            int pad=(int)Math.Round(6*DeviceDpi/96d);
            item.Padding=new Padding(pad*2,pad,pad*2,pad);
        }
    }
    sealed class RendererStyle : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Color.White);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            using var p=new Pen(Style.Line);
            e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(!e.Item.Selected||!e.Item.Enabled)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Style.Round(e.Graphics,Style.Blue,new(4,1,e.Item.Width-8,e.Item.Height-2),7);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            e.TextColor=!e.Item.Enabled?Style.Secondary:e.Item.Selected?Color.White:e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using var p=new Pen(Style.Line);
            e.Graphics.DrawLine(p,12,e.Item.Height/2,e.Item.Width-12,e.Item.Height/2);
        }
    }
}

sealed class SessionBar : Control
{
    string source="",metrics="",action="";
    bool ready;
    public SessionBar(){DoubleBuffered=true;ResizeRedraw=true;AccessibleRole=AccessibleRole.StatusBar;}
    public void UpdateState(string name,string details,string hint,bool connected){
        if((name,details,hint,connected)==(source,metrics,action,ready))return;
        (source,metrics,action,ready)=(name,details,hint,connected);
        Text=AccessibleName=string.Join("   •   ",new[]{name,details,hint}.Where(s=>s.Length>0));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        float k=DeviceDpi/96f;
        int margin=(int)(17*k),start=(int)(32*k);
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
            TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var dot=new SolidBrush(ready?Color.FromArgb(39,177,93):Color.FromArgb(161,162,169));
        g.FillEllipse(dot,margin,Height/2f-4*k,8*k,8*k);
        int nameW=TextRenderer.MeasureText(g,source,Font,new Size(int.MaxValue,Height),flags & ~TextFormatFlags.EndEllipsis).Width+4;
        TextRenderer.DrawText(g,source,Font,new Rectangle(start,0,nameW,Height),Style.Ink,flags);
        int x=start+nameW+margin;
        int metaW=TextRenderer.MeasureText(g,metrics,Font,new Size(int.MaxValue,Height),flags & ~TextFormatFlags.EndEllipsis).Width+4;
        if(metrics!=""&&Width-x-metaW-2*margin>140*k){
            TextRenderer.DrawText(g,metrics,Font,new Rectangle(x,0,metaW,Height),Style.Secondary,flags);
            x+=metaW+margin;
        }
        if(Width>margin+x)TextRenderer.DrawText(g,action,Font,new Rectangle(x,0,Width-margin-x,Height),
            Style.Secondary,flags|TextFormatFlags.Right);
    }
}
