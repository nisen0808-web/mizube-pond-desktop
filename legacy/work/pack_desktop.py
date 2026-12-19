from pathlib import Path
import hashlib
from zipfile import ZipFile, ZIP_DEFLATED

root = Path("interactive/package")
files = sorted(p for p in root.rglob("*") if p.is_file() and "__pycache__" not in p.parts)
dest = Path("outputs/Tidal_Observatory_AI_Windows.zip")
with ZipFile(dest, "w", ZIP_DEFLATED, compresslevel=6) as packed:
    for path in files:
        packed.write(path, path.relative_to(root).as_posix())
with ZipFile(dest) as packed:
    assert packed.testzip() is None
    assert {"Start.cmd","Set-Wallpaper.cmd","Enable-Local-AI.cmd","使用说明.txt","bridge/server.py","wallpaper/index.html","bridge/runtime/python.exe"} <= set(packed.namelist())
    for path in files:
        assert packed.read(path.relative_to(root).as_posix()) == path.read_bytes()
print(len(files), dest.stat().st_size, hashlib.sha256(dest.read_bytes()).hexdigest())
