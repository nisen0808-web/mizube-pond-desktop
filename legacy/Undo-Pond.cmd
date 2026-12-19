@echo off
setlocal
cd /d "%~dp0"
"%~dp0pond_natural\player\Eco\bridge\runtime\python.exe" -I -B -X utf8 "%~dp0work\undo_pond.py"
if errorlevel 1 pause
