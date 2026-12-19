@echo off
setlocal
if not exist "%~dp0smooth-host-v1\MizubeDesktop.exe" goto :unpack
if not exist "%~dp0smooth-host-v1\WebView2Loader.dll" goto :unpack
if not exist "%~dp0index.html" goto :unpack
if not exist "%~dp0scene.mp4" goto :unpack
if "%~1"=="" (
  "%~dp0smooth-host-v1\MizubeDesktop.exe" apply
) else (
  "%~dp0smooth-host-v1\MizubeDesktop.exe" apply "%~1"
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
