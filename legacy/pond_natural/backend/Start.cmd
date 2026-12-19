@echo off
setlocal
if not exist "%~dp0bridge\start.cmd" goto :extract
call "%~dp0bridge\start.cmd"
exit /b %errorlevel%
:extract
echo Extract the complete ZIP to a folder, then double-click Start.cmd.
pause
exit /b 1
