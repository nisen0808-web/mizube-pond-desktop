@echo off
setlocal
if "%~1"=="" (
  powershell.exe -NoLogo -NoProfile -File "%~dp0Set-Desktop.ps1" -Action apply
) else (
  powershell.exe -NoLogo -NoProfile -File "%~dp0Set-Desktop.ps1" -Action apply -Monitor "%~1"
)
if errorlevel 1 (
  pause
  exit /b 1
)
