"""Build the Mizube v1 assets from Git objects, validate them, then publish once."""
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import time
from urllib.request import Request, urlopen


REPO = "nisen0808-web/mizube-pond-desktop"
TARGET = "857cd4f0d2ba68c53048eb5a20c2e6bdefd900fa"
TAG = "v1.0.0"
BASE = f"repos/{REPO}"
TITLE = "水边的电车 · Mizube 1.0"
NOTES = """## Windows 动态桌面

下载 [Mizube_Living_Desktop.zip](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Living_Desktop.zip)，完整解压，双击 `Preview.cmd` 预览。`Apply-Wallpaper.cmd` 设置桌面，`Restore-Wallpaper.cmd` 恢复原壁纸。

Living 版包含两节车厢和兔子，分辨率 7680 × 2160，静音循环 32 秒，提供 60 和 120 fps 两版。可先看 [预览视频](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Living_Preview.mp4)。

## 四列车分镜

[无损 PNG](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Four_Trains_Storyboard.png) 展示两列普通电车和两列新干线。去掉兔子、每 75 秒一班车和 240 fps 都是下一版的设计目标。

## 还原完整素材

下载下方 Source code (zip)，解压后在包含 `restore-assets.py` 的目录中运行 `python restore-assets.py --dest Mizube`。程序按清单下载 18 个文件，合计约 3 GB，校验 SHA-256 后还原 1,642 个路径，约 4.10 GB。离线操作请先将这 18 个文件放入 packs 目录，运行 `python restore-assets.py --packs-dir packs --dest Mizube`。

[文件清单](https://github.com/nisen0808-web/mizube-pond-desktop/blob/v1.0.0/manifest.json) · [SHA-256](https://github.com/nisen0808-web/mizube-pond-desktop/blob/v1.0.0/SHA256SUMS) · [第三方来源与说明](https://github.com/nisen0808-web/mizube-pond-desktop/tree/main#文件说明)
"""


def require(value, message):
    if not value:
        raise ValueError(message)


def api(path, method="GET", body=None):
    args = ["gh", "api", "-X", method, f"{BASE}/{path}"]
    if body is not None:
        args += ["--input", "-"]
    return json.loads(subprocess.check_output(
        args, input=None if body is None else json.dumps(body).encode()
    ))


def source(part):
    sha = part["sha"]
    require(re.fullmatch("[0-9a-f]{40}", sha), "Invalid blob identifier")
    for attempt in range(3):
        try:
            return subprocess.check_output([
                "gh", "api", f"{BASE}/git/blobs/{sha}",
                "-H", "Accept: application/vnd.github.raw+json"
            ], timeout=120)
        except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
            if attempt == 2:
                raise
            time.sleep(3 * (attempt + 1))


def assemble(pack, parts, directory, get=source):
    name = pack["name"]
    require(re.fullmatch(r"Mizube[\w.-]+", name, re.ASCII), "Invalid filename")
    path = directory / name
    digest = hashlib.sha256()
    with path.open("xb") as output:
        for i, part in enumerate(parts):
            require(part["file"] == name and part["offset"] == output.tell()
                    and part["name"] == f"{name}.part{i:03}", f"Part order: {name}")
            chunk = get(part)
            require(len(chunk) == part["size"], f"Part size: {part['name']}")
            git_id = hashlib.sha1(f"blob {len(chunk)}\0".encode() + chunk).hexdigest()
            require(git_id == part["sha"], f"Part hash: {part['name']}")
            output.write(chunk)
            digest.update(chunk)
        require(output.tell() == pack["bytes"] and digest.hexdigest() == pack["sha256"],
                f"Pack size or SHA-256: {name}")
    print("Verified", name, pack["bytes"], digest.hexdigest(), flush=True)


def validate_assets(release, catalog, complete):
    assets = {a["name"]: a for a in release["assets"]}
    require(len(assets) == len(release["assets"]), "Duplicate assets")
    require(assets.keys() <= catalog.keys(), "Unexpected assets in release")
    if complete:
        require(assets.keys() == catalog.keys(), "Incomplete release")
    for name, a in assets.items():
        pack = catalog[name]
        require(a["state"] == "uploaded" and a["size"] == pack["bytes"]
                and a.get("digest") == "sha256:" + pack["sha256"], f"Remote mismatch: {name}")
    return assets


def publish(directory, catalog):
    matches = [r for r in api("releases?per_page=100") if r["tag_name"] == TAG]
    require(len(matches) <= 1, "Ambiguous version")
    values = dict(tag_name=TAG, target_commitish=TARGET, name=TITLE, body=NOTES)
    if matches:
        release = matches[0]
        require(release["draft"] and release["target_commitish"] in (TARGET, "main"),
                "Existing public or unexpected release, leaving it unchanged")
    else:
        release = api("releases", "POST", dict(values, draft=True))
    key = f"releases/{release['id']}"
    current = validate_assets(release, catalog, False)
    for name in catalog:
        if name in current:
            continue
        print("Uploading", name, flush=True)
        subprocess.run(["gh", "release", "upload", TAG, str(directory / name),
                        "--repo", REPO], check=True, timeout=480)
    fresh = api(key)
    require(fresh["draft"] and fresh["tag_name"] == TAG, "Draft changed")
    validate_assets(fresh, catalog, True)
    result = api(key, "PATCH", dict(values, draft=False, prerelease=False))
    require(not result["draft"], "Still in draft")
    validate_assets(result, catalog, True)
    print("Published", result["html_url"], flush=True)


def verify_download(pack):
    name = pack["name"]
    url = f"https://github.com/{REPO}/releases/download/{TAG}/{name}"
    for i in range(3):
        try:
            digest, size = hashlib.sha256(), 0
            with urlopen(Request(url, headers={"User-Agent": "Mizube-public-check"}), timeout=180) as src:
                while block := src.read(1024 * 1024):
                    size += len(block)
                    digest.update(block)
            require(size == pack["bytes"] and digest.hexdigest() == pack["sha256"], name)
            print("Downloaded", name, size, digest.hexdigest(), flush=True)
            return
        except OSError:
            if i == 2:
                raise
            time.sleep(5 * (i + 1))


def main():
    require(os.getenv("GITHUB_REPOSITORY") == REPO
            and os.getenv("GITHUB_REF") == "refs/heads/publish-mizube-v1", "Unexpected repository/ref")
    manifest = json.loads(Path("manifest.json").read_text(encoding="utf-8"))
    require(manifest["release"] == TAG and manifest["repository"] == REPO, "Unexpected manifest")
    catalog = {p["name"]: p for p in manifest["packs"]}
    sums = {name: sha for sha, name in (line.split() for line in Path("SHA256SUMS").read_text().splitlines())}
    require(len(catalog) == 18 and sums == {k: v["sha256"] for k, v in catalog.items()}, "Catalog mismatch")
    parts = json.loads(Path("release/parts.json").read_text(encoding="utf-8"))
    names = sorted({p["file"] for p in parts})
    require(names and set(names) <= catalog.keys(), "Invalid parts")
    with tempfile.TemporaryDirectory() as tmp, ThreadPoolExecutor(3) as workers:
        root = Path(tmp)
        packs = root / "packs"
        packs.mkdir()
        jobs = [workers.submit(assemble, catalog[k], [p for p in parts if p["file"] == k], packs)
                for k in names]
        for job in jobs:
            job.result()
        if set(names) != catalog.keys():
            print("Staging check only. No release changed.", flush=True)
            return
        require(len(parts) == 251 and len(manifest["files"]) == 1642, "Wrong archive revision")
        subprocess.run(["python3", "restore-assets.py", "--packs-dir", str(packs),
                        "--dest", str(root / "restored")], check=True)
        publish(packs, catalog)
        list(workers.map(verify_download, catalog.values()))
        print("All 18 public downloads match the manifest.", flush=True)


if __name__ == "__main__":
    main()
