@echo off
setlocal
cd /d "%~dp0ai"
"runtime\python.exe" -I -B -X utf8 station.py
if errorlevel 1 pause
