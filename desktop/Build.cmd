@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "target=/target:winexe /out:Mizube.exe"
if /i "%~1"=="test" set "target=/target:exe /define:TEST /out:Check.exe Test.cs"
if not exist qa mkdir qa
if not exist obj mkdir obj
"%csc%" /nologo /codepage:65001 /optimize+ /platform:x64 /out:obj\ShaderBuild.exe tools\ShaderBuild.cs
if errorlevel 1 exit /b 1
obj\ShaderBuild.exe
if errorlevel 1 exit /b 1
"%csc%" /nologo /unsafe /optimize+ /platform:x64 /r:System.Drawing.dll /out:obj\TileIndex.exe tools\TileIndex.cs
if errorlevel 1 exit /b 1
obj\TileIndex.exe
if errorlevel 1 exit /b 1
"%csc%" @Build.rsp %target% src\*.cs obj\UniformTiles.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" copy /y /b Mizube.exe Mizube.scr >nul
exit /b %errorlevel%
