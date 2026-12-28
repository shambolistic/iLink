using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace ILink;

// Only start on an explicit pairing request. A user's saved, disconnected phone
// may be a different device. Never pair based on a cached device name alone.
internal static class PairPhone
{
    public static async Task<string> RunAsync(Func<bool> ready,CancellationToken cancel){
        var selector=BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
        long end=Environment.TickCount64+90000;
        while(!cancel.IsCancellationRequested && Environment.TickCount64<end){
            if(ready())return "Mouse and keyboard connected";
            var all=await DeviceInformation.FindAllAsync(selector).AsTask(cancel);
            var phones=all.Where(p=>p.Name.Contains("iPhone",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(phones.Length>1)return "Multiple iPhones connected. Disconnect the others to pair.";
            if(phones.Length==1){
                using var phone=await BluetoothLEDevice.FromIdAsync(phones[0].Id).AsTask(cancel);
                if(phone?.ConnectionStatus==BluetoothConnectionStatus.Connected){
                    var pairing=phone.DeviceInformation.Pairing;
                    if(pairing.IsPaired)return "Paired in Windows. Enable AssistiveTouch and select the PC.";
                    if(pairing.CanPair){
                        cancel.ThrowIfCancellationRequested();
                        var result=await pairing.PairAsync().AsTask(cancel);
                        // Pairing initiated by iOS can win the race against PairAsync.
                        // Let the user's confirmation and HID subscriptions settle.
                        for(int i=0;i<24;i++){
                            if(ready())return "Mouse and keyboard connected";
                            if(result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired ||
                               phone.DeviceInformation.Pairing.IsPaired)
                                return "Windows pairing complete. Waiting for the iPhone to enable input.";
                            await Task.Delay(500,cancel);
                        }
                        return "Windows pairing result — "+result.Status+". If prompted, finish on both devices.";
                    }
                }
            }
            await Task.Delay(650,cancel);
        }
        return "No connected iPhone found. Tap the PC under Bluetooth on your phone and retry.";
    }
}
