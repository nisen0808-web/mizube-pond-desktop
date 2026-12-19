@echo off
setlocal
cd /d "%~dp0"
if exist "%~dp0Eco\PondEco.exe" (
    "%~dp0Eco\PondEco.exe" status >nul 2>nul
    if not errorlevel 1 "%~dp0Eco\PondEco.exe" stop >nul
)
if exist "%~dp0Pond.mp4" (
    "%~dp0PondLive.exe" stop
) else (
    "%~dp0PondDesktop.exe" restore
)
if errorlevel 1 (
    pause
    exit /b 1
)
