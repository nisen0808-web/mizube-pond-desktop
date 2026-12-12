@echo off
setlocal
if not exist "%~dp0index.html" goto :unpack
if not exist "%~dp0LivelyInfo.json" goto :unpack
start "" "%~dp0index.html"
exit /b %errorlevel%
:unpack
echo Extract the full ZIP to a folder, then run Preview.cmd.
pause
exit /b 1
