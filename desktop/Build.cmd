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
"%csc%" /nologo /unsafe /optimize+ /platform:x64 /r:System.Drawing.dll /out:obj\TileIndex.exe tools\TileIndex.cs src\AtlasPacking.cs
if errorlevel 1 exit /b 1
obj\TileIndex.exe
if errorlevel 1 exit /b 1
if /i "%~1"=="test" if exist obj\Poster67.bgr goto havePoster
"%csc%" @Build.rsp /target:exe /main:BuildPoster67 /out:obj\BuildPoster67.exe src\*.cs obj\UniformTiles.cs tools\BuildPoster67.cs
if errorlevel 1 exit /b 1
obj\BuildPoster67.exe
if errorlevel 1 exit /b 1
:havePoster
"%csc%" @Build.rsp /target:exe /main:BuildBc68 /out:obj\BuildBc68.exe src\*.cs obj\UniformTiles.cs tools\BuildBc68.cs
if errorlevel 1 exit /b 1
obj\BuildBc68.exe
if errorlevel 1 exit /b 1
"%csc%" @Build.rsp /resource:obj\Bc70.idx,Mizube.bc7.index %target% /resource:obj\Poster67.bgr,Poster67.bgr src\*.cs obj\UniformTiles.cs
if errorlevel 1 exit /b 1
copy /y /b obj\Mizube.bc7 Mizube.bc7 >nul || exit /b 1
if /i "%~1"=="test" exit /b 0
copy /y /b Mizube.exe Mizube.scr >nul || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /optimize+ /target:winexe /define:SETTINGS /r:System.Security.dll /win32manifest:app.manifest /win32icon:mizube.ico /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:MizubeSettings.exe src\Program.cs src\AutoLaunch.cs src\Restart67.cs tools\VersionSettings.cs
exit /b %errorlevel%
