@echo off
setlocal
cd /d "%~dp0"
if exist "%~dp0Pond.mp4" (
    "%~dp0PondDesktop.exe" apply "%~dp0Pond.mp4"
) else (
    "%~dp0PondDesktop.exe" apply "%~dp0project.json"
)
if errorlevel 1 pause
