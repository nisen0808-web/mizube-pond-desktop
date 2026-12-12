@echo off
setlocal
cd /d "%~dp0"
"%~dp0PondDesktop.exe" restore
if errorlevel 1 pause
