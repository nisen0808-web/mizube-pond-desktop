@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" exit /b 2
node verify.cjs || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Deadline.exe DetachedSleep25.cs DetachedSleepTest25.cs || exit /b 1
Deadline.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /define:BASELINE /out:Baseline.exe Baseline.cs || exit /b 1
Baseline.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Candidate.exe Candidate.cs DetachedSleep25.cs || exit /b 1
Candidate.exe || exit /b 1
set "power=..\..\desktop\src\DesktopPower.cs"
if not exist "%power%" set "power=DesktopPower.cs"
"%csc%" /nologo /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /out:PowerOverlap25.exe "%power%" PowerOverlap25.cs DetachedSleep25.cs || exit /b 1
PowerOverlap25.exe || exit /b 1
python test_package25.py || exit /b 1
exit /b 0
