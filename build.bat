@echo off
rem Builds bin\ZodiarkManager.exe with the C# compiler that ships with .NET Framework 4.x (no Visual Studio needed).
rem The program draws its own icon: a first build without an icon writes it to obj\, the second one has it built in.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The .NET Framework 4.x C# compiler was not found.
  exit /b 1
)
if not exist bin mkdir bin
if not exist obj mkdir obj
if exist obj\panel.ico del obj\panel.ico

call :compile obj\draw.exe || goto failed
start "" /wait obj\draw.exe --makeart obj
if not "%errorlevel%"=="0" goto failed
if not exist obj\panel.ico goto failed
call :compile bin\ZodiarkManager.exe /win32icon:obj\panel.ico || goto failed
echo Built bin\ZodiarkManager.exe

rem The installer, if Inno Setup 6 is installed (for all users, or for this user only).
set ISCC=
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC goto noinstaller
"%ISCC%" /Q installer\ZodiarkManager.iss || goto failed
echo Built the installer in dist (ZodiarkManagerSetup-*.exe)
exit /b 0

:noinstaller
echo Inno Setup 6 was not found, so the installer was not built (the program itself is fine).
exit /b 0

:compile
"%CSC%" /nologo /target:winexe /optimize+ /out:%1 %2 ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll ^
  src\*.cs
exit /b %errorlevel%

:failed
echo.
echo BUILD FAILED
exit /b 1
