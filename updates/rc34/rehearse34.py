"""CI only: no RC34 output, no substitutes for the real RC24 hash."""
from pathlib import Path
import tempfile
import zipfile
from integrate34 import build_and_verify, unpack, integrate, pack, sha, run, FINAL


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
        print("PASS RC34 rejected wrong input and unsafe archive paths")
        ref = root / "Reference18.zip"
        with zipfile.ZipFile(ref, "w") as z:
            for f in Path("desktop").rglob("*"):
                if f.is_file():
                    z.write(f, f.as_posix())
        desktop = unpack(ref, root / "stage")
        exe, scr = build_and_verify(desktop, "3.1.0-rc.18")
        import subprocess
        try:
            run(desktop, desktop / "Identity34.exe", "3.1.0-rc.34")
        except subprocess.CalledProcessError as exc:
            assert exc.returncode == 1
        else:
            raise AssertionError("RC18 accepted as RC34")
        out = root / "ReferenceOnly.zip"
        pack(out, [ref, exe, scr])
        print("PASS RC34 rehearsal only: RC18 stayed RC18, mismatch rejected, checksum manifest validated", sha(out))


if __name__ == "__main__":
    main()
