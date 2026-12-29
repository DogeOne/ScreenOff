@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Microsoft .NET Framework 4.8 or later is required.
  exit /b 1
)
if not exist build mkdir build
if not exist dist mkdir dist
set "FLAGS=/nologo /optimize+ /warn:4 /warnaserror+ /codepage:65001 /win32manifest:src\app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll"
"%CSC%" %FLAGS% /target:winexe /platform:anycpu /win32icon:assets\moon.ico /out:dist\ScreenOff.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built dist\ScreenOff.exe
if /i not "%~1"=="test" exit /b 0
for %%A in (anycpu x86) do (
  "%CSC%" %FLAGS% /target:exe /platform:%%A /main:Tests /out:build\Tests-%%A.exe src\*.cs tests\*.cs
  if errorlevel 1 exit /b 1
  "build\Tests-%%A.exe" %2
  if errorlevel 1 exit /b 1
)
exit /b 0
