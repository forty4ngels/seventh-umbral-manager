; Inno Setup script for the Zodiark Manager installer (ZodiarkManagerSetup-<version>.exe), built the same way as
; Zodiark Launcher's. build.bat compiles it when Inno Setup 6 is installed. It needs obj\installer\ZodiarkManager.exe,
; the copy of the panel built with the panel's own drawn icon (never the game's), and the pictures in obj\
; that the panel draws during the build.

#define ExePath AddBackslash(SourcePath) + "..\obj\installer\ZodiarkManager.exe"
#if !FileExists(ExePath)
  #error obj\installer\ZodiarkManager.exe is missing: run build.bat first.
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr ParseVersion(ExePath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)

[Setup]
; Never change the AppId: it makes a new version replace the old one, also the versions called FFXIV 1.0 Server Panel.
AppId={{4E8A1D37-9B2C-4F60-A7D5-31C6E0B98F42}
AppName=Zodiark Manager
AppVersion={#AppVersion}
AppVerName=Zodiark Manager {#AppVersion}
AppPublisher=Zodiark Manager contributors
AppPublisherURL=https://github.com/forty4ngels/zodiark-manager
AppSupportURL=https://github.com/forty4ngels/zodiark-manager/issues
VersionInfoVersion={#AppVersion}
; Installs for the current user only, without an administrator prompt, into %LOCALAPPDATA%\Programs.
; The panel keeps its settings and marker notes next to its exe, so it needs a folder it can write to:
; a Program Files install for all users could not save them.
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
DefaultDirName={autopf}\Zodiark Manager
DisableProgramGroupPage=yes
DisableWelcomePage=no
MinVersion=10.0
WizardStyle=modern
WizardImageFile=..\obj\wizard-100.bmp,..\obj\wizard-200.bmp
WizardSmallImageFile=..\obj\wizard-small-100.bmp,..\obj\wizard-small-200.bmp
SetupIconFile=..\obj\panel.ico
UninstallDisplayIcon={app}\ZodiarkManager.exe
UninstallDisplayName=Zodiark Manager
CloseApplications=yes
OutputDir=..\dist
OutputBaseFilename=ZodiarkManagerSetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\obj\installer\ZodiarkManager.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\banner.png"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

; Until 1.1.1 the program was called FFXIV 1.0 Server Panel. An update over it stays in the same folder and removes
; the old program file and the old installer's shortcuts. The old settings file stays: the first start copies it.
[InstallDelete]
Type: files; Name: "{app}\ServerPanel.exe"
Type: files; Name: "{autoprograms}\FFXIV 1.0 Server Panel.lnk"
Type: files; Name: "{autodesktop}\FFXIV 1.0 Server Panel.lnk"

; The shortcuts from the program's own More menu are called "Zodiark Manager (own copy)", so these never replace
; them (they may point at a copy built from source).
[Icons]
Name: "{autoprograms}\Zodiark Manager"; Filename: "{app}\ZodiarkManager.exe"; Comment: "Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers"
Name: "{autodesktop}\Zodiark Manager"; Filename: "{app}\ZodiarkManager.exe"; Tasks: desktopicon; Comment: "Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers"

[Run]
Filename: "{app}\ZodiarkManager.exe"; Description: "{cm:LaunchProgram,Zodiark Manager}"; Flags: nowait postinstall skipifsilent

; The panel's settings (ZodiarkManager.settings.xml) and marker notes (notes\) are written next to the exe by the
; panel itself, so uninstalling leaves them in place and a reinstall remembers them.
