@echo off
setlocal
if not exist "%~dp0smooth-host-v1\MizubeDesktop.exe" goto :unpack
if "%~1"=="" (
  "%~dp0smooth-host-v1\MizubeDesktop.exe" restore
) else (
  "%~dp0smooth-host-v1\MizubeDesktop.exe" restore "%~1"
)
if errorlevel 1 (
  echo See the included Windows guide for the manual restore route.
  pause
  exit /b 1
)
exit /b 0
:unpack
echo Extract the entire ZIP before running this file.
pause
exit /b 1
