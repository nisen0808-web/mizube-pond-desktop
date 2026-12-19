@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
python test_package33.py || exit /b 1
node verify33.cjs || exit /b 1
"%csc%" /nologo /platform:x64 /optimize+ /codepage:65001 /out:Replay33.exe Replay33.cs ..\rc25\DetachedSleep25.cs || exit /b 1
Replay33.exe || exit /b 1
"%csc%" /nologo /platform:x64 /optimize+ /codepage:65001 /out:Stability33.exe Stability33.cs OldGuard.cs NewGuard.cs || exit /b 1
Stability33.exe || exit /b 1
exit /b 0
