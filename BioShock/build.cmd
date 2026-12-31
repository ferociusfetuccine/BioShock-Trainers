@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
"%CSC%" /nologo /resource:Banner.png,Banner.png /target:winexe /platform:x64 /optimize+ /out:LegacyTrainer.exe /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll LegacyTrainer.cs Campaign.cs LogViewer.cs NoReload.cs PlayerTiming.cs SessionRecorder.cs WindowVideo.cs
exit /b %errorlevel%
