[Setup]
AppId=shambolistic.iLink
AppName=iLink
AppVersion={#AppRelease}
AppVerName=iLink {#AppRelease}
AppPublisher=shambolistic
AppPublisherURL=https://github.com/shambolistic/iLink
AppSupportURL=https://github.com/shambolistic/iLink/issues
AppUpdatesURL=https://github.com/shambolistic/iLink/releases
VersionInfoCompany=shambolistic
VersionInfoVersion={#AppRelease}.0
VersionInfoDescription=iLink for Windows
DefaultDirName={localappdata}\Programs\iLink
DefaultGroupName=iLink
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
SetupIconFile=..\src\iLink.ico
WizardStyle=modern
UninstallDisplayIcon={app}\iLink.exe
SetupMutex=Local\shambolistic.iLink.Setup
AppMutex=Local\shambolistic.iLink.Installed
CloseApplications=no
RestartApplications=no
OutputDir=..\release
OutputBaseFilename=iLink-Setup-x64
Compression=lzma2/normal
SolidCompression=yes
UsePreviousTasks=yes

[Messages]
ReadyLabel1=Install iLink for your Windows account
ReadyLabel2a=Setup includes the desktop runtime and wireless receiver. After installation, iLink will help you connect your iPhone on a trusted network and set up optional Bluetooth control.
FinishedLabel=Open iLink to check this PC and connect your iPhone. Keep the phone unlocked and nearby. If Windows asks about the receiver, allow it on private networks only.
SetupAppRunningError=Please quit iLink before continuing. If it is in the system tray, right-click the icon and choose Stop sharing and quit.
UninstallAppRunningError=Please quit iLink before uninstalling. If it is in the system tray, right-click the icon and choose Stop sharing and quit.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts"

[Files]
Source: "{#Stage}\runtime\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "{#Stage}\vendor\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\release\iLink-source.zip"; DestDir: "{app}\Source"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\iLink"; Filename: "{app}\iLink.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\iLink"; Filename: "{app}\iLink.exe"; Tasks: desktopicon; WorkingDir: "{app}"

[Run]
Filename: "{app}\iLink.exe"; WorkingDir: "{app}"; Description: "Open iLink"; Flags: nowait postinstall skipifsilent
