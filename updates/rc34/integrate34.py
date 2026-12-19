"""Windows-only RC24 -> RC34. Build in a disposable tree and never install."""
from pathlib import Path, PurePosixPath
import hashlib
import io
import os
import shutil
import subprocess
import sys
import tempfile
import zipfile
import package34

HERE = Path(__file__).resolve().parent
IDENTITY = "3.1.0-rc.34"
FINAL = "Mizube_Desktop_3.1_RC34_Verified.zip"


def sha(path):
    h = hashlib.sha256()
    with path.open("rb") as src:
        for block in iter(lambda: src.read(1024*1024), b""):
            h.update(block)
    return h.hexdigest()


def run(directory, *args):
    subprocess.run([str(a) for a in args], cwd=directory, check=True)


def unpack(archive, target):
    target.mkdir()
    names = set()
    with zipfile.ZipFile(archive) as z:
        for item in z.infolist():
            raw = item.filename
            name = PurePosixPath(raw)
            if not name.parts or name.is_absolute() or "\\" in raw or ":" in raw or any(
                    x in {".", ".."} or x.rstrip(". ") != x for x in name.parts):
                raise ValueError("Unexpected archive path")
            key = str(name).casefold()
            if key in names:
                raise ValueError("Duplicate archive path")
            names.add(key)
            dst = target.joinpath(*name.parts)
            if item.is_dir():
                dst.mkdir(parents=True, exist_ok=True)
            else:
                dst.parent.mkdir(parents=True, exist_ok=True)
                with z.open(item) as src, dst.open("xb") as out:
                    shutil.copyfileobj(src, out)
    return target / "desktop"


def build_and_verify(desktop, expected):
    exe, scr = desktop / "Mizube.exe", desktop / "Mizube.scr"
    if exe.exists() or scr.exists():
        raise FileExistsError("Stale executable in source tree")
    run(desktop, "cmd.exe", "/d", "/c", "Build.cmd")
    if sha(exe) != sha(scr):
        raise ValueError("EXE and SCR differ")
    initial = sha(exe)
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    run(desktop, csc, "/nologo", "/platform:x64", "/out:Identity34.exe", HERE / "Identity34.cs")
    run(desktop, desktop / "Identity34.exe", expected)
    run(desktop, "cmd.exe", "/d", "/c", "Build.cmd", "test")
    run(desktop, "cmd.exe", "/d", "/c", r"qa\CheckCpu.cmd")
    run(desktop, "cmd.exe", "/d", "/c", r"qa\CheckFirstLoad.cmd")
    if sha(exe) != initial or sha(scr) != initial:
        raise ValueError("Post-test binary mismatch")
    print("PASS paired binaries and offline QA", expected, initial)
    return exe, scr


def pack(archive, paths):
    manifest = "".join(sha(p) + "  " + p.name + "\n" for p in paths)
    with zipfile.ZipFile(archive, "x", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for p in paths:
            z.write(p, p.name)
        z.writestr("SHA256SUMS.txt", manifest)
    with zipfile.ZipFile(archive) as z:
        if z.testzip() or z.read("SHA256SUMS.txt").decode() != manifest:
            raise ValueError("Distribution verification failed")
        for p in paths:
            if hashlib.sha256(z.read(p.name)).hexdigest() != sha(p):
                raise ValueError("Content changed: "+p.name)


def integrate(source):
    target = Path.cwd() / FINAL
    if target.exists():
        raise FileExistsError(target)
    data = source.read_bytes()
    if package34.digest(data) != package34.SOURCE:
        raise ValueError("Expected original RC24 source SHA-256")
    with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
        root = Path(tmp)
        archive = root / package34.OUTPUT
        package34.build(io.BytesIO(data), archive)
        desktop = unpack(archive, root / "source")
        exe, scr = build_and_verify(desktop, IDENTITY)
        pending = root / FINAL
        pack(pending, [archive, exe, scr])
        os.link(pending, target)
    print("PASS RC34 verified bundle", target.name, sha(target))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("python integrate34.py Mizube_Desktop_3.1_RC24_Source.zip")
    integrate(Path(sys.argv[1]))
