@echo off
setlocal
cd /d "%~dp0"
set "target=/target:winexe /out:Mizube.exe"
if /i "%~1"=="test" set "target=/target:exe /define:TEST /out:Check.exe Test.cs"
if not exist qa mkdir qa
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @Build.rsp %target% src\*.cs
exit /b %errorlevel%
