@echo off
rem Builds bin\ServerPanel.exe with the C# compiler that ships with .NET Framework 4.x (no Visual Studio needed).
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
  start "" /wait bin\ServerPanel.exe --extract-icon assets\icon.ico %1
  if exist assets\icon.ico (
    echo Extracted the game client's icon to assets\icon.ico
    call :compile || goto failed
  ) else (
    echo Game client not found, so the default icon is used. Run: build.bat "path\to\ffxivgame.exe"
  )
)
echo Built bin\ServerPanel.exe
exit /b 0

:compile
set ICON=
if exist assets\icon.ico set ICON=/win32icon:assets\icon.ico /resource:assets\icon.ico,ServerPanel.app.ico
"%CSC%" /nologo /target:winexe /optimize+ /out:bin\ServerPanel.exe %ICON% ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll ^
  src\*.cs
exit /b %errorlevel%

:failed
echo.
echo BUILD FAILED
exit /b 1
