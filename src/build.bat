@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize /win32icon:app.ico /win32manifest:app.manifest /out:..\Screenshoter.exe /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll *.cs
