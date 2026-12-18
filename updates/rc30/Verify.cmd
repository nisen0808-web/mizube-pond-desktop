@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" exit /b 2
node BuildChecks.cjs || exit /b 1
"%csc%" /nologo /optimize+ /unsafe /platform:x64 /codepage:65001 /r:System.Drawing.dll /out:Compare30.exe Before.cs After.cs Inputs.cs Common.cs RegionChecks30.cs || exit /b 1
Compare30.exe || exit /b 1
python test_package30.py || exit /b 1
exit /b 0
