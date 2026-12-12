@echo off
setlocal
cd /d "%~dp0"
title Tidal Observatory - local AI controller
if /i "%~1"=="--no-browser" (
    "%~dp0runtime\python.exe" -I -B -X utf8 "%~dp0server.py"
) else (
    "%~dp0runtime\python.exe" -I -B -X utf8 "%~dp0server.py" --open
)
if errorlevel 1 pause
