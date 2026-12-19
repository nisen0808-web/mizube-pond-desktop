@echo off
setlocal
"%~dp0PondEco.exe" stop
exit /b %errorlevel%
