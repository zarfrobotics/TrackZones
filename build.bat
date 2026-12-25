@echo off
cd /d "%~dp0"
taskkill /f /im TrackZones.exe >nul 2>&1
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /win32icon:icon.ico /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll TrackZones.cs
if errorlevel 1 (echo. & echo BUILD FAILED - send a screenshot of the lines above & pause & exit /b 1)
start "" TrackZones.exe
