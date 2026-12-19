"""Build the portable wallpaper and check its files against the tested project."""
from pathlib import Path
from collections import Counter
import hashlib
import base64
import json
import re
import sys
import zipfile

root = Path(__file__).resolve().parents[2]
project = root / "art_day"
artifact = root / "outputs" / "Mizube_Daylight_7680x2160.zip"
required = {"index.html", "scene.css", "rail.js", "village.js", "shore.js",
            "wildlife.js", "scene.js", "background.js", "paint.js", "project.json",
            "Preview.cmd", "Set-Desktop.cmd", "Restore-Desktop.cmd", "assistant.cmd"}
files = {}
for entry in sorted(project.rglob("*")):
    key = entry.relative_to(project)
    if not entry.is_file() or any(s.startswith(".") or s == "__pycache__" for s in key.parts):
        continue
    if entry.suffix.lower() in {".bak", ".tmp", ".psd", ".log", ".xcf"}:
        continue
    files[key.as_posix()] = entry
missing = required - files.keys()
if missing:
    raise SystemExit(f"Missing files: {missing}")
case_counts = Counter(x.casefold() for x in files)
assert all(count == 1 for count in case_counts.values())
manifest = json.loads(files["project.json"].read_text(encoding="utf-8-sig"))
assert manifest["file"] in files and manifest["type"] == "web"
layer_script=files["background.js"].read_text(encoding="ascii")
for art_file,variable in [("plate.jpg","POND_PLATE"),("plate-detail.jpg","POND_HD_PLATE")]:
    expected=files[art_file].read_bytes()
    assert expected!=(root/"art_v2"/art_file).read_bytes(),"Twilight paint present in day build: "+art_file
    match=re.search(r"window\."+variable+r"='data:image/jpeg;base64,([^']+)'",layer_script)
    assert match and base64.b64decode(match[1],validate=True)==expected,"Embedded paint mismatch: "+art_file
index = files["index.html"].read_text(encoding="utf-8-sig")
for link in re.findall(r'<(?:script|link)\b[^>]*(?:src|href)="([^"]+)"',index):
    assert link.split("?",1)[0].lstrip("./") in files, link

artifact.parent.mkdir(parents=True, exist_ok=True)
temporary = artifact.with_suffix(".building.zip")
with zipfile.ZipFile(temporary, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=7) as z:
    for key, path in files.items():
        mode = zipfile.ZIP_STORED if path.suffix.lower() in {".webp",".jpg",".jpeg",".png",".gif"} else zipfile.ZIP_DEFLATED
        z.write(path, "Mizube_Daylight/"+key, compress_type=mode)
with zipfile.ZipFile(temporary) as z:
    assert z.testzip() is None
    assert {n.removeprefix("Mizube_Daylight/") for n in z.namelist()} == set(files)
    for key,path in files.items():
        assert z.read("Mizube_Daylight/"+key) == path.read_bytes(), key
temporary.replace(artifact)
print(json.dumps(dict(archive=str(artifact),files=len(files),
                      bytes=artifact.stat().st_size,
                      sha256=hashlib.sha256(artifact.read_bytes()).hexdigest()), ensure_ascii=True))
