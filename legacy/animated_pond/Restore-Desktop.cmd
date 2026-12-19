@echo off
setlocal
"%~dp0PondWallpaper.exe" restore %1
if errorlevel 1 (
  pause
  exit /b 1
)
