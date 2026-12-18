@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" exit /b 2
node BuildChecks.cjs || exit /b 1
"%csc%" /nologo /optimize+ /unsafe /platform:x64 /codepage:65001 /r:System.Drawing.dll /out:Compare29.exe Before.cs After.cs Inputs.cs WindowChecks29.cs || exit /b 1
Compare29.exe || exit /b 1
"%csc%" /nologo /optimize+ /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:PowerChecks29.exe Power28.cs Power29.cs PowerChecks29.cs || exit /b 1
PowerChecks29.exe || exit /b 1
python test_package29.py || exit /b 1
exit /b 0
