; Inno Setup script for the Zodiark Manager installer (ZodiarkManagerSetup-<version>.exe), built the same way as
; Zodiark Launcher's. build.bat compiles it when Inno Setup 6 is installed. It needs bin\ZodiarkManager.exe
; and the icon and pictures in obj\ that the program draws during the build.

#define ExePath AddBackslash(SourcePath) + "..\bin\ZodiarkManager.exe"
#if !FileExists(ExePath)
  #error bin\ZodiarkManager.exe is missing: run build.bat first.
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
Source: "..\bin\ZodiarkManager.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\banner-*.png"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

; Until 1.1.1 the program was called FFXIV 1.0 Server Panel. An update over it stays in the same folder and removes
; the old program file and the old installer's shortcuts. The old settings file stays: the first start copies it.
[InstallDelete]
Type: files; Name: "{app}\ServerPanel.exe"
Type: files; Name: "{app}\docs\banner.png"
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

[Code]
// The manager's own mutex (see Program.cs). Uninstalling does not close the program, unlike setup.
const
  ManagerMutex = 'FFXIV_Meteor_ServerPanel';

// True if the copy in the install folder is running. A copy from another folder holds the same mutex, but
// doesn't lock this file.
function InstalledCopyIsOpen: Boolean;
var
  Exe: String;
  F: TFileStream;
begin
  Result := False;
  Exe := ExpandConstant('{app}\ZodiarkManager.exe');
  if not CheckForMutexes(ManagerMutex) or not FileExists(Exe) then
    Exit;
  try
    F := TFileStream.Create(Exe, fmOpenReadWrite or fmShareDenyNone);
    F.Free;
  except
    Result := True;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and InstalledCopyIsOpen do
    if UninstallSilent then
    begin
      Log('Zodiark Manager is open, so nothing was uninstalled.');
      Result := False;
    end
    else
      Result := SuppressibleMsgBox('Zodiark Manager is open. Close it (also from the icon beside the clock), then choose OK to uninstall it.' + #13#10#13#10 +
        'The servers keep running.', mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
end;

// Setup writes README.md and a few other files that uninstalling deletes again. In a folder with somebody else's
// files of the same names that would destroy them. The manager's own folder, old or new, is fine.
function FolderHasOtherFiles(const Dir: String): Boolean;
var
  D: String;
begin
  D := AddBackslash(Dir);
  Result := False;
  if CompareText(RemoveBackslashUnlessRoot(Dir), RemoveBackslashUnlessRoot(WizardForm.PrevAppDir)) = 0 then
    Exit;
  if FileExists(D + 'ZodiarkManager.exe') or FileExists(D + 'ZodiarkManager.settings.xml') or
     FileExists(D + 'ServerPanel.exe') or FileExists(D + 'ServerPanel.settings.xml') then
    Exit;
  Result := FileExists(D + 'README.md') or FileExists(D + 'CHANGELOG.md') or FileExists(D + 'LICENSE.txt') or
    FileExists(D + 'docs\banner.png') or FileExists(D + 'docs\banner-light.png') or FileExists(D + 'docs\banner-dark.png');
end;

// Also called in a silent install; there False ends setup before anything is written.
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectDir) and FolderHasOtherFiles(WizardDirValue) then
  begin
    Result := False;
    if WizardSilent then
      Log('The folder has other files that setup would overwrite (README.md, CHANGELOG.md, LICENSE.txt or docs\banner*.png): ' + WizardDirValue)
    else
      MsgBox('This folder has files of another program that setup would overwrite (README.md, CHANGELOG.md, LICENSE.txt or a banner in docs).' + #13#10#13#10 +
        'Choose another folder, for example a new one inside it.', mbError, MB_OK);
  end;
end;
