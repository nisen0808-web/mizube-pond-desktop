@echo off
setlocal
cd /d "%~dp0.."
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist obj\Scene.shaders exit /b 1
"%csc%" @Build.rsp /target:exe /main:Renderer /out:FirstLoad11.exe src\*.cs obj\UniformTiles.cs qa\FirstLoad11.cs || exit /b 1
FirstLoad11.exe || exit /b 1
exit /b 0
