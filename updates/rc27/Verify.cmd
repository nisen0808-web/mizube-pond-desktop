@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" exit /b 2
node verify27.cjs || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Trace27.exe Trace27.cs ..\rc25\DetachedSleep25.cs || exit /b 1
Trace27.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Native26.exe ..\rc26\SaverRestTest26.cs SaverRest26.cs || exit /b 1
Native26.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Timer.exe ..\rc25\DetachedSleep25.cs ..\rc25\DetachedSleepTest25.cs || exit /b 1
Timer.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /out:Overlap.exe ..\reference\DesktopPower.cs ..\rc25\PowerOverlap25.cs ..\rc25\DetachedSleep25.cs || exit /b 1
Overlap.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /out:SessionProbe27.exe PowerFixture27.cs SessionProbe27.cs || exit /b 1
SessionProbe27.exe || exit /b 1
python test_package27.py || exit /b 1
exit /b 0
