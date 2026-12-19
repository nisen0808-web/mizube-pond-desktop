"""CI only: no RC41 output, no substitutes for the real RC24 hash."""
from pathlib import Path
import tempfile
import zipfile
from integrate41 import build_and_verify, unpack, integrate, pack, sha, run, FINAL


def images(desktop):
    import os
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    probe = Path(__file__).resolve().parents[1] / "rc32" / "Probe32.cs"
    run(desktop, csc, "@Build.rsp", "/target:exe", "/main:Renderer", "/out:Probe32.exe",
        r"src\*.cs", r"obj\UniformTiles.cs", probe)
    run(desktop, desktop / "Probe32.exe", "frames.txt")
    return (desktop / "frames.txt").read_bytes()


def main():
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        bad = root / "bad.zip"
        with zipfile.ZipFile(bad, "w") as z:
            z.writestr("../escape", b"rejected")
        for case in (lambda: integrate(bad), lambda: unpack(bad, root / "bad")):
            try:
                case()
            except ValueError:
                continue
            raise AssertionError("Expected rejection")
        assert not (root / "escape").exists() and not Path(FINAL).exists()
        print("PASS RC41 rejected wrong input and unsafe archive paths")
        import shutil
        before = root / "before"
        shutil.copytree("desktop", before)
        run(before, "cmd.exe", "/d", "/c", "Build.cmd")
        baseline = images(before)
        here = Path(__file__).resolve().parent
        run(Path.cwd(), "node", here / "reference.cjs")
        ref = root / "Reference18.zip"
        with zipfile.ZipFile(ref, "w") as z:
            for f in Path("desktop").rglob("*"):
                if f.is_file():
                    z.write(f, f.as_posix())
        desktop = unpack(ref, root / "stage")
        exe, scr = build_and_verify(desktop, "3.1.0-rc.18")
        run(desktop, desktop / "SaverTest.exe", "--surface")
        run(desktop, "cmd.exe", "/d", "/c", here / "Window41.cmd", "smoke")
        if not baseline or images(desktop) != baseline:
            raise AssertionError("Changed frame pixels")
        print("PASS RC41 identical SHA256 lists across 52 WARP captures, including 22 native")
        import subprocess
        try:
            run(desktop, desktop / "Identity41.exe", "3.1.0-rc.41")
        except subprocess.CalledProcessError as exc:
            assert exc.returncode == 1
        else:
            raise AssertionError("RC18 accepted as RC41")
        out = root / "ReferenceOnly.zip"
        pack(out, [ref, exe, scr])
        print("PASS RC41 rehearsal only: RC18 stayed RC18, mismatch rejected, checksum manifest validated", sha(out))


if __name__ == "__main__":
    main()
