"""Restore the complete Mizube project from an offline archive-v1 ZIP."""
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile


def main():
    root = Path(__file__).resolve().parent
    destination = root / "Mizube"
    catalog = json.loads((root / "manifest.json").read_text(encoding="utf-8"))
    packs = catalog["packs"]
    with tempfile.TemporaryDirectory(prefix="unpack-", dir=root) as tmp:
        for i, pack in enumerate(packs, 1):
            name = pack["name"]
            if not re.fullmatch(r"Mizube[-_.a-zA-Z0-9]+", name):
                raise ValueError(name)
            print(f"[{i}/{len(packs)}] {name}", flush=True)
            combined = Path(tmp) / name
            with combined.open("xb") as output:
                for fragment in sorted((root / "parts").glob(name + ".part[0-9][0-9][0-9]")):
                    with fragment.open("rb") as source:
                        shutil.copyfileobj(source, output, length=1024 * 1024)
            if combined.stat().st_size != pack["bytes"]:
                raise ValueError("Missing or truncated parts: " + name)
            subprocess.run([sys.executable, str(root / "restore-assets.py"), "--only", name,
                            "--dest", str(destination), "--packs-dir", tmp], check=True)
            combined.unlink()
        # Recheck every reconstructed file without allowing network fallback.
        subprocess.run([sys.executable, str(root / "restore-assets.py"), "--dest",
                        str(destination), "--packs-dir", tmp], check=True)
    print("Complete:", destination)


if __name__ == "__main__":
    main()
