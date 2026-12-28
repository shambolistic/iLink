# iLink 0.2.2 • component credits and source

Copyright © 2026 shambolistic for original iLink contributions. iLink is distributed under [GPL-3.0-only](LICENSE). The Windows viewer, setup guide, installer and integration code are part of iLink. Upstream components retain their own licences and credits.

The [v0.2.2 release](https://github.com/shambolistic/iLink/releases/tag/v0.2.2) includes the matching iLink source archive. A copy is installed under `Source`. The build scripts fetch the pinned native runtime and copy the selected binaries unchanged. The following source locations and build files accompany the release.

## Input and viewer

- [TouchMirror by thexch](https://github.com/thexch/TouchMirror/tree/43480bfff8145f4f7d94e79d1bcf62befd34d1f2) — GPLv3. BluetoothHid.cs, HidReports.cs, input tests and portions of the native bindings, project and manifest were adapted for iLink. Changes in December 2026 include the Windows Bluetooth name lookup, selectable advertising profile, pairing and startup behaviour, English diagnostics and .NET 10 integration.
- [iPhoneMirror v1.8.3 by RayrenSX](https://github.com/RayrenSX/iPhoneMirror/tree/v1.8.3) — GPL-3.0-only. [Source archive including native core, wireless host, DNS-SD, scripts and patches](https://github.com/RayrenSX/iPhoneMirror/archive/refs/tags/v1.8.3.zip) · [binary release](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.3). See the installed THIRD_PARTY_NOTICES.md for the upstream release inventory. iLink uses a subset and omits the upstream desktop UI, alternate UxPlay receiver, virtual camera and driver installer.

## Native libraries

- [AirPlayServer v1.1.2 by xenos1337](https://github.com/xenos1337/AirPlayServer/tree/v1.1.2) includes the MIT wrapper, GPLv3 PlayFair component and [Fraunhofer FDK AAC source](https://github.com/xenos1337/AirPlayServer/tree/v1.1.2/AirPlayServerLib/lib/fdk-aac). The receiver patches and build recipe are in the iPhoneMirror source above. See Wireless/licenses for source notes and the full MIT, GPL, LGPL and FDK AAC terms.
- [FFmpeg 4.4.2 source](https://ffmpeg.org/releases/ffmpeg-4.4.2.tar.xz) — LGPL 2.1 or later, shipped as separate DLLs.
- [libusb 1.0.29](https://github.com/libusb/libusb/tree/v1.0.29) and [libusb-win32 1.2.6.0](https://sourceforge.net/projects/libusb-win32/files/libusb-win32-releases/1.2.6.0/) — see the installed licenses directory for LGPL terms. No USB filter driver is installed.

## Windows components

- [.NET runtime](https://github.com/dotnet/runtime/tree/v10.0.16) and [Windows Forms](https://github.com/dotnet/winforms/tree/v10.0.16) are bundled with their licence files and notices. Windows SDK projections, [C#/WinRT](https://github.com/microsoft/CsWinRT) and Microsoft runtime libraries remain under their respective terms.
- [Inno Setup](https://jrsoftware.org/isinfo.php) by Jordan Russell and Martijn Laan. The setup engine licence is copied into the installed licenses directory.

Apple, AirPlay and iPhone are trademarks of Apple Inc. Windows is a trademark of Microsoft.
