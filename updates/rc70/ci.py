"""Cloud-only packaging. No desktop, startup or /s commands."""
import hashlib
import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8", errors="backslashreplace")
root = Path.cwd()
dist = root / "dist"
src = dist / "Mizube_RC70_Source.zip"
qa = dist / "qa"
desktop = root / "clean" / "desktop"
before = root / "baseline" / "desktop"
csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"


def run(folder, *args):
    subprocess.run([str(arg) for arg in args], cwd=folder, check=True)


def cmd(folder, *args):
    run(folder, "cmd.exe", "/d", "/c", *args)


def sha(f):
    with f.open("rb") as data:
        return hashlib.file_digest(data, "sha256").hexdigest()


def verify():
    run(desktop, desktop / "Identity49.exe", "3.1.0-rc.70")
    expected = (qa / "expected.txt").read_text().strip()
    for name in ["Mizube.exe", "Mizube.scr"]:
        if sha(desktop / name) != expected:
            raise RuntimeError("Inconsistent desktop or saver")
    print("PASS RC70 desktop and saver identity, same SHA256", expected)


def build():
    qa.mkdir(parents=True)
    with zipfile.ZipFile(src, "x", zipfile.ZIP_DEFLATED, compresslevel=2) as z:
        for f in sorted(Path("desktop").rglob("*")):
            if not f.is_file() or "obj" in f.parts or f.suffix.lower() in (".exe", ".scr", ".pdb", ".csv", ".bc7"):
                continue
            if f.is_symlink():
                raise ValueError(f)
            z.write(f, f.as_posix())
    with zipfile.ZipFile(src) as z:
        if z.testzip() is not None:
            raise ValueError("Source archive failed CRC")
        z.extractall(root / "clean")
    print("PASS standalone source archive SHA256", sha(src))
    cmd(desktop, "Build.cmd")
    run(desktop, csc, "/nologo", "/out:Identity49.exe", r"qa\Identity49.cs")
    (qa / "expected.txt").write_text(sha(desktop / "Mizube.exe"))
    verify()


def test():
    verify()
    cmd(desktop, "Build.cmd", "test")
    cmd(desktop, r"qa\CheckCpu.cmd")
    cmd(desktop, r"qa\CheckFirstLoad.cmd")
    run(desktop, desktop / "SaverTest.exe", "--surface")
    run(desktop, desktop / "Check.exe", "--host-test")
    cmd(desktop, r"qa\Window49.cmd", "smoke")
    verify()


def compare():
    verify()
    for probe, n in [("Captures49", 52), ("Motion49", 468)]:
        lists = []
        for d, label in [(before, "RC68-reference"), (desktop, "RC70")]:
            run(d, csc, "@Build.rsp", "/target:exe", "/main:Renderer",
                "/out:"+probe+".exe", r"src\*.cs", r"obj\UniformTiles.cs", desktop / "qa" / (probe+".cs"))
            target = qa / (probe+"-"+label+".txt")
            run(d, d / (probe+".exe"), target)
            lists.append(target.read_bytes().splitlines())
        if len(lists[0]) != n or lists[0] != lists[1]:
            for old, new in zip(*lists):
                if old != new:
                    print("First mismatch", old, new)
                    break
            raise RuntimeError("Pixel regression "+probe)
        print("PASS RC70 exact SHA256 match", probe, n)
    verify()
    if (desktop / "Mizube.bc7").stat().st_size < 1:
        raise RuntimeError("Missing shared texture cache")
    out = dist / "windows"
    out.mkdir()
    launchers = {"Preview":"--preview","Preview-Efficient":"--preview --efficient","Preview-LowMemory":"--preview --efficient --bc7","CheckStartup":"--check-startup","EnableStartup":"--enable-startup","DisableStartup":"--disable-startup","Restore":"--exit"}
    paths = []
    for name, flags in launchers.items():
        launcher = desktop / (name+".cmd")
        lines = launcher.read_text(encoding="ascii").splitlines()
        if len(lines)!=5 or lines[3]!='start "" "%~dp0Mizube.exe" '+flags:
            raise RuntimeError("Wrong command for "+name)
        paths.append(launcher)
    print("PASS RC70 seven optional command wrappers verified without executing any of them")
    paths += [desktop / name for name in ("Mizube.exe","Mizube.scr","MizubeSettings.exe","Mizube.bc7","使用说明.txt","RC70.md")]
    for path in paths:
        shutil.copyfile(path, out / path.name)
    manifest = "".join(sha(f)+"  "+f.name+"\n" for f in sorted(out.iterdir()))
    (out / "SHA256SUMS.txt").write_text(manifest, encoding="utf-8")
    (qa / "build.txt").write_text(os.environ["GITHUB_SHA"]+"\n"+sha(src)+"  "+src.name+"\n"+manifest,encoding="utf-8")
    print("PASS RC70 portable output", ascii(sorted(f.name for f in out.iterdir())))


if __name__ == "__main__":
    {"build":build, "test":test, "compare":compare}[sys.argv[1]]()
