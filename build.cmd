@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [x] csc.exe not found. Please install .NET Framework 4.x.
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 ^
  /win32icon:assets\kacha.ico ^
  /win32manifest:src\KachaPolaroid.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:KachaPolaroid.exe src\*.cs
if errorlevel 1 (
  echo [x] Build failed.
  exit /b 1
)
echo [ok] KachaPolaroid.exe is ready.
