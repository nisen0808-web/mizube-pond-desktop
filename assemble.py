"""Assemble an immutable snapshot of the public media branch. No assets are executed."""
from pathlib import Path
import hashlib
import json
import re
import subprocess
import sys

root = Path(__file__).resolve().parent
manifest = json.loads((root / "manifest.json").read_text(encoding="utf8"))
snapshot = json.loads((root / "release-index.json").read_text(encoding="utf8"))
commit = snapshot["commit"]
if not re.fullmatch("[a-f0-9]{40}", commit):
    raise ValueError("Invalid archive commit")
known = {row["name"]: row for row in manifest["packs"]}
wanted = snapshot["files"]
if not wanted or not set(wanted).issubset(known):
    raise ValueError("Unknown or missing downloads")
for name in wanted:
    if not re.fullmatch(r"Mizube[-_.a-zA-Z0-9]+", name):
        raise ValueError(name)
if "--verify-remote" in sys.argv:
    assets = json.loads(Path("uploaded.json").read_text(encoding="utf8"))["assets"]
    remote = {asset["name"]: asset for asset in assets}
    for name in wanted:
        item = remote[name]
        if (item["size"] != known[name]["bytes"] or
                item.get("digest") != "sha256:" + known[name]["sha256"]):
            raise ValueError("Remote SHA-256 or size mismatch: " + name)
        print("Verified on GitHub:", name)
    if set(wanted) == set(known):
        Path("complete").touch()
    sys.exit()

archive = Path("archive")
if not archive.exists():
    subprocess.run(["git", "init", "-q", str(archive)], check=True)
    subprocess.run(["git", "-C", str(archive), "fetch", "--no-tags", "--depth=1",
                    "https://github.com/nisen0808-web/mizube-pond-desktop.git", commit], check=True)
    subprocess.run(["git", "-C", str(archive), "checkout", "-q", "--detach", commit], check=True)
out = Path("downloads")
out.mkdir(exist_ok=True)
for name, count in wanted.items():
    if type(count) is not int or not 0 < count < 100:
        raise ValueError(name)
    h = hashlib.sha256()
    with (out / name).open("wb") as stream:
        for part in range(count):
            data = (archive / "parts" / f"{name}.part{part:03}").read_bytes()
            stream.write(data)
            h.update(data)
    if (out / name).stat().st_size != known[name]["bytes"] or h.hexdigest() != known[name]["sha256"]:
        raise ValueError("Local SHA-256 or size mismatch: " + name)
    print("Verified:", name, h.hexdigest(), flush=True)
