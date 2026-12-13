"""Restore the four original Mizube 3.0 release files from this archive."""
import hashlib
from pathlib import Path
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
PARTS = ROOT / "parts"
DEST = ROOT / "downloads"


def restore(name, expected):
    if not name.startswith("Mizube_") or Path(name).name != name:
        raise ValueError(name)
    whole = PARTS / name
    segments = [whole] if whole.is_file() else sorted(PARTS.glob(name + ".[0-9][0-9][0-9]"))
    with TemporaryDirectory(dir=DEST) as temp:
        path = Path(temp) / name
        digest = hashlib.sha256()
        with path.open("xb") as output:
            for index, part in enumerate(segments):
                if part != whole and part.name != f"{name}.{index:03}":
                    raise ValueError(f"Missing part {index} for {name}")
                with part.open("rb") as source:
                    while block := source.read(1024 * 1024):
                        digest.update(block)
                        output.write(block)
        if digest.hexdigest() != expected:
            raise ValueError(f"Bad or incomplete archive for {name}")
        target = DEST / name
        if target.exists():
            with target.open("rb") as existing:
                check = hashlib.sha256()
                while block := existing.read(1024 * 1024):
                    check.update(block)
                if check.hexdigest() != expected:
                    raise FileExistsError(f"Conflicting file {target}")
        else:
            path.rename(target)
        print(f"Verified {name}  {expected}")


if __name__ == "__main__":
    DEST.mkdir(exist_ok=True)
    for line in (ROOT / "SHA256SUMS").read_text("ascii").splitlines():
        sha, filename = line.split("  ", 1)
        restore(filename, sha)
