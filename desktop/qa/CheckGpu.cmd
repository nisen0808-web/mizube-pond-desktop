@echo off
setlocal
cd /d "%~dp0.."
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist Mizube.exe exit /b 1
if not exist Check.exe exit /b 1
for %%i in (Power31 ResumeTest Transitions Atlas31 Recovery31 ParkTest TileTest OutputTimingTest Graphics31 Bc7Test cadence24assert Continuous29 Pacing30 LateWait CompareGpu Soak) do (
    "%csc%" /nologo /unsafe /optimize+ /platform:x64 /codepage:65001 /r:Mizube.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:%%i.exe qa\%%i.cs || exit /b 1
)
cadence24assert.exe || exit /b 1
Power31.exe || exit /b 1
OutputTimingTest.exe || exit /b 1
Atlas31.exe || exit /b 1
Check.exe --host-test || exit /b 1
Check.exe test-window 1920 540 || exit /b 1
ParkTest.exe || exit /b 1
TileTest.exe || exit /b 1
if /i "%~1"=="--inactive" (
    for %%i in (Recovery31 ResumeTest) do (
        "%csc%" /nologo /optimize+ /platform:x64 /codepage:65001 /define:INACTIVE_DESKTOP /r:Check.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:%%iInactive.exe qa\%%i.cs qa\InactiveDesktop.cs || exit /b 1
        %%iInactive.exe || exit /b 1
    )
) else (
    Recovery31.exe || exit /b 1
    ResumeTest.exe || exit /b 1
)
Transitions.exe || exit /b 1
Graphics31.exe || exit /b 1
Bc7Test.exe || exit /b 1
Bc7Test.exe --efficient || exit /b 1
Bc7Test.exe --warp || exit /b 1
Check.exe test-speed 7680 2160 360 || exit /b 1
Continuous29.exe || exit /b 1
Pacing30.exe Mizube.exe 380 24 || exit /b 1
Pacing30.exe Mizube.exe 380 24 --efficient || exit /b 1
exit /b 0
