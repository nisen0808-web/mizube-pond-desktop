@echo off
setlocal
if not exist "%~dp0bridge\runtime\python.exe" goto :extract
"%~dp0bridge\runtime\python.exe" -I -B -X utf8 "%~dp0desktop_setup.py" wallpaper
set "result=%errorlevel%"
if not "%result%"=="0" pause
exit /b %result%
:extract
echo Extract the complete ZIP to a folder, then double-click Set-Wallpaper.cmd.
pause
exit /b 1
