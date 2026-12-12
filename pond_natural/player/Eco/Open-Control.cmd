@echo off
setlocal
cd /d "%~dp0bridge"
"runtime\python.exe" -I -B -X utf8 "server.py" --open
if errorlevel 1 pause
