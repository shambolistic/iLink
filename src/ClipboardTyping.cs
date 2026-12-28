using TouchMirror;

namespace ILink;

internal static class ClipboardTyping
{
    // USB keyboard usage IDs for the US English hardware layout on the phone.
    const string Plain="abcdefghijklmnopqrstuvwxyz1234567890 -=[]\\;'\u0060,./";
    const string Shifted="ABCDEFGHIJKLMNOPQRSTUVWXYZ!@#$%^&*() _+{}|:\"~<>?";
    internal static bool TryEncode(string text,out List<byte[]> reports){
        reports=[];
        // Never synthesize Return, Tab or shortcuts from clipboard text.
        if(text.Length is 0 or >512)return false;
        foreach(char ch in text){
            int pos=Plain.IndexOf(ch);
            bool shift=pos<0;
            if(shift)pos=Shifted.IndexOf(ch);
            if(pos<0){reports.Clear();return false;}
            byte code=(byte)(pos<36?pos+4:pos+8);
            if(code>=0x32)code++; // skip non-US # and ~
            reports.Add(shift?[0xe1,code]:[code]);
        }
        return true;
    }
}

sealed partial class Viewer
{
    CancellationTokenSource? typing;
    async void PasteWindows(){
        if(typing!=null||!CanSend||buttons!=0)return;
        var device=hid!;
        pressed.Clear();
        if(!device.SendKeyboard([])){Release();return;}
        string text;
        try{
            if(Clipboard.ContainsFileDropList()){
                string[] paths=Clipboard.GetFileDropList().Cast<string>().ToArray();
                if(paths.Length>0){ShowSharing(paths);return;}
            }
            text=Clipboard.GetText();
        }
        catch(System.Runtime.InteropServices.ExternalException){
            hints.Show("The clipboard is busy. Try again.",canvas,14,14,2400);return;
        }
        if(!ClipboardTyping.TryEncode(text,out var reports)){
            hints.Show("Use Share for long text, line breaks or emoji.",canvas,14,14,4000);
            return;
        }
        using var request=typing=new CancellationTokenSource();
        try{
            if(text.Length>32)hints.Show("Typing on iPhone   ·   Esc to stop",canvas,14,14,2200);
            foreach(var keys in reports){
                // Bound the number of outstanding reports on slow Bluetooth adapters.
                while(CanSend&&device.PendingReports>3)await Task.Delay(12,request.Token);
                if(request.IsCancellationRequested||!CanSend||device!=hid)return;
                if(!device.SendKeyboard(keys)||!device.SendKeyboard([])){Release();return;}
                await Task.Delay(20,request.Token);
            }
        }
        catch(OperationCanceledException){}
        finally{if(typing==request)typing=null;}
    }
}
