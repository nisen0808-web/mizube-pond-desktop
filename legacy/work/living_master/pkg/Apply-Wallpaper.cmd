@echo off
setlocal
if not exist "%~dp0host\MizubeDesktop.exe" goto :unpack
if not exist "%~dp0host\WebView2Loader.dll" goto :unpack
if not exist "%~dp0index.html" goto :unpack
if "%~1"=="" (
  "%~dp0host\MizubeDesktop.exe" apply
) else (
  "%~dp0host\MizubeDesktop.exe" apply "%~1"
)
if errorlevel 1 (
  echo See the included Windows guide for Lively or Wallpaper Engine import.
  pause
  exit /b 1
)
exit /b 0
:unpack
echo Extract the entire ZIP before running this file.
pause
exit /b 1
