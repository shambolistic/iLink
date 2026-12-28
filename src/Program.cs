using System.Diagnostics;
using System.Runtime.InteropServices;
using TouchMirror;
namespace ILink;
static class Program{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);

    static void WakeViewer(EventWaitHandle wake){
        // Pass foreground permission only to this executable in this desktop session.
        using var current=Process.GetCurrentProcess();
        foreach(var other in Process.GetProcessesByName(current.ProcessName)){
            using(other){
                try{
                    if(other.Id!=current.Id && other.SessionId==current.SessionId &&
                       string.Equals(other.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)){
                        AllowSetForegroundWindow(other.Id);
                        break;
                    }
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
        wake.Set();
    }
    [STAThread]static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args.Contains("--radio-test")){
            var adapter=Windows.Devices.Bluetooth.BluetoothAdapter.GetDefaultAsync().AsTask().GetAwaiter().GetResult();
            File.WriteAllText("radio-test.txt",RadioName.Read(adapter.BluetoothAddress));return;
        }
        using var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\iLink-iOS-Reopen-01");
        using var single=new Mutex(true,@"Local\iLink-iOS-Viewer-01",out var first);
        if(!first){
            if(!args.Contains("--test"))WakeViewer(wake);
            return;
        }
        if(args.Contains("--test")){
            try{
                var fit=HidReports.FitVideo(new(0,0,500,500),new(200,400));
                if(fit!=new Rectangle(125,0,250,500)||HidReports.MapPoint(new(374,499),fit)!=(32767,32767)||
                   HidReports.Keyboard([0xe1,4])[0]!=2||HidReports.ScanCode(0x1E,false)!=4||
                   !HidReports.Mouse(1,32767,0,-1).SequenceEqual(new byte[]{1,255,127,0,0,255}))throw new Exception("Input mapping");
                using var panel=new Panel();
                using var video=new Mirror();
                video.Start(panel.Handle);
                for(int i=0;i<15&&!video.Ready&&!video.Live;i++){video.Tick();Thread.Sleep(200);}
                File.WriteAllText("selftest.txt",$"Mapping OK, AirPlay={video.Ready}, USB={video.Cable}, wired capture={video.Wired}, {video.Error}");
            }catch(Exception e){File.WriteAllText("selftest.txt",e.ToString());}
            return;
        }
        using var installed=new Mutex(true,@"Local\shambolistic.iLink.Installed");
        Application.Run(new Viewer(wake));
    }
}
