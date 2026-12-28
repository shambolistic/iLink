using System.Diagnostics;
using System.Net.NetworkInformation;
using Windows.Devices.Bluetooth;
using Windows.Devices.Radios;
namespace ILink;

sealed partial class Viewer
{
    SetupGuide? guide;
    bool viewOnly;
    string SetupFile=>Path.Combine(Path.GetDirectoryName(diag)!,"setup-v1.txt");

    async Task FirstLaunch(){
        string choice="";
        try{if(File.Exists(SetupFile))choice=File.ReadAllText(SetupFile).Trim();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        viewOnly=choice=="view";
        if(choice is "view" or "control")await Power();
        else OpenGuide(false);
    }
    void OpenGuide(bool returning){
        if(guide!=null||busy||closing)return;
        if(fullscreen)ToggleFull();
        Release();
        var g=guide=new SetupGuide{Dock=DockStyle.Fill,Returning=returning};
        Controls.Add(g);g.BringToFront();
        top.Visible=status.Visible=false;
        g.Next.Click+=async (_,_)=>await GuideNext(g);
        g.Other.Click+=async (_,_)=>await FinishGuide(g,true);
        g.Back.Click+=(_,_)=>{
            pairing?.Cancel();
            if(g.Page==0){
                if(viewOnly&&hid!=null)_=StopBt();
                LeaveGuide(g);return;
            }
            g.Go(g.Page-1);UpdateGuide();
        };
        g.Help.Click+=async (_,_)=>{
            if(g.Page==0 && g.Media){await CheckPC(g);return;}
            try{
                string uri=g.Page switch{0=>"ms-settings:optionalfeatures",1=>"windowsdefender://network",_=>"ms-settings:bluetooth"};
                Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
            }catch(Exception){
                MessageBox.Show(this,"Open Windows Settings and search for "+(g.Page switch{0=>"Optional features",1=>"Firewall",_=>"Bluetooth"})+".","iLink");
            }
        };
        _=CheckPC(g);
    }

    async Task CheckPC(SetupGuide g){
        if(g.Pending)return;
        g.Checked=false;g.Pending=true;
        g.Media=File.Exists(Path.Combine(Environment.SystemDirectory,"mfplat.dll"));
        g.ControlAvailable=false;
        try{g.Online=NetworkInterface.GetIsNetworkAvailable();}
        catch(NetworkInformationException){g.Online=false;}
        g.Network=g.Online?"Network connection detected":"No active network. Connect to Wi-Fi or Ethernet.";
        UpdateGuide();
        try{
            var adapter=await BluetoothAdapter.GetDefaultAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            if(adapter==null)g.Bluetooth="No Bluetooth radio found. Turn on Bluetooth or use View only.";
            else if(!adapter.IsPeripheralRoleSupported)
                g.Bluetooth="This adapter lacks Bluetooth LE peripheral support. You can still view the screen.";
            else{
                var radio=await adapter.GetRadioAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(4));
                g.ControlAvailable=radio?.State is RadioState.On;
                g.Bluetooth=g.ControlAvailable?"Bluetooth LE ready   •   "+RadioName.Read(adapter.BluetoothAddress):
                    "Bluetooth is off or unavailable. Turn it on for mouse and keyboard control.";
            }
        }catch(Exception){g.Bluetooth="Couldn’t check Bluetooth. You can try pairing after screen sharing.";}
        finally{
            g.Pending=false;g.Checked=true;
            if(guide==g&&!closing)UpdateGuide();
        }
    }
    void UpdateGuide(){
        if(guide is not {} g || closing)return;
        g.Problem=g.Page==2?btError:appError!=""?appError:video.Error;
        g.Render(video.Ready,video.Live,hid?.Running==true,hid?.Ready==true,
                 hid?.Radio??Environment.MachineName,pairing!=null);
    }
    async Task GuideNext(SetupGuide g){
        if(g.Pending||closing)return;
        if(g.Page==2&&video.Live&&hid?.Ready==true){await FinishGuide(g,false);return;}
        if(g.Page==2&&video.Live&&hid?.Running==true){
            if(pairing!=null){pairing.Cancel();return;}
            g.PairResult="";
            g.PairResult=await RequestPairing();
            if(!closing&&guide==g)UpdateGuide();
            return;
        }
        g.Pending=true;
        try{
            if(g.Page==0||!video.Live){
                g.Go(1);
                if(!video.Live&&!video.Ready){
                    if(video.Enabled)video.Stop();
                    await Power();
                }
            }else{
                if(g.Page==2)await StopBt();
                if(closing)return;
                g.Go(2);g.PairResult="";
                if(hid==null)await StartBt();
            }
        }finally{g.Pending=false;UpdateGuide();}
    }
    async Task FinishGuide(SetupGuide g,bool only){
        if(g.Pending||closing||!video.Live||(!only&&hid?.Ready!=true))return;
        g.Pending=true;UpdateGuide();
        pairing?.Cancel();
        if(only)await StopBt();
        if(closing)return;
        viewOnly=only;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(diag)!);
            File.WriteAllText(SetupFile,only?"view":"control");
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            MessageBox.Show(this,"Couldn’t save your choice. Setup will open again next time.","iLink");
        }
        LeaveGuide(g);
    }
    void LeaveGuide(SetupGuide g){
        guide=null;
        Controls.Remove(g);g.Dispose();
        Arrange();UpdateUi();
        if(video.Live&&WindowState==FormWindowState.Normal)Fit();
        video.Refresh();
    }
    async Task<string> RequestPairing(){
        if(pairing!=null){pairing.Cancel();return "";}
        using var request=pairing=new();
        UpdateGuide();
        try{return await PairPhone.RunAsync(()=>hid?.Ready==true,request.Token);}
        catch(OperationCanceledException){return "";}
        catch(Exception ex){return "Windows pairing failed ("+ex.HResult.ToString("X")+").";}
        finally{pairing=null;}
    }
}
