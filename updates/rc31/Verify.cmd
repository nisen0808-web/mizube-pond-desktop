@echo off
setlocal
cd /d "%~dp0"
python test_package31.py || exit /b 1
exit /b 0
