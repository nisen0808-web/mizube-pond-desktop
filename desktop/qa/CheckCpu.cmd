@echo off
setlocal
cd /d "%~dp0.."
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist Mizube.exe exit /b 1
if not exist Check.exe exit /b 1
Check.exe test-time || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:Prefs31.exe qa\Prefs31.cs src\DesktopPreferences.cs || exit /b 1
Prefs31.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:PerformanceTest.exe qa\PerformanceTest.cs src\PerformanceLog.cs src\Soak66.cs src\GpuMemorySample.cs src\LoadGuard.cs || exit /b 1
PerformanceTest.exe || exit /b 1
"%csc%" /nologo /platform:x64 /unsafe /optimize+ /codepage:65001 /r:Mizube.exe /r:System.Drawing.dll /out:Bc7Alpha.exe qa\Bc7Alpha.cs || exit /b 1
Bc7Alpha.exe || exit /b 1
for %%i in (cadence24assert DogCheck StartupCheck Quick27 CoverageTest PhaseTest SaverTest) do (
    "%csc%" /nologo /platform:x64 /codepage:65001 /r:Mizube.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:%%i.exe qa\%%i.cs || exit /b 1
    %%i.exe --headless || exit /b 1
)
"%csc%" /nologo /platform:x64 /codepage:65001 /out:HouseCheck.exe qa\HouseCheck.cs src\House.cs || exit /b 1
HouseCheck.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /out:SwimCheck.exe qa\t24verify.cs src\Aquatic.cs || exit /b 1
SwimCheck.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /optimize+ /target:exe /define:SETTINGS /main:SettingsCheck /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:SettingsCheck.exe src\Program.cs src\AutoLaunch.cs src\Restart67.cs tools\VersionSettings.cs qa\SettingsCheck.cs || exit /b 1
SettingsCheck.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /r:System.Drawing.dll /out:obj\PosterGuard67.exe qa\PosterGuard67.cs || exit /b 1
obj\PosterGuard67.exe || exit /b 1
"%csc%" /nologo /platform:x64 /codepage:65001 /define:PROBE41,PROBE67 /out:obj\Gpu67.exe qa\Gpu67.cs src\GpuMemorySample.cs || exit /b 1
obj\Gpu67.exe /budget .\Mizube.exe || exit /b 1
"%csc%" @Build.rsp /target:exe /main:Renderer /out:obj\Reload67.exe src\*.cs obj\UniformTiles.cs qa\Reload67.cs || exit /b 1
obj\Reload67.exe || exit /b 1
exit /b 0
