@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0Mizube.exe" exit /b 2
start "" "%~dp0Mizube.exe" --preview --efficient
exit /b %errorlevel%
