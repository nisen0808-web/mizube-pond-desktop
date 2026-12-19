@echo off
setlocal
cd /d "%~dp0"
if exist "%~dp0Pond.mp4" (
    "%~dp0PondLive.exe" start "%~dp0Pond.mp4"
) else if exist "%~dp0project.json" (
    "%~dp0PondDesktop.exe" apply "%~dp0project.json"
) else (
    echo Keep this launcher beside Pond.mp4 or the wallpaper project.json.
    pause
    exit /b 1
)
if errorlevel 1 (
    pause
    exit /b 1
)
if exist "%~dp0Eco\PondEco.exe" (
    "%~dp0Eco\PondEco.exe" status >nul 2>nul
    if not errorlevel 1 "%~dp0Eco\PondEco.exe" stop >nul
)
exit /b 0
