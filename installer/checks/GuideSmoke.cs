namespace ILink;

sealed partial class Viewer
{
    internal static void CheckOnboarding(){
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
        v.CleanupTray();
        v.clock.Dispose();
        v.hints.Dispose();
    }
}
