@echo off
setlocal
if "%~1"=="smoke" goto build
if "%~1"=="8" goto build
if "%~1"=="24" goto build
echo Run in the built desktop source directory: Window49.cmd smoke ^| 8 ^| 24
exit /b 2
:build
if not exist obj\UniformTiles.cs exit /b 2
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @Build.rsp /define:PROBE37,PROBE41,PROBE49 /target:exe /main:Renderer /out:Window49.exe src\*.cs obj\UniformTiles.cs "%~dp0Window49.cs" "%~dp0Trend57.cs" "%~dp0Saver57.cs" "%~dp0Cycle57.cs" "%~dp0Stress57.cs" "%~dp0Idle65.cs" "%~dp0Resource65.cs" "%~dp0Layers65.cs" "%~dp0Soak66.cs" || exit /b 1
.\Window49.exe "%~1"
exit /b %errorlevel%
