"""Stop only this project's desktop components and restore the recorded wallpaper."""
import json
import os
from pathlib import Path
import subprocess
import sys
import time

root = Path(__file__).resolve().parents[1]
player = root / "pond_natural" / "player"
host = Path(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)")) / "Steam/steamapps/common/wallpaper_engine"
quiet = subprocess.CREATE_NO_WINDOW

def run(args, timeout):
    try:
        return subprocess.run(list(map(str, args)), capture_output=True, timeout=timeout, creationflags=quiet)
    except (OSError, subprocess.TimeoutExpired):
        return None

def current_saved():
    try:
        config = json.loads((host / "config.json").read_text("utf-8-sig"))
        for entry in config.values():
            if isinstance(entry,dict):
                current = entry.get("general",{}).get("wallpaperconfig",{}).get("selectedwallpapers",{}).get("Monitor0",{}).get("file")
                if current:
                    return Path(current)
    except (OSError,ValueError,AttributeError):
        pass
    return None

def reported(previous):
    result = run([player/"PondDesktop.exe","current"],3)
    if result and result.returncode == 0:
        return previous.name.lower() in result.stdout.decode("utf-8","replace").lower() and previous.parent.name.lower() in result.stdout.decode("utf-8","replace").lower()
    return False

run([player/"PondLive.exe","stop"],6)
run([player/"Eco/PondEco.exe","stop"],7)
env = dict(os.environ, POND_UNDO_ROOT=str(root))
# Windows can enumerate user-session processes when the owner opens this launcher.
# Each fallback termination is matched to this workspace and a known program.
cleanup = r"""
$base=$env:POND_UNDO_ROOT
$programs=@('pond_natural\player\PondLive.exe','pond_natural\player\Eco\PondEco.exe','pond_natural\player\controls\PondControls.exe') | ForEach-Object { Join-Path $base $_ }
$py=@('pond_natural\player\Eco\bridge\runtime\python.exe','pond\package\bridge\runtime\python.exe') | ForEach-Object {Join-Path $base $_}
$delivery=Join-Path $base 'work\pond_delivery.py'
try { $all=Get-CimInstance Win32_Process -ErrorAction Stop } catch { $all=@() }
foreach($p in $all) {
    if (-not $p.ExecutablePath) {continue}
    $helper=($programs -contains $p.ExecutablePath)
    $server=($py -contains $p.ExecutablePath) -and ($p.CommandLine -match 'server\.py')
    $preview=($p.Name -eq 'python.exe') -and ($p.CommandLine -like ('*'+$delivery+'*'))
    if ($helper -or $server -or $preview) { Stop-Process -Id $p.ProcessId -ErrorAction SilentlyContinue }
}
"""
try:
    subprocess.run(["powershell.exe","-NoProfile","-NonInteractive","-Command",cleanup],
                   env=env,capture_output=True,timeout=8,creationflags=quiet)
except (OSError,subprocess.TimeoutExpired):
    pass

backup=player/".previous-monitor-0.txt"
previous=Path(backup.read_text("utf-8-sig").splitlines()[0]) if backup.is_file() else None
if not previous or not previous.is_file():
    print("The recorded former wallpaper file could not be found.")
    sys.exit(1)
if current_saved()==previous or reported(previous):
    print("Previous Wallpaper Engine scene is selected.")
    sys.exit(0)
engine=host/"wallpaper64.exe"
run([engine,"-control","openWallpaper","-file",previous,"-monitor","0"],5)
for _ in range(8):
    if current_saved()==previous:
        print("Verified the previous Wallpaper Engine wallpaper.")
        sys.exit(0)
    time.sleep(.35)
if reported(previous):
    print("Verified the previous Wallpaper Engine wallpaper.")
    sys.exit(0)
print("Wallpaper Engine did not confirm restoration. In Wallpaper Engine, select Road With a View- (Widescreen).")
sys.exit(1)
