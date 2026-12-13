"""Compare raw BGRA frames of two trusted local Check.exe builds, without PNG files."""
import argparse
import hashlib
import subprocess
from pathlib import Path

TIMES = [0, 8.3, 65.5, 80.1, 153.45, 209.1, 227.45, 383.65, 387.1, 390,
         399, 820, 1230.5, 1799.9, 384.625, 388.327, 147.62, 282.556, 709.43, 1.593]


def hashes(exe, w, h):
    exe = exe.resolve(strict=True)
    args = [str(exe), "test-movie", str(w), str(h), "-", "1"]
    for t in TIMES:
        args.extend((str(t), "1"))
    out = []
    with subprocess.Popen(args, cwd=exe.parent, stdout=subprocess.PIPE) as proc:
        for t in TIMES:
            data = proc.stdout.read(w * h * 4)
            if len(data) != w * h * 4:
                raise RuntimeError(f"Short frame at {t}")
            out.append(hashlib.sha256(data).digest())
        if proc.stdout.read(1):
            raise RuntimeError("Unexpected extra frame data")
        if proc.wait():
            raise RuntimeError(f"Check.exe failed ({proc.returncode})")
    return out


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("previous", type=Path, help="Path to the earlier Check.exe")
    parser.add_argument("--current", type=Path, default=Path(__file__).resolve().parents[1] / "Check.exe")
    args = parser.parse_args()
    if args.previous.samefile(args.current):
        parser.error("Pass two different executables")
    for w, h in [(7680, 2160), (1920, 1080), (5120, 1440)]:
        old = hashes(args.previous, w, h)
        new = hashes(args.current, w, h)
        changed = [t for t, left, right in zip(TIMES, old, new) if left != right]
        if changed:
            raise SystemExit(f"{w}x{h}: frames differ at {changed}")
        print(f"PASS {w}x{h}: {len(old)} identical BGRA frames")
