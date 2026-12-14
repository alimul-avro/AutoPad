@echo off
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"%~dp0autopad.ico" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /out:"%~dp0AutoPad.exe" "%~dp0src\*.cs"
if errorlevel 1 (
  echo Build failed!
  pause
  exit /b 1
)
echo Built %~dp0AutoPad.exe successfully.
