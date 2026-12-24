@echo off
rem Compiles the program's sources together with tests\*.cs and runs the tests. No server or database is needed.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist obj mkdir obj
"%CSC%" /nologo /target:exe /main:ZodiarkManager.Tests /out:obj\tests.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll ^
  src\*.cs tests\*.cs
if not "%errorlevel%"=="0" exit /b 1
obj\tests.exe
