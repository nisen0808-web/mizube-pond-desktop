"""Assemble the personal Windows desktop, excluding playback status and test data."""
from pathlib import Path
import zipfile

root = Path(__file__).resolve().parents[1]
app = root / "pond_natural" / "player"
output = root / "outputs" / "Pond_Nature_Desktop_7680x2160.zip"
required = {
    "Pond.mp4", "Forest.mp4", "Set-Desktop.cmd", "Restore-Desktop.cmd", "PondLive.exe",
    "Start-Controls.cmd", "controls/PondControls.exe", "Eco/PondEco.exe",
    "Eco/Set-Wallpaper.cmd", "Eco/Stop-Wallpaper.cmd", "Eco/Open-Control.cmd",
    "Eco/bridge/runtime/python.exe", "Eco/bridge/server.py", "Eco/bridge/ecology.py",
    "Eco/wallpaper/index.html", "Eco/wallpaper/film.js", "Eco/wallpaper/life.js",
    "Eco/wallpaper/assets/pond-compat.mp4", "Eco/wallpaper/assets/forest-compat.mp4",
    "Eco/Microsoft.Web.WebView2.Core.dll", "Eco/WebView2Loader.dll", "使用说明.txt",
}
allowed_suffix = {".mp4", ".cmd", ".exe", ".py", ".dll", ".txt", ".pyd", ".zip",
                  "._pth", ".html", ".js", ".css", ".webp", ".md", ".cs", ".manifest"}

paths = {}
for path in app.rglob("*"):
    rel = path.relative_to(app)
    transient = any(part.startswith(".") or part in ("__pycache__", "WebView2", "EBWebView")
                    for part in rel.parts)
    if path.is_file() and not transient and path.suffix.lower() in allowed_suffix:
        paths[rel.as_posix()] = path
assert required <= paths.keys(), sorted(required - paths.keys())
with zipfile.ZipFile(output, "w") as archive:
    for name, path in sorted(paths.items()):
        compression = zipfile.ZIP_STORED if path.suffix in (".mp4", ".zip", ".webp") else zipfile.ZIP_DEFLATED
        archive.write(path, "PondDesktop/" + name, compress_type=compression)
with zipfile.ZipFile(output) as archive:
    assert archive.testzip() is None
    assert set(archive.namelist()) == {"PondDesktop/" + name for name in paths}
print(f"{len(paths)} files verified including full CRC; ZIP {output.stat().st_size:,} bytes")
