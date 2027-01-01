@echo off
setlocal
cd /d "%~dp0"
if not exist "Build\" mkdir "Build"
if errorlevel 1 exit /b 1
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /optimize+ /warnaserror+ /out:Build\ModChecks.exe /main:ModChecks Reader.cs Diagnostics.cs Compatibility.cs Campaign.cs NoReload.cs Research.cs GameplayLog.cs ResearchControl.cs ReloadControl.cs Session.cs Version.cs ModChecks.cs
if errorlevel 1 exit /b 1
Build\ModChecks.exe
exit /b %errorlevel%
