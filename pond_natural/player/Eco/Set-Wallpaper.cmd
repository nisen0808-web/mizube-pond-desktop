@echo off
setlocal
cd /d "%~dp0"
"%~dp0PondEco.exe" start
if errorlevel 1 (
  echo The ecology desktop did not start. The previous desktop stays available.
  pause
  exit /b 1
)
if exist "%~dp0..\PondLive.exe" "%~dp0..\PondLive.exe" stop
if errorlevel 1 (
  echo The ecology host is running but the film host could not confirm that it stopped.
  pause
  exit /b 1
)
echo Ecology desktop attached. Open Open-Control.cmd for detailed controls.
exit /b 0
