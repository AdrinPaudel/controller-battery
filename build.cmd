@echo off
rem Builds ControllerBattery.exe with the C# compiler that ships with Windows.
setlocal
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set META=%WINDIR%\System32\WinMetadata
rem Optional argument: where to put the exe.
set OUT=%~1
if "%OUT%"=="" set OUT=%~dp0ControllerBattery.exe
"%NET%\csc.exe" /nologo /target:winexe /win32icon:"%~dp0src\icon.ico" /out:"%OUT%" ^
 /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
 /r:"%NET%\System.Runtime.dll" /r:"%NET%\System.Runtime.InteropServices.WindowsRuntime.dll" ^
 /r:"%META%\Windows.ApplicationModel.winmd" ^
 /r:"%META%\Windows.Foundation.winmd" /r:"%META%\Windows.Gaming.winmd" ^
 /r:"%META%\Windows.Devices.winmd" /r:"%META%\Windows.System.winmd" /r:"%META%\Windows.Services.winmd" "%~dp0src\*.cs"
