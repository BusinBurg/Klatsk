@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /main:T /win32icon:..\src\app.ico /win32manifest:..\src\app.manifest /out:tests.exe /r:System.Drawing.dll,System.Windows.Forms.dll ..\src\*.cs Tests.cs || exit /b 1
"%~dp0tests.exe" "%~dp0out"
if errorlevel 1 (echo FAILED: %errorlevel%) else (echo ALL PASSED)
