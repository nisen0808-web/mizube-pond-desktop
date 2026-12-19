@echo off
setlocal
cd /d "%~dp0.."
if not exist Mizube.exe exit /b 1
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
for %%i in (ParkTest SaverHandoff24 SaverMemory57) do (
  "%csc%" /nologo /unsafe /optimize+ /platform:x64 /codepage:65001 /r:Mizube.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32manifest:app.manifest /out:%%i.exe qa\%%i.cs || exit /b 1
)
ParkTest.exe || exit /b 1
SaverHandoff24.exe Mizube.exe 10 || exit /b 1
for %%i in (native efficient both bc7) do (
  SaverMemory57.exe Mizube.exe %%i --attach || exit /b 1
)
for %%i in (small resize fallback) do (
  SaverMemory57.exe Mizube.exe %%i || exit /b 1
)
exit /b 0
