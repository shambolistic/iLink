// Adapted from TouchMirror for iLink, December 2026. See NOTICES.md.
using System.Runtime.InteropServices.WindowsRuntime;
using System.Diagnostics;
using System.Threading.Channels;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace TouchMirror;

internal sealed class BluetoothHid : IDisposable, IAsyncDisposable
{
    private GattServiceProvider? provider;
    private GattServiceProvider? batteryProvider;
    private bool advertising, batteryAdvertising;
    private GattLocalCharacteristic? mouse, keyboard;
    private readonly record struct Outgoing(bool Mouse, byte[]? Data, long Generation, bool Motion=false, long MotionVersion=0);
    private readonly Channel<Outgoing> queue = Channel.CreateBounded<Outgoing>(new BoundedChannelOptions(128)
    {
        SingleReader=true,
        FullMode=BoundedChannelFullMode.Wait
    });
    private readonly object motionGate = new();
    private int motionX=HidReports.AbsoluteMaximum/2, motionY=HidReports.AbsoluteMaximum/2, motionWheel;
    private byte motionButtons;
    private bool motionQueued;
    private long motionVersion;
    private readonly CancellationTokenSource cancellation = new();
    private readonly SemaphoreSlim transmit = new(1,1);
    private readonly Task pump;
    private long generation;
    private volatile bool disposed, faulted, suspended, stopping;
    private byte[] mouseValue = HidReports.Mouse(0,HidReports.AbsoluteMaximum/2,HidReports.AbsoluteMaximum/2,0), keyboardValue = new byte[8];
    private byte lastSentMouseButtons;
    private readonly long[] buttonDownAt=[0,0,0];
    private static readonly TimeSpan MinimumClickHold=TimeSpan.FromMilliseconds(35);
    // BLE notifications are not acknowledged by the receiving input stack.  A
    // duplicated neutral report is cheap, but prevents the rare "stuck touch"
    // caused by iOS missing the single button-up notification.
    private static readonly TimeSpan ReleaseConfirmationDelay=TimeSpan.FromMilliseconds(18);
    private static readonly TimeSpan MinimumMotionInterval=TimeSpan.FromMilliseconds(16);
    private long lastMotionSentAt;
    private long lastMotionTrace;
    public event Action<string>? Status;
    public event Action<string>? MouseTrace;
    public string Radio { get; private set; } = Environment.MachineName;
    public string Diagnostics => $"hid={provider?.AdvertisementStatus} mouse={mouse?.SubscribedClients.Count??0} keyboard={keyboard?.SubscribedClients.Count??0} suspended={suspended} failed={faulted}";
    public long SessionGeneration => Interlocked.Read(ref generation);
    public bool Running => !faulted && !disposed &&
        provider?.AdvertisementStatus == GattServiceProviderAdvertisementStatus.Started;
    public bool Ready
    {
        get
        {
            if (!Running || stopping || suspended || mouse == null || keyboard == null) return false;
            var m = mouse.SubscribedClients;
            var k = keyboard.SubscribedClients;
            return m.Count == 1 && k.Count == 1 && m[0].Session.DeviceId.Id == k[0].Session.DeviceId.Id;
        }
    }
    private static Guid Uuid(ushort value) => new($"0000{value:x4}-0000-1000-8000-00805f9b34fb");

    public BluetoothHid() { pump = PumpAsync(); }
    public async Task StartAsync(bool batteryService=false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (provider != null) return;
        var adapter = await BluetoothAdapter.GetDefaultAsync().AsTask(cancellation.Token);
        if (adapter == null || !adapter.IsPeripheralRoleSupported)
            throw new InvalidOperationException("Turn on Bluetooth. Mouse control requires a Bluetooth LE adapter with peripheral support.");
        Radio=ILink.RadioName.Read(adapter.BluetoothAddress);
        var result = await GattServiceProvider.CreateAsync(Uuid(0x1812)).AsTask(cancellation.Token);
        if (result.Error != BluetoothError.Success)
            throw new InvalidOperationException($"Windows could not start mouse control ({result.Error}). Check Bluetooth and retry.");
        provider = result.ServiceProvider;
        try
        {
            if (batteryService) {
            var batteryResult = await GattServiceProvider.CreateAsync(Uuid(0x180F)).AsTask(cancellation.Token);
            if (batteryResult.Error != BluetoothError.Success) throw new InvalidOperationException("Service batterie : " + batteryResult.Error);
            batteryProvider = batteryResult.ServiceProvider;
            var battery = await batteryProvider.Service.CreateCharacteristicAsync(Uuid(0x2A19), new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.Read,
                StaticValue = new byte[] {100}.AsBuffer(), // Virtual mains-powered peripheral.
                ReadProtectionLevel = GattProtectionLevel.EncryptionRequired
            }).AsTask(cancellation.Token);
            if (battery.Error != BluetoothError.Success) throw new InvalidOperationException("Niveau batterie : " + battery.Error);
            }
            await StaticAsync(0x2A4A, [0x11,0x01,0x00,0x02]); // HID 1.11, normally connectable
            await StaticAsync(0x2A4B, HidReports.Map);
            var control = await CharacteristicAsync(0x2A4C, GattCharacteristicProperties.WriteWithoutResponse);
            control.WriteRequested += ControlWrite;
            mouse = await ReportAsync(1, true);
            keyboard = await ReportAsync(2, false);
            var output = await CharacteristicAsync(0x2A4D, GattCharacteristicProperties.Read | GattCharacteristicProperties.Write | GattCharacteristicProperties.WriteWithoutResponse, [0]);
            await DescriptorAsync(output, 0x2908, [2,2]);
            output.WriteRequested += OutputWrite;
            provider.AdvertisementStatusChanged += AdvertisementChanged;
            // Publish input first. Don't compete with a second UUID in the short advertisement.
            provider.StartAdvertising(new GattServiceProviderAdvertisingParameters { IsConnectable = true, IsDiscoverable = true });
            advertising = true;
            if (batteryProvider != null) {
                batteryProvider.AdvertisementStatusChanged += AdvertisementChanged;
                batteryProvider.StartAdvertising(new GattServiceProviderAdvertisingParameters { IsConnectable = true, IsDiscoverable = true });
                batteryAdvertising = true;
            }
            Status?.Invoke($"Sur l’iPhone : AssistiveTouch → Appareils → Bluetooth → {Radio}. Compatibilité HID iOS à tester.");
        }
        catch { Dispose(); throw; }
    }

    private void AdvertisementChanged(GattServiceProvider sender, GattServiceProviderAdvertisementStatusChangedEventArgs e)
    {
        if (disposed) return;
        // Windows can report Aborted/Success transiently while merging services,
        // followed by Started. Read actual provider status rather than latching it.
        Status?.Invoke($"Annonce {sender.Service.Uuid.ToString()[4..8]} : {e.Status} ({e.Error}).");
    }

    private async Task<GattLocalCharacteristic> CharacteristicAsync(ushort uuid, GattCharacteristicProperties properties, byte[]? value = null)
    {
        var args = new GattLocalCharacteristicParameters
        {
            CharacteristicProperties = properties,
            ReadProtectionLevel = GattProtectionLevel.EncryptionRequired,
            WriteProtectionLevel = GattProtectionLevel.EncryptionRequired
        };
        if (value != null) args.StaticValue = value.AsBuffer();
        var result = await provider!.Service.CreateCharacteristicAsync(Uuid(uuid), args).AsTask(cancellation.Token);
        if (result.Error != BluetoothError.Success) throw new InvalidOperationException($"Caractéristique {uuid:X4} : {result.Error}");
        return result.Characteristic;
    }
    private Task<GattLocalCharacteristic> StaticAsync(ushort uuid, byte[] value) => CharacteristicAsync(uuid, GattCharacteristicProperties.Read, value);
    private async Task DescriptorAsync(GattLocalCharacteristic c, ushort uuid, byte[] value)
    {
        var result = await c.CreateDescriptorAsync(Uuid(uuid), new GattLocalDescriptorParameters { StaticValue = value.AsBuffer(), ReadProtectionLevel = GattProtectionLevel.EncryptionRequired }).AsTask(cancellation.Token);
        if (result.Error != BluetoothError.Success) throw new InvalidOperationException($"Descripteur {uuid:X4} : {result.Error}");
    }
    private async Task<GattLocalCharacteristic> ReportAsync(byte id, bool isMouse)
    {
        var c = await CharacteristicAsync(0x2A4D, GattCharacteristicProperties.Read | GattCharacteristicProperties.Notify);
        await DescriptorAsync(c, 0x2908, [id,1]);
        c.ReadRequested += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                var request = await args.GetRequestAsync();
                if (request == null) return;
                var value = isMouse ? mouseValue : keyboardValue;
                if (request.Offset > value.Length) request.RespondWithProtocolError(0x07);
                else request.RespondWithValue(value.Skip((int)request.Offset).ToArray().AsBuffer());
            }
            catch (Exception ex) { Status?.Invoke("Lecture HID : " + ex.Message); }
            finally { deferral.Complete(); }
        };
        c.SubscribedClientsChanged += SubscriptionsChanged;
        return c;
    }
    private void SubscriptionsChanged(GattLocalCharacteristic sender, object args)
    {
        if (disposed) return;
        Interlocked.Increment(ref generation);
        mouseValue = HidReports.Mouse(0,HidReports.AbsoluteMaximum/2,HidReports.AbsoluteMaximum/2,0); keyboardValue = new byte[8];
        Status?.Invoke(Ready ? "Souris et clavier : un appareil abonné. Activer la zone de test pour essayer." : "Bluetooth : en attente des abonnements souris et clavier d’un seul appareil.");
        _ = ReleaseAsync();
    }
    private async void ControlWrite(GattLocalCharacteristic sender, GattWriteRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var request = await args.GetRequestAsync();
            if (request == null) return;
            if (request.Value.Length == 1)
            {
                var reader = DataReader.FromBuffer(request.Value);
                suspended = reader.ReadByte() == 0;
            }
            if (request.Option == GattWriteOption.WriteWithResponse) request.Respond();
        }
        catch (Exception ex) { Status?.Invoke("État HID : " + ex.Message); }
        finally { deferral.Complete(); }
    }
    private async void OutputWrite(GattLocalCharacteristic sender, GattWriteRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var request = await args.GetRequestAsync();
            if (request?.Option == GattWriteOption.WriteWithResponse) request.Respond();
        }
        catch (Exception ex) { Status?.Invoke("Sortie HID : " + ex.Message); }
        finally { deferral.Complete(); }
    }
    public bool SendMouseState(byte buttons,int x,int y)
    {
        if (!Ready) return false;
        // A coalesced motion report may already be waiting in the channel.
        // Keep it in exactly the same button state as this edge report: without
        // this, an older "down" motion could arrive after a button-up and leave
        // iOS believing the pointer was still held.
        lock (motionGate)
        {
            motionX=Math.Clamp(x,0,HidReports.AbsoluteMaximum);
            motionY=Math.Clamp(y,0,HidReports.AbsoluteMaximum);
            motionWheel=0;
            motionButtons=(byte)(buttons&7);
            motionVersion++;
            motionQueued=false;
            return Enqueue(true,HidReports.Mouse(buttons,x,y,0));
        }
    }

    public async Task PrimeMouseAsync(int x,int y)
    {
        x=Math.Clamp(x,0,HidReports.AbsoluteMaximum);
        y=Math.Clamp(y,0,HidReports.AbsoluteMaximum);
        Interlocked.Increment(ref generation);
        lock (motionGate)
        {
            motionX=x;motionY=y;motionWheel=0;motionButtons=0;motionQueued=false;motionVersion++;
        }

        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await transmit.WaitAsync(timeout.Token);
        try
        {
            if (!Ready || mouse==null) throw new InvalidOperationException("La souris Bluetooth n’est plus connectée à l’iPhone.");
            var clients=mouse.SubscribedClients;
            if (clients.Count!=1) throw new InvalidOperationException("La souris Bluetooth n’est plus connectée à l’iPhone.");
            var neutral=HidReports.Mouse(0,x,y,0);
            // The two neutral reports establish a clean, released state before
            // the first user click. iOS can otherwise miss the initial up edge
            // while its AssistiveTouch connection is settling.
            var first=await mouse.NotifyValueAsync(neutral.AsBuffer(),clients[0]).AsTask(timeout.Token);
            if(first.Status!=GattCommunicationStatus.Success)throw new InvalidOperationException("Impossible d’initialiser la souris Bluetooth : "+first.Status);
            await Task.Delay(ReleaseConfirmationDelay,timeout.Token);
            var second=await mouse.NotifyValueAsync(neutral.AsBuffer(),clients[0]).AsTask(timeout.Token);
            if(second.Status!=GattCommunicationStatus.Success)throw new InvalidOperationException("Impossible d’initialiser la souris Bluetooth : "+second.Status);
            mouseValue=neutral;lastSentMouseButtons=0;lastMotionSentAt=0;Array.Clear(buttonDownAt);
            MouseTrace?.Invoke($"HID neutre initialisé · x={x} y={y} · deux rapports envoyés (sans accusé iOS)");
        }
        finally { transmit.Release(); }
    }

    public bool SendMousePosition(byte buttons, int x, int y, int wheel)
    {
        if (!Ready) return false;
        lock (motionGate)
        {
            motionX=Math.Clamp(x,0,HidReports.AbsoluteMaximum); motionY=Math.Clamp(y,0,HidReports.AbsoluteMaximum); motionWheel+=wheel; motionButtons=buttons;
            if (motionQueued) return true;
            motionQueued=true;
            if (queue.Writer.TryWrite(new Outgoing(true,null,Interlocked.Read(ref generation),true,motionVersion))) return true;
            motionQueued=false;
        }
        return FailQueue();
    }
    internal int PendingReports=>queue.Reader.Count;
    public bool SendKeyboard(IEnumerable<byte> keys) => Enqueue(false, HidReports.Keyboard(keys));
    private bool Enqueue(bool isMouse, byte[] value)
    {
        if (!Ready) return false;
        if (queue.Writer.TryWrite(new Outgoing(isMouse,value,Interlocked.Read(ref generation)))) return true;
        return FailQueue();
    }
    private bool FailQueue()
    {
        faulted = true;
        _ = ReleaseAsync();
        Status?.Invoke("Bluetooth trop lent : contrôle interrompu. Relancer la connexion.");
        return false;
    }
    public void Release() { _ = ReleaseAsync(); }
    public async Task ReleaseAsync()
    {
        // Invalidate queued presses, even when the transport is faulted or suspended.
        Interlocked.Increment(ref generation);
        lock(motionGate)
        {
            motionWheel=0;
            motionButtons=0;
            motionQueued=false;
            motionVersion++;
        }
        if (disposed) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        bool entered = false;
        try
        {
            await transmit.WaitAsync(timeout.Token); entered = true;
            if (disposed) return;
            foreach (var c in new[] {mouse,keyboard})
            {
                if (c == null) continue;
                var clients = c.SubscribedClients;
                if (clients.Count != 1) continue;
                var neutral = c==mouse ? HidReports.Mouse(0,motionX,motionY,0) : new byte[8];
                await c.NotifyValueAsync(neutral.AsBuffer(),clients[0]).AsTask(timeout.Token);
            }
            mouseValue = HidReports.Mouse(0,motionX,motionY,0); keyboardValue = new byte[8];
            lastSentMouseButtons=0;
            lastMotionSentAt=0;
            Array.Clear(buttonDownAt);
        }
        catch (Exception ex) { if (!disposed) Status?.Invoke("Relâchement non confirmé : " + ex.Message); }
        finally { if (entered) transmit.Release(); }
    }
    private async Task PumpAsync()
    {
        try
        {
            await foreach (var packet in queue.Reader.ReadAllAsync(cancellation.Token))
            {
                await transmit.WaitAsync(cancellation.Token);
                try
                {
                    if (!Ready || packet.Generation != Interlocked.Read(ref generation)) continue;
                    var c = packet.Mouse ? mouse! : keyboard!;
                    var clients = c.SubscribedClients;
                    if (clients.Count != 1) continue;
                    byte[] value;
                    byte releasedButtons=0;
                    if (packet.Motion)
                    {
                        if(lastMotionSentAt!=0)
                        {
                            var remaining=MinimumMotionInterval-Stopwatch.GetElapsedTime(lastMotionSentAt);
                            if(remaining>TimeSpan.Zero)await Task.Delay(remaining,cancellation.Token);
                        }
                        int x,y,w; byte buttons;
                        lock(motionGate)
                        {
                            if(packet.MotionVersion!=motionVersion)continue;
                            x=motionX;y=motionY;w=motionWheel;buttons=motionButtons;
                            motionWheel=0;motionQueued=false;
                        }
                        // A mouse can produce input much faster than BLE notifications.
                        // Sending every old delta creates seconds of trailing motion, so
                        // keep one current report and discard overflow that is already stale.
                        value=HidReports.Mouse(lastSentMouseButtons,x,y,w);
                    }
                    else value=packet.Data!;
                    if(packet.Mouse && !packet.Motion)
                    {
                        byte next=(byte)(value[0]&7); releasedButtons=(byte)(lastSentMouseButtons&~next);
                        TimeSpan wait=TimeSpan.Zero;
                        for(int i=0;i<3;i++)
                            if((releasedButtons&(1<<i))!=0 && buttonDownAt[i]!=0)
                            {
                                var remaining=MinimumClickHold-Stopwatch.GetElapsedTime(buttonDownAt[i]);
                                if(remaining>wait)wait=remaining;
                            }
                        if(wait>TimeSpan.Zero)await Task.Delay(wait,cancellation.Token);
                    }
                    if(packet.Generation!=Interlocked.Read(ref generation)||!Ready)continue;
                    if(packet.Motion)lastMotionSentAt=Stopwatch.GetTimestamp();
                    if (packet.Mouse) mouseValue = HidReports.Mouse(value[0],value[1]|(value[2]<<8),value[3]|(value[4]<<8),0); else keyboardValue = value;
                    var result = await c.NotifyValueAsync(value.AsBuffer(),clients[0]).AsTask(cancellation.Token);
                    if (result.Status != GattCommunicationStatus.Success)
                    {
                        faulted = true;
                        Status?.Invoke("Transmission Bluetooth interrompue : " + result.Status);
                        _ = ReleaseAsync();
                    }
                    else if(packet.Mouse)
                    {
                        byte next=(byte)(value[0]&7),pressedNow=(byte)(next&~lastSentMouseButtons);
                        if(packet.Motion&&(lastMotionTrace==0||Stopwatch.GetElapsedTime(lastMotionTrace)>TimeSpan.FromMilliseconds(100)))
                        {
                            lastMotionTrace=Stopwatch.GetTimestamp();
                            MouseTrace?.Invoke($"HID mouvement envoyé · boutons={next} · x={value[1]|(value[2]<<8)} y={value[3]|(value[4]<<8)} · {Convert.ToHexString(value)}");
                        }
                        if(!packet.Motion)MouseTrace?.Invoke($"HID bord transmis · boutons={next} · x={value[1]|(value[2]<<8)} y={value[3]|(value[4]<<8)} · OK");
                        for(int i=0;i<3;i++)
                        {
                            if((pressedNow&(1<<i))!=0)buttonDownAt[i]=Stopwatch.GetTimestamp();
                            if((next&(1<<i))==0)buttonDownAt[i]=0;
                        }
                        lastSentMouseButtons=next;

                        // Confirm a button-up once. Keep it inside the single
                        // transmitter so a following click can never overtake it.
                        if (!packet.Motion && next == 0 && packet.Generation == Interlocked.Read(ref generation))
                        {
                            for(int attempt=1;attempt<=1;attempt++)
                            {
                                await Task.Delay(ReleaseConfirmationDelay,cancellation.Token);
                                if (!Ready || packet.Generation != Interlocked.Read(ref generation) || lastSentMouseButtons != 0) break;
                                var current = c.SubscribedClients;
                                if (current.Count != 1) break;
                                var neutral = HidReports.Mouse(0,value[1]|(value[2]<<8),value[3]|(value[4]<<8),0);
                                var confirmation = await c.NotifyValueAsync(neutral.AsBuffer(),current[0]).AsTask(cancellation.Token);
                                if (confirmation.Status != GattCommunicationStatus.Success)
                                {
                                    faulted = true;
                                    Status?.Invoke("Confirmation du relâchement Bluetooth : " + confirmation.Status);
                                    _ = ReleaseAsync();
                                    break;
                                }
                                MouseTrace?.Invoke($"HID relâchement réémis · envoi Windows OK (sans accusé iOS)");
                            }
                        }
                    }
                }
                finally { transmit.Release(); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { faulted = true; Status?.Invoke("Transmission Bluetooth : " + ex.Message); _ = ReleaseAsync(); }
    }
    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        stopping = true;
        await ReleaseAsync();
        Dispose();
        try { await pump.WaitAsync(TimeSpan.FromSeconds(3)); } catch (TimeoutException) { }
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Interlocked.Increment(ref generation);
        if (mouse != null) mouse.SubscribedClientsChanged -= SubscriptionsChanged;
        if (keyboard != null) keyboard.SubscribedClientsChanged -= SubscriptionsChanged;
        if (provider != null) provider.AdvertisementStatusChanged -= AdvertisementChanged;
        if (batteryProvider != null) batteryProvider.AdvertisementStatusChanged -= AdvertisementChanged;
        try { if (advertising) provider?.StopAdvertising(); } catch (InvalidOperationException) { }
        try { if (batteryAdvertising) batteryProvider?.StopAdvertising(); } catch (InvalidOperationException) { }
        advertising = batteryAdvertising = false;
        provider = null;
        batteryProvider = null;
        queue.Writer.TryComplete();
        cancellation.Cancel();
    }
}
