@echo off
setlocal
if not exist "%~dp0host\MizubeDesktop.exe" goto :unpack
if "%~1"=="" (
  "%~dp0host\MizubeDesktop.exe" restore
) else (
  "%~dp0host\MizubeDesktop.exe" restore "%~1"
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
