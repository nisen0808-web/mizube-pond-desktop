@echo off
if not exist "%~dp0index.html" (
 echo Extract the full package before opening it.
 pause
 exit /b 1
)
start "" "%~dp0index.html"
