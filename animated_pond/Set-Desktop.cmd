@echo off
setlocal
"%~dp0PondWallpaper.exe" apply %1
if errorlevel 1 (
  pause
  exit /b 1
)
