; Inno Setup script for the server panel installer (ServerPanelSetup-<version>.exe), built the same way as
; Calamity Launcher's. build.bat compiles it when Inno Setup 6 is installed. It needs obj\installer\ServerPanel.exe,
; the copy of the panel built with the panel's own drawn icon (never the game's), and the pictures in obj\
; that the panel draws during the build.

#define ExePath AddBackslash(SourcePath) + "..\obj\installer\ServerPanel.exe"
#if !FileExists(ExePath)
  #error obj\installer\ServerPanel.exe is missing: run build.bat first.
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr ParseVersion(ExePath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)

[Setup]
AppId={{4E8A1D37-9B2C-4F60-A7D5-31C6E0B98F42}
AppName=FFXIV 1.0 Server Panel
AppVersion={#AppVersion}
AppVerName=FFXIV 1.0 Server Panel {#AppVersion}
AppPublisher=FFXIV 1.0 Server Panel contributors
AppPublisherURL=https://github.com/forty4ngels/seventh-umbral-manager
AppSupportURL=https://github.com/forty4ngels/seventh-umbral-manager/issues
VersionInfoVersion={#AppVersion}
; Installs for the current user only, without an administrator prompt, into %LOCALAPPDATA%\Programs.
; The panel keeps its settings and marker notes next to its exe, so it needs a folder it can write to:
; a Program Files install for all users could not save them.
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
DefaultDirName={autopf}\FFXIV 1.0 Server Panel
DisableProgramGroupPage=yes
DisableWelcomePage=no
MinVersion=10.0
WizardStyle=modern
WizardImageFile=..\obj\wizard-100.bmp,..\obj\wizard-200.bmp
WizardSmallImageFile=..\obj\wizard-small-100.bmp,..\obj\wizard-small-200.bmp
SetupIconFile=..\obj\panel.ico
UninstallDisplayIcon={app}\ServerPanel.exe
UninstallDisplayName=FFXIV 1.0 Server Panel
CloseApplications=yes
OutputDir=..\dist
OutputBaseFilename=ServerPanelSetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\obj\installer\ServerPanel.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\banner.png"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

; Named "FFXIV 1.0 Server Panel" so they never replace the "FFXIV Server Panel" shortcuts that the panel's
; own More menu makes (which may point at a copy built from source).
[Icons]
Name: "{autoprograms}\FFXIV 1.0 Server Panel"; Filename: "{app}\ServerPanel.exe"; Comment: "Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers"
Name: "{autodesktop}\FFXIV 1.0 Server Panel"; Filename: "{app}\ServerPanel.exe"; Tasks: desktopicon; Comment: "Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers"

[Run]
Filename: "{app}\ServerPanel.exe"; Description: "{cm:LaunchProgram,FFXIV 1.0 Server Panel}"; Flags: nowait postinstall skipifsilent

; The panel's settings (ServerPanel.settings.xml) and marker notes (notes\) are written next to the exe by the
; panel itself, so uninstalling leaves them in place and a reinstall remembers them.
