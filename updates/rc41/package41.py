"""Produce a new RC41 source ZIP from the exact RC24 archive. No installation."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
SOURCE = "A40DFCEC02D3BEB5D96864DDDD2E48BFC2C9B15851CC3107B9B312756970C8AE"
OUTPUT = "Mizube_Desktop_3.1_RC41_Source.zip"
TEXT = {
    "README.md", "desktop/README.txt", "desktop/使用说明.txt",
    "desktop/src/Coverage.cs", "desktop/src/DesktopPower.cs", "desktop/src/Program.cs", "desktop/src/Host.cs",
    "desktop/src/Scene.hlsl", "desktop/src/Scene.cs", "desktop/src/PlaybackPolicy.cs", "desktop/src/TextureLoading.cs",
    "desktop/src/GpuMemorySample.cs", "desktop/src/SaverShow.cs", "desktop/src/RenderPasses.cs",
    "desktop/src/OutputTiming.cs", "desktop/src/LoadGuard.cs", "desktop/src/Gpu.cs", "desktop/src/DeviceRecovery.cs", "desktop/src/TileScene.cs",
    "desktop/qa/CheckCpu.cmd", "desktop/qa/SaverLifecycle22.cs",
    "desktop/qa/SaverWait23.cs", "desktop/qa/SaverHandoff24.cs",
}
ADDED = {"desktop/src/DetachedSleep25.cs", "desktop/qa/DetachedSleepTest25.cs",
         "desktop/src/SaverRest26.cs", "desktop/qa/SaverRestTest26.cs"}


def digest(data):
    return hashlib.sha256(data).hexdigest().upper()


def build(data, out):
    # Process in memory. Never extract, import, build or execute archive contents.
    with zipfile.ZipFile(data) as src:
        names = src.namelist()
        if len(names) != len(set(names)) or ADDED.intersection(names):
            raise ValueError("Duplicate file or existing update")
        old = {k: src.read(k).decode("utf-8") for k in TEXT}
        result = subprocess.run(["node", str(HERE / "patch41.cjs")],
                                input=json.dumps(old).encode("utf-8"),
                                check=True, stdout=subprocess.PIPE)
        edits = json.loads(result.stdout.decode("utf-8"))
        if set(edits) != TEXT | ADDED:
            raise ValueError("Unexpected patch footprint")
        expected = {}
        with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as dst:
            for name in names + sorted(ADDED):
                content = edits[name].encode("utf-8") if name in edits else src.read(name)
                expected[name] = digest(content)
                stamp = src.getinfo(name).date_time if name in names else (2026,12,19,0,0,0)
                info = zipfile.ZipInfo(name, stamp)
                info.create_system = 0
                info.external_attr = 0x10 if name.endswith("/") else 0x20
                dst.writestr(info, content, compress_type=zipfile.ZIP_DEFLATED, compresslevel=1)
    with zipfile.ZipFile(out) as verify:
        if {n: digest(verify.read(n)) for n in verify.namelist()} != expected:
            raise ValueError("Output verification failed")
        print("Verified", len(expected), "entries,", len(names)-len(TEXT), "unchanged")


def main(source):
    import io
    target = Path.cwd() / OUTPUT
    if target.exists():
        raise FileExistsError(target)
    raw = Path(source).read_bytes()
    if digest(raw) != SOURCE:
        raise ValueError("Use the unmodified Mizube_Desktop_3.1_RC24_Source.zip")
    # A same-directory hard link publishes only the complete, verified archive.
    # If another invocation won the race its file cannot be overwritten.
    with tempfile.TemporaryDirectory(dir=target.parent) as temp:
        pending = Path(temp) / OUTPUT
        build(io.BytesIO(raw), pending)
        checksum = digest(pending.read_bytes())
        os.link(pending, target)
        print(checksum, target.name)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python package37.py Mizube_Desktop_3.1_RC24_Source.zip")
    main(sys.argv[1])
