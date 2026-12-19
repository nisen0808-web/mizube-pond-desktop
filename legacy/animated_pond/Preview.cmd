@echo off
setlocal
if not exist "%~dp0index.html" (
  echo Extract the entire package first.
  pause
  exit /b 1
)
start "" "%~dp0index.html"
