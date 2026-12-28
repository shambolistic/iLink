// TouchMirror input tests used by iLink, December 2026. See NOTICES.md.
using System.Drawing;
using TouchMirror;

int count=0;
void Check(bool condition,string message) { if (!condition) throw new Exception(message); count++; }
void Equal(byte[] actual,byte[] expected,string message) => Check(actual.SequenceEqual(expected),message);

Equal(HidReports.Mouse(1,0,32767,-1),[1,0,0,255,127,255],"Mouse report must encode absolute 16-bit coordinates without a report ID prefix.");
Equal(HidReports.Mouse(255,-5,40000,0),[7,0,0,255,127,0],"Mouse values and reserved button bits must be clamped.");
Equal(HidReports.Keyboard([0xE1,0xE4,0x04,0x04,0x05]),[0x12,0,4,5,0,0,0,0],"Modifiers and duplicate keys must form one HID report.");
Equal(HidReports.Keyboard([4,5,6,7,8,9,10]),[0,0,1,1,1,1,1,1],"More than six non-modifier keys must use ErrorRollOver.");
Equal(HidReports.Keyboard([]),new byte[8],"Release must reset all keys and modifiers.");

Check(HidReports.MapPoint(new Point(10,20),new Rectangle(10,20,101,201))==(0,0),"Top-left video pixel must map to the HID origin.");
Check(HidReports.MapPoint(new Point(110,220),new Rectangle(10,20,101,201))==(32767,32767),"Bottom-right video pixel must map to the HID maximum.");
Check(HidReports.MapPoint(new Point(60,120),new Rectangle(10,20,101,201))==(16384,16384),"Video center must map to the HID center.");
Check(HidReports.MapPoint(new Point(-20,999),new Rectangle(10,20,101,201))==(0,32767),"Points outside the video must clamp to its edges.");
Check(HidReports.RotateAbsolute(1000,2000,0)==(1000,2000),"Portrait must preserve absolute coordinates.");
Check(HidReports.RotateAbsolute(1000,2000,1)==(30767,1000),"Left landscape must rotate absolute coordinates.");
Check(HidReports.RotateAbsolute(1000,2000,2)==(2000,31767),"Right landscape must rotate absolute coordinates.");
Check(HidReports.ScanCode(0x1E,false)==4,"Physical A position must encode USB HID usage A.");
Check(HidReports.ScanCode(0x10,false)==0x14,"Physical Q position must preserve layout mapping.");
Check(HidReports.ScanCode(0x1D,true)==0xE4,"Right Control must remain distinct.");
Check(HidReports.ScanCode(0x48,true)==0x52 && HidReports.ScanCode(0x48,false)==0x60,"Up arrow and keypad 8 must remain distinct.");
Check(HidReports.ScanCode(0xFF,false)==0,"Unknown scan codes must not invent a key.");

// Independently parse short HID items to check advertised report lengths.
var sizes=new Dictionary<(int Id,int Type),int>();
int reportId=0,reportSize=0,reportCount=0,depth=0;
for (int i=0;i<HidReports.Map.Length;)
{
    int prefix=HidReports.Map[i++], n=prefix&3; if (n==3) n=4;
    Check(i+n<=HidReports.Map.Length,"Truncated descriptor item.");
    int data=0; for(int j=0;j<n;j++) data|=HidReports.Map[i++]<<(8*j);
    int tag=prefix&0xFC;
    if(tag==0x84) reportId=data;
    if(tag==0x74) reportSize=data;
    if(tag==0x94) reportCount=data;
    if(tag==0xA0) depth++;
    if(tag==0xC0) { depth--; Check(depth>=0,"Unbalanced HID collection."); }
    if(tag==0x80 || tag==0x90) { var key=(reportId,tag); sizes[key]=sizes.GetValueOrDefault(key)+reportSize*reportCount; }
}
Check(depth==0,"HID collections must close.");
Check(sizes[(1,0x80)]==48,"Mouse input descriptor must describe six bytes.");
Check(sizes[(2,0x80)]==64,"Keyboard input descriptor must describe eight bytes.");
Check(sizes[(2,0x90)]==8,"Keyboard LED output must describe one byte.");
// Test the full fitted viewport and rotation: both axes must span the same
// complete logical range, regardless of letterboxing, DPI-sized host or menu.
foreach(var hostSize in new[]{new Size(2560,1256),new Size(2160,1256),new Size(1080,680),new Size(3840,2160)})
foreach(var video in new[]{new Size(1170,2532),new Size(2532,1170)})
{
    var bounds=HidReports.FitVideo(new Rectangle(Point.Empty,hostSize),video);
    Check(bounds.Width<=hostSize.Width&&bounds.Height<=hostSize.Height,"Viewport must stay inside its host.");
    Check(Math.Abs(bounds.Width/(double)bounds.Height-video.Width/(double)video.Height)<0.005,"Viewport preserves source aspect.");
    Check(HidReports.MapPoint(bounds.Location,bounds)==(0,0),"Fitted top-left must reach logical origin.");
    Check(HidReports.MapPoint(new Point(bounds.Right-1,bounds.Bottom-1),bounds)==(32767,32767),"Fitted bottom-right must reach logical maximum.");
    foreach(int turn in new[]{0,1,2})
    {
        int previous=-1;
        for(int px=bounds.Left;px<bounds.Right;px++)
        {
            var p=HidReports.MapPoint(new Point(px,bounds.Top+bounds.Height/2),bounds);
            var r=HidReports.RotateAbsolute(p.X,p.Y,turn);
            int increasing=turn==0?r.X:turn==1?r.Y:32767-r.Y;
            if(previous>=0)Check(increasing>=previous&&increasing-previous<=Math.Ceiling(32767d/(bounds.Width-1))+1,"Sweep crosses the centre continuously, without a dead strip.");
            previous=increasing;
        }
    }
}
var landscape=HidReports.FitVideo(new Rectangle(0,0,2560,1256),new Size(2532,1170));
Check(landscape.Top>0&&landscape.Height<1256,"Landscape top/bottom bars must be excluded (vertical 1:1 regression).");

Console.WriteLine($"PASS — {count} assertions : pointeur absolu, clavier et descripteur HID.");
