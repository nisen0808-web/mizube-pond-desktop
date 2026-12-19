@echo off
setlocal
rem Run from the built desktop directory. A hardware run requires explicit duration.
if not exist obj\UniformTiles.cs exit /b 1
if not exist obj\Scene.shaders exit /b 1
if "%~1"=="smoke" goto compile
if "%~1"=="8" goto compile
if "%~1"=="24" goto compile
exit /b 2
:compile
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @Build.rsp /target:exe /main:Soak33 /out:Soak33.exe src\*.cs obj\UniformTiles.cs "%~dp0Soak33.cs" || exit /b 1
Soak33.exe "%~1"
exit /b %errorlevel%
