![iLink — Mirror and control your iPhone on Windows](https://repository-images.githubusercontent.com/1514440319/d0c817e8-66ee-4444-bbd8-9831a05590ac)

https://github.com/user-attachments/assets/2acd7b0b-bd40-4861-8af2-70dd6781b990

# iLink

**Mirror your iPhone on Windows with sound. Click, scroll and type using the mouse and keyboard already on your desk.**

[**Download iLink for Windows x64**](https://github.com/shambolistic/iLink/releases/latest/download/iLink-Setup-x64.exe) · [Release notes and checksums](https://github.com/shambolistic/iLink/releases) · [Report an issue](https://github.com/shambolistic/iLink/issues)

iLink is free and open source. AirPlay carries the picture and sound over your local network. Choose **View only** to start watching, or pair over Bluetooth to take control. No cable, Mac or extra iPhone app is needed.

## New in 0.3.0

**Drag a file onto iLink.** Scan the QR code with your iPhone camera, open the link in Safari and tap **Download**. Keep that tab open and drop more files without scanning again for the rest of the 20-minute session.

**Paste straight into an iPhone app.** Copy text on Windows, click a text field on the mirrored phone and press **Ctrl+V**. iLink types it over Bluetooth. You can skip the QR code and Safari for this.

## From pocket screen to full display

**Unfold your iPhone Duo and the iLink window grows with it.** The viewer follows the shape of the incoming picture when you unfold, fold or rotate your phone. The same AirPlay session stays connected.

![Simulated note in the Windows viewer and in Phone view on an unfolded iPhone Duo](docs/viewer-demo.png)

- **Phone view** hides the Windows title bar and toolbar. Press **F10** and drag the rounded bezel to park the phone beside your work. Use the pin button first to keep it on top.
- **Full screen** removes the bezel too. Press **F11** to see the entire picture, including the corners.
- **Mouse and keyboard control** starts with your first click. Click to tap, drag to swipe, scroll with the wheel and type with your PC keyboard. Mouse control requires AssistiveTouch.
- **Quick return** keeps an active share in the system tray when you close the window. Reopen iLink to pick up where you left off.

<details>
<summary>Watch the vertical demo</summary>

https://github.com/user-attachments/assets/e71358a3-d83c-43a0-a1e3-0ce73eca1875

</details>

*Both demos and the comparison above use simulated iPhone screens.*

## Get connected

<p align="center">
  <img src="docs/pc.png" width="32%" alt="iLink checking network and Bluetooth support">
  <img src="docs/screen.png" width="32%" alt="iLink waiting for Screen Mirroring">
  <img src="docs/control.png" width="32%" alt="iLink showing the Bluetooth pairing steps">
</p>

1. **Install on the PC.** Run `iLink-Setup-x64.exe` and open iLink. The installer includes the required .NET runtimes and wireless receiver. You can use the Start menu or the optional desktop shortcut.
2. **Check your network.** Connect the iPhone to Wi-Fi on the same trusted network as the PC. The PC can use Ethernet. Choose **Start receiver**. If Windows asks about firewall access, allow the receiver on private networks only.
3. **Share the screen.** On the iPhone, open Control Centre → Screen Mirroring → **iLink**. When the picture connects, choose **View only** or **Set up control**.
4. **Pair for control.** Enable Settings → Accessibility → Touch → AssistiveTouch. In Settings → Bluetooth select the exact name shown in iLink. It may differ from the PC name. Confirm matching pairing prompts on both devices and select **Open viewer**.

Use the **Setup** gear in the toolbar to repeat these steps. To hide the floating AssistiveTouch menu while a pointer is connected, turn off **Always Show Menu** in AssistiveTouch settings.

## Share files and text

Open **Share** beside **Control** in the viewer, or drop files onto iLink to start a session. Both devices need to be on the same trusted network. File transfers work without Bluetooth and use Safari on the iPhone.

- **Windows to iPhone** — Drop up to 20 local files at a time. Leave the originals in place until the downloads finish.
- **iPhone to Windows** — Tap **Choose a photo or file** in Safari, then **Save as** in iLink. Send one file at a time, up to 256 MB each.
- **Text in either direction** — Use Share for emoji, line breaks or longer messages up to 64 KB. Choose when to send and copy the text. Neither clipboard is monitored in the background.
- **Quick paste with Ctrl+V** — With Bluetooth control active, paste up to 512 printable ASCII characters on one line using a US English hardware keyboard layout. Press **Esc** to cancel. This leaves the iPhone clipboard unchanged.

> **Use a trusted private network only.** Share uses unencrypted local HTTP. Avoid sensitive files and text. Keep the QR code private. The first device to connect with the code gets access for the session. Closing Share revokes access and discards unsaved transfers. If Windows prompts for network access, allow private networks only.

## Everyday use

| Action | What happens |
| --- | --- |
| Click the live picture | Take control and tap with the first click |
| Drag or scroll | Swipe or scroll on the phone |
| Drop files onto iLink | Open Share for a local transfer |
| Ctrl+V with control active | Type copied Windows text into the selected iPhone field |
| F8 | Take or release control without tapping |
| F10 or the phone icon | Switch between the window and Phone view |
| F11 | Enter or leave full screen |
| Esc | Return to the window from Phone view or full screen |
| Pin | Keep the viewer above other windows |
| Speaker | Mute or restore iPhone sound on your PC |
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

The installer, source archive and checksums are written to `release`. For a development build that uses the installed .NET 10 Desktop and ASP.NET Core runtimes, run `./build.ps1` and open `app/iLink.exe`.

## Credits and licence

iLink by [shambolistic](https://github.com/shambolistic). Released under [GNU GPL version 3 only](LICENSE), without warranty. See [component credits and corresponding source](NOTICES.md) for TouchMirror, iPhoneMirror and other dependencies. iLink is an independent project and is not affiliated with Apple or Microsoft.
