@echo off
rem Windows ile gelen derleyiciyi kullanir, ek kurulum gerekmez.
cd /d "%~dp0"
if not exist out mkdir out
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /win32res:res\kokten.res /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll /out:out\Kokten.exe src\*.cs
if errorlevel 1 (echo Derleme basarisiz.) else (echo Hazir: out\Kokten.exe)
pause
