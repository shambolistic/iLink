// iLink, GPL-3.0. Native declarations adapted from TouchMirror, see NOTICES.md.
using System.Runtime.InteropServices;
namespace ILink;
sealed class Mirror : IDisposable
{
    const string Library="iPhoneMirror.Core";
    const uint ApiVersion=18;
    [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int im_wireless_receiver_start_ex(string name,string file,uint w,uint h,uint fps);
    [DllImport(Library)] static extern void im_wireless_receiver_stop();
    [DllImport(Library)] static extern int im_wireless_receiver_get_status(out int running,out int ready);
    [DllImport(Library)] static extern int im_refresh_wireless_devices([Out]DeviceInfo[]? devices,ref uint count);
    [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int im_wireless_session_create(string id,ref CaptureOptions opts,out ulong handle);
    [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int im_is_libusb0_device_available(string id,out int ok);
    [DllImport(Library)] static extern int im_session_set_audio_enabled(ulong handle,int enabled);
    ulong session;
    IntPtr window;
    bool initialized,server,usb;
    long retry,probe;
    public bool Live {get;private set;}
    public bool Ready {get;private set;}
    public bool Muted {get;private set;}
    public bool Wired {get;private set;}
    public bool Cable {get;private set;}
    public bool StreamingUsb => usb && session!=0;
    public Size Frame {get;private set;}
    public double Fps {get;private set;}
    public ulong Frames {get;private set;}
    public ulong Samples {get;private set;}
    public string Error {get;private set;}="";
    public bool Enabled {get;private set;}
    public void Start(IntPtr hwnd){
        window=hwnd;
        if(!initialized){
            if(im_api_version()!=ApiVersion||im_initialize()!=0)throw new InvalidOperationException("Video engine unavailable");
            initialized=true;
        }
        Enabled=true;
        Error="";
        retry=probe=0;
    }
    DeviceInfo[] List(bool air){
        uint n=0;
        int Call(DeviceInfo[]? d) => air?im_refresh_wireless_devices(d,ref n):im_refresh_devices_ex(d,ref n,0);
        if(Call(null)!=0||n==0||n>64)return [];
        var list=new DeviceInfo[n];
        for(int i=0;i<n;i++)list[i]=new(){StructSize=(uint)Marshal.SizeOf<DeviceInfo>(),ApiVersion=ApiVersion,
            Udid="",Name="",ProductType="",OsVersion="",ConnectionType="",Status=""};
        return Call(list)==0?list.Take((int)n).ToArray():[];
    }
    void Connect(string id,bool byUsb){
        usb=byUsb;
        var opt=new CaptureOptions{StructSize=(uint)Marshal.SizeOf<CaptureOptions>(),ApiVersion=ApiVersion,
            TargetFps=60,PlayAudio=Muted?0:1,AudioVolume=1,Reserved=new uint[5]};
        int code=usb?im_session_create(id,ref opt,out session):im_wireless_session_create(id,ref opt,out session);
        if(code!=0 || session==0 || im_session_attach_preview(session,window)!=0){
            Error=usb?"USB unavailable. Try AirPlay.":"Reconnect from Screen Mirroring.";
            Drop();
        }else Error="";
    }
    public void Tick(){
        if(!Enabled)return;
        var now=Environment.TickCount64;
        if(now>=probe && session==0){
            probe=now+3000;
            var phones=List(false).Where(d=>d.UsbConnected!=0 && !string.IsNullOrEmpty(d.Udid)).ToArray();
            Cable=phones.Length>0;
            Wired=phones.Length==1 && im_is_libusb0_device_available(phones[0].Udid,out var ok)==0 && ok==1;
            if(Wired && session==0 && now>=retry && !server)Connect(phones[0].Udid,true);
        }
        if(!server && session==0 && now>=retry){
            var path=Path.Combine(AppContext.BaseDirectory,"Wireless","iPhoneMirror.WirelessHost.exe");
            server=im_wireless_receiver_start_ex("iLink",path,1920,1080,60)==0;
            if(!server){Error="AirPlay failed to start. Retry in a moment.";retry=now+8000;return;}
            Error="";
        }
        if(server){
            im_wireless_receiver_get_status(out var running,out var ready);
            Ready=ready!=0;
            if(running==0){Stop();Error="AirPlay stopped. Click Start to retry.";return;}
            if(session==0 && Ready && now>=retry){
                var clients=List(true);
                if(clients.Length==1) Connect(clients[0].Udid,false);
                else if(clients.Length>1)Error="Disconnect extra AirPlay senders.";
                else if(Error!="AirPlay disconnected")Error="";
            }
        }
        if(session==0)return;
        var s=new CaptureStatus{StructSize=(uint)Marshal.SizeOf<CaptureStatus>(),ApiVersion=ApiVersion,Message=""};
        if(im_session_get_status(session,ref s)!=0||s.State is CaptureState.Stopped or CaptureState.Error){
            Error=s.State==CaptureState.Error?"Video interrupted. Reconnect your phone.":"";
            Drop();return;
        }
        // AirPlay reports WaitingForDevice on disconnect, even with an
        // attached preview. Never leave the last frame interactive.
        if(s.State!=CaptureState.Streaming){
            if(!usb && s.State==CaptureState.WaitingForDevice){
                Error="AirPlay disconnected";
                Drop();
            }else ClearPicture();
            return;
        }
        var f=new VideoFrameInfo{StructSize=(uint)Marshal.SizeOf<VideoFrameInfo>(),ApiVersion=ApiVersion};
        uint bytes=0;
        int result=im_session_copy_latest_video_frame(session,ref f,null,ref bytes,0,0);
        if(result is 0 or -3 && f.Width>0 && f.Height>0)Frame=new((int)f.Width,(int)f.Height);
        else if(s.Width>0 && s.Height>0)Frame=new((int)s.Width,(int)s.Height);
        Fps=s.Fps;Frames=s.VideoFrames;Samples=s.AudioPackets;
        Live=!Frame.IsEmpty && Frames>0;
    }
    public void ToggleSound(){
        if(session==0||im_session_set_audio_enabled(session,Muted?1:0)==0)Muted=!Muted;
    }
    public void Refresh(){if(session!=0)im_session_force_preview_refresh(session);}
    void ClearPicture(){
        Live=false;Frame=Size.Empty;Frames=Samples=0;Fps=0;
    }
    void Drop(){
        if(session!=0){
            im_session_detach_preview(session,window);im_session_stop(session);im_session_destroy(session);session=0;
        }
        ClearPicture();retry=Environment.TickCount64+1600;
    }
    public void Stop(){
        Drop();
        if(server)im_wireless_receiver_stop();
        Enabled=Ready=server=false;
    }
    public void Dispose(){Stop();if(initialized)im_shutdown();initialized=false;}


    private enum CaptureState:int{Idle,ActivatingUsb,WaitingForDevice,Handshaking,Streaming,Stopping,Stopped,Error}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct DeviceInfo
    {
        public uint StructSize,ApiVersion,DeviceId,MuxPort;public int State,UsbConnected,PairRecordPresent,LockdownAccessible;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Udid;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string ProductType;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string OsVersion;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string ConnectionType;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=192)]public string Status;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct CaptureOptions{public uint StructSize,ApiVersion,RequestedWidth,RequestedHeight,TargetFps;public int PlayAudio;public float AudioVolume;[MarshalAs(UnmanagedType.ByValArray,SizeConst=5)]public uint[] Reserved;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct CaptureStatus
    {
        public uint StructSize,ApiVersion;public CaptureState State;public uint Width,Height;public double Fps,LatencyMs;public ulong VideoFrames,AudioPackets;public uint AudioSampleRate,AudioChannels;public int FailureKind,FailureStage,ErrorCode;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=192)]public string Message;
    }
    [StructLayout(LayoutKind.Sequential)]private struct VideoFrameInfo{public uint StructSize,ApiVersion,Width,Height,Stride,PixelFormat;public long Timestamp100Ns;}

    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_initialize();
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern uint im_api_version();
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern void im_shutdown();
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)]private static extern int im_refresh_devices_ex([Out]DeviceInfo[]? devices,ref uint count,int refreshMetadata);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)]private static extern int im_session_create([MarshalAs(UnmanagedType.LPWStr)]string udid,ref CaptureOptions options,out ulong handle);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_session_stop(ulong handle);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern void im_session_destroy(ulong handle);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_session_get_status(ulong handle,ref CaptureStatus status);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_session_copy_latest_video_frame(ulong handle,ref VideoFrameInfo info,[Out]byte[]? buffer,ref uint bufferSize,uint maxWidth,uint maxHeight);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_session_attach_preview(ulong handle,IntPtr hwnd);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern void im_session_detach_preview(ulong handle,IntPtr hwnd);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern int im_session_force_preview_refresh(ulong handle);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]private static extern IntPtr im_last_error();
}
