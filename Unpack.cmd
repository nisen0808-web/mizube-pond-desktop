@echo off
setlocal
cd /d "%~dp0"
where python >nul 2>nul
if errorlevel 1 (
    py -3 unpack.py
) else (
    python unpack.py
)
if errorlevel 1 echo Extraction failed. Check Python 3.10 or later, free space, and the ZIP contents.
pause
