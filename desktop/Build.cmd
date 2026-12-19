@echo off
setlocal
cd /d "%~dp0"
set "target=/target:winexe /out:Mizube.exe"
if /i "%~1"=="test" set "target=/target:exe /define:TEST /out:Check.exe Test.cs"
if not exist qa mkdir qa
rem Every texture in assets is embedded. A BC7 copy baked by compress.py
rem (assets\bc7\name.dds.gz) is used in place of its PNG when present.
set "textures=%TEMP%\Mizube-textures-%RANDOM%%RANDOM%.rsp"
(for %%f in (assets\*.png) do (
    if exist "assets\bc7\%%~nf.dds.gz" (echo /resource:assets\bc7\%%~nf.dds.gz,%%~nf.dds.gz) else (echo /resource:%%f,%%~nxf)
)) > "%textures%"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @Build.rsp @"%textures%" %target% src\*.cs
set "code=%errorlevel%"
del "%textures%" >nul 2>&1
exit /b %code%
