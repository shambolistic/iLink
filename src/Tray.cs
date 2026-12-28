namespace ILink;

sealed partial class Viewer
{
    readonly NotifyIcon tray=new();
    readonly ViewerMenu trayMenu=new();
    RegisteredWaitHandle? wakeListener;
    bool inTray,quitRequested,restoreSound,tipShown;

    void SetupTray(EventWaitHandle wake){
        tray.Icon=Icon;
        tray.Text="iLink • iPhone screen sharing is active";
        trayMenu.Items.Add("Open iLink",null,(_,_)=>RestoreViewer());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Stop sharing and quit",null,(_,_)=>QuitViewer()).ForeColor=Style.Red;
        tray.ContextMenuStrip=trayMenu;
        tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)RestoreViewer();};
        tray.BalloonTipClicked+=(_,_)=>RestoreViewer();
        Shown+=(_,_)=>{
            wakeListener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>{
                try{BeginInvoke(RestoreViewer);}
                catch(InvalidOperationException){/* The viewer has already closed. */}
            },null,Timeout.Infinite,false);
        };
    }

    void HideInTray(){
        sharing?.Close();
        Release();
        pairing?.Cancel();
        if(fullscreen)ToggleFull();
        if(phoneOnly)SwitchFrame(false);
        restoreSound=!video.Muted;
        if(restoreSound)video.ToggleSound();
        if(!video.Muted){
            // A failed mute must not leave a hidden player making sound.
            MessageBox.Show(this,"Could not mute playback. Use Stop to disconnect or try closing again.","iLink");
            return;
        }
        inTray=true;
        tray.Visible=true;
        Hide();
        UpdateUi();
        if(!tipShown){
            tipShown=true;
            tray.ShowBalloonTip(4500,"iLink is still sharing your iPhone",
                "Open iLink to return. Right-click the tray icon to stop sharing and quit.",ToolTipIcon.Info);
        }
    }

    void RestoreViewer(){
        if(closing||quitRequested)return;
        if(inTray){
            inTray=false;
            Show();
            tray.Visible=false;
            if(restoreSound && video.Muted)video.ToggleSound();
            restoreSound=false;
            UpdateUi();
        }
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        BringToFront();
        Activate();
        video.Refresh();
    }

    void QuitViewer(){
        if(closing||quitRequested)return;
        quitRequested=true;
        Close();
    }

    void CleanupTray(){
        wakeListener?.Unregister(null);
        tray.Visible=false;
        tray.Dispose();
        trayMenu.Dispose();
    }
}
