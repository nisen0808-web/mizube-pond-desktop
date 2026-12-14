@echo off
setlocal
if "%~1"=="" (
    echo Usage: qa\DeltaGpu.cmd ^<path to previous Mizube.exe^> [seconds per case]
    exit /b 2
)
set "old=%~f1"
set "duration=%~2"
if not defined duration set "duration=6"
cd /d "%~dp0.."
if not exist "%old%" exit /b 2
if not exist Mizube.exe exit /b 2
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize+ /platform:x64 /out:DeltaGpu.exe qa\Pacing30.cs || exit /b 1
for %%i in ("1920 1080 60" "2560 1440 60" "3840 2160 30" "3840 2160 60" "5120 1440 120" "7680 2160 120") do (
    echo previous cached
    DeltaGpu.exe "%old%" 380 %duration% --efficient --screen %%~i || exit /b 1
    echo current direct
    DeltaGpu.exe Mizube.exe 380 %duration% --screen %%~i || exit /b 1
    echo current cached
    DeltaGpu.exe Mizube.exe 380 %duration% --efficient --screen %%~i || exit /b 1
)
exit /b 0
