@echo off
rem Builds bin\ZodiarkManager.exe with the C# compiler that ships with .NET Framework 4.x (no Visual Studio needed).
rem
rem   build.bat                          find the game client automatically for the icon
rem   build.bat "C:\...\ffxivgame.exe"   use this game client for the icon
rem
rem The icon is extracted from your own ffxivgame.exe into assets\icon.ico, which is never committed or shipped.
rem Without a game client the panel builds with the default icon.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The .NET Framework 4.x C# compiler was not found.
  exit /b 1
)
if not exist bin mkdir bin

call :compile || goto failed
if not exist assets\icon.ico (
  start "" /wait bin\ZodiarkManager.exe --extract-icon assets\icon.ico %1
  if exist assets\icon.ico (
    echo Extracted the game client's icon to assets\icon.ico
    call :compile || goto failed
  ) else (
    echo Game client not found, so the default icon is used. Run: build.bat "path\to\ffxivgame.exe"
  )
)
echo Built bin\ZodiarkManager.exe

rem The installer, if Inno Setup 6 is installed (for all users, or for this user only). It installs its own
rem copy of the panel, obj\installer\ZodiarkManager.exe, built with the panel's drawn icon and never the game's,
rem so no Square Enix file goes into it. The panel draws that icon and the wizard's pictures into obj\.
set ISCC=
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC goto noinstaller
if not exist obj\installer mkdir obj\installer
if exist obj\panel.ico del obj\panel.ico
start "" /wait bin\ZodiarkManager.exe --makeart obj
if not exist obj\panel.ico goto failed
"%CSC%" /nologo /target:winexe /optimize+ /out:obj\installer\ZodiarkManager.exe /win32icon:obj\panel.ico ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll ^
  src\*.cs || goto failed
"%ISCC%" /Q installer\ZodiarkManager.iss || goto failed
echo Built the installer in dist (ZodiarkManagerSetup-*.exe)
exit /b 0

:noinstaller
echo Inno Setup 6 was not found, so the installer was not built (the panel itself is fine).
exit /b 0

:compile
set ICON=
if exist assets\icon.ico set ICON=/win32icon:assets\icon.ico /resource:assets\icon.ico,ZodiarkManager.app.ico
"%CSC%" /nologo /target:winexe /optimize+ /out:bin\ZodiarkManager.exe %ICON% ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll ^
  src\*.cs
exit /b %errorlevel%

:failed
echo.
echo BUILD FAILED
exit /b 1
