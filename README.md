![iLink — Mirror and control your iPhone on Windows](https://repository-images.githubusercontent.com/1514440319/d0c817e8-66ee-4444-bbd8-9831a05590ac)

https://github.com/user-attachments/assets/1a919849-c9ff-44f3-99e6-42408c8ee63e

# iLink

**Mirror your iPhone on Windows and use your PC mouse and keyboard to control it.**

[**Download iLink for Windows x64**](https://github.com/shambolistic/iLink/releases/latest/download/iLink-Setup-x64.exe) · [Releases and checksums](https://github.com/shambolistic/iLink/releases) · [Report an issue](https://github.com/shambolistic/iLink/issues)

iLink uses AirPlay on your local network for picture and sound. Bluetooth handles the mouse and keyboard separately. You can use screen sharing on its own without pairing anything. No iPhone app, USB cable or Mac is needed.

<p align="center">
  <img src="docs/pc.png" width="32%" alt="iLink checking network and Bluetooth support">
  <img src="docs/screen.png" width="32%" alt="iLink waiting for Screen Mirroring">
  <img src="docs/control.png" width="32%" alt="iLink showing the Bluetooth pairing steps">
</p>

## Get connected

1. **Install on the PC.** Run `iLink-Setup-x64.exe` and open iLink. The installer includes the desktop runtime and wireless receiver. You can use the Start menu or the optional desktop shortcut.
2. **Check your network.** Connect the iPhone to Wi-Fi on the same trusted network as the PC. The PC can use Ethernet. Choose **Start receiver**. If Windows asks about firewall access, allow the receiver on private networks only.
3. **Share the screen.** On the iPhone, open Control Centre → Screen Mirroring → **iLink**. When the picture connects, choose **View only** or **Set up control**.
4. **Pair for control.** Enable Settings → Accessibility → Touch → AssistiveTouch. In Settings → Bluetooth select the exact name shown in iLink. It may differ from the PC name. Confirm matching pairing prompts on both devices and select **Open viewer**.

Use **Setup** in the toolbar to repeat these steps. To hide the floating AssistiveTouch menu while a pointer is connected, turn off **Always Show Menu** in AssistiveTouch settings.

## Everyday use

| Action | What happens |
| --- | --- |
| Click the live picture | Take control and tap with the first click |
| Drag or scroll | Swipe or scroll on the phone |
| F8 | Take or release control without tapping |
| F11 / Esc | Enter or leave full screen |
| Close the live window | Keep sharing in the tray, mute PC playback and release control |
| Open iLink again | Return to the active session with your previous sound setting |
| Right-click the tray icon → Stop sharing and quit | Disconnect and exit |

Starting a fresh session after a restart, full quit or dropped connection requires selecting iLink on the iPhone again. The tray keeps an existing share alive. Sharing continues to use the network and the iPhone battery.

## Compatibility and troubleshooting

- **PC requirements** — x64 Windows 10 build 19041 or newer, or Windows 11. Windows N editions may need the Media Feature Pack. The installer is unsigned. You can compare its SHA-256 hash with the release checksum file.
- **No Bluetooth control** — check that the adapter supports Bluetooth LE peripheral mode. Use **View only** if it doesn't. If only the iPhone prompts you, click **Pair in Windows** and tap the PC again. Keep Bluetooth settings open. The Windows pairing helper looks for one connected device with “iPhone” in its name.
- **No receiver listed** — avoid guest Wi-Fi or client isolation. Check private network access for `iPhoneMirror.WirelessHost.exe`. The included DNS-SD library handles discovery.
- **Video and audio** — the receiver requests up to 1080p at 60 fps. Actual resolution, frame rate and audio depend on the iPhone, network and content. Some apps restrict screen sharing.
- **Updating or removing iLink** — quit any older copy, including the tray icon, then run the new installer or uninstall from Windows Settings → Apps. Your Windows Bluetooth pairings are left alone.

## Privacy

Use iLink on a trusted network only. The receiver advertises locally and has no AirPlay PIN or sender allowlist. Bluetooth and screen sharing are separate connections. Confirm that you are controlling the phone you see. iLink does not save the screen or keystrokes. It stores the setup choice and current diagnostic status in `%LOCALAPPDATA%\iLink`. The receiver may write its own diagnostic log to the Windows temporary folder.

## Build from source

On Windows x64 use PowerShell 7, the .NET 10 SDK, Python 3.12 and Inno Setup 6. The first build downloads the pinned native release and checks its SHA-256. Run these commands from the repository root.

```powershell
dotnet run --project tests -c Release
dotnet run --project installer/checks -c Release
./installer/build.ps1
```

The installer, source archive and checksums are written to `release`. For a development build that uses your installed .NET 10 Desktop Runtime, run `./build.ps1` and open `app/iLink.exe`.

## Credits and licence

iLink by [shambolistic](https://github.com/shambolistic). Released under [GNU GPL version 3 only](LICENSE), without warranty. See [component credits and corresponding source](NOTICES.md) for TouchMirror, iPhoneMirror and other dependencies. iLink is an independent project and is not affiliated with Apple or Microsoft.
