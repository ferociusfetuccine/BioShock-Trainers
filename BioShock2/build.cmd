@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "common=/nologo /platform:x64 /codepage:65001 /optimize+ /warnaserror+"
if not exist "Build\" mkdir "Build"
if errorlevel 1 exit /b 1
"%fx%\csc.exe" %common% /target:winexe /out:"Build\BioShock 2 Legacy Trainer.exe" /resource:UI.xaml /lib:"%fx%\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll Reader.cs Diagnostics.cs Compatibility.cs Campaign.cs NoReload.cs Research.cs GameplayLog.cs ResearchControl.cs ReloadControl.cs Session.cs Panel.cs Version.cs
exit /b %errorlevel%
