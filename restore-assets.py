#!/usr/bin/env python3
"""Rebuild this project's file tree from its manifest and verified GitHub Release packs."""

import argparse
from collections import Counter
import contextlib
import errno
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import sys
import tempfile
from urllib.parse import quote
from urllib.request import Request, urlopen
import zipfile


BLOCK = 1024 * 1024
HASH = re.compile(r"[0-9a-f]{64}")
TOKEN = re.compile(r"[A-Za-z0-9_.-]+")
DEVICE = re.compile(r"(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[1-9¹²³])(?:\..*)?", re.I)


def relparts(name):
    if not isinstance(name, str):
        raise ValueError("Expected a relative filename")
    pieces = name.split("/")
    for part in pieces:
        if (not part or part in (".", "..") or part.endswith((".", " "))
                or DEVICE.fullmatch(part) or part.casefold() == ".git"
                or any(ord(c) < 32 or c in '<>:"\\|?*' for c in part)):
            raise ValueError(f"Unsafe relative filename: {name!r}")
    return pieces


def is_link(path):
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    return stat.S_ISLNK(info.st_mode) or bool(
        getattr(info, "st_file_attributes", 0) & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0)
    )


def child(root, name):
    path = root
    for part in relparts(name):
        path = path / part
        if is_link(path):
            raise ValueError(f"Refusing a symlink or junction: {path}")
    return path


def validate_metadata(entry):
    if (not isinstance(entry, dict) or not isinstance(entry.get("sha256"), str)
            or not HASH.fullmatch(entry["sha256"]) or type(entry.get("bytes")) is not int
            or entry["bytes"] < 0):
        raise ValueError("Invalid SHA-256 or byte count in manifest")


def load_manifest(file):
    data = json.loads(file.read_text(encoding="utf-8-sig"))
    if type(data.get("version")) is not int or data["version"] != 1:
        raise ValueError("Unsupported manifest version")
    repo = data["repository"].split("/")
    for token in [*repo, data["release"]]:
        if not TOKEN.fullmatch(token) or token in (".", ".."):
            raise ValueError("Invalid repository or release")
    if len(repo) != 2 or not isinstance(data["packs"], list) or not isinstance(data["files"], list):
        raise ValueError("Invalid manifest structure")
    packs = {}
    pack_names = set()
    for entry in data["packs"]:
        validate_metadata(entry)
        name = entry["name"]
        if len(relparts(name)) != 1 or name.casefold() in pack_names:
            raise ValueError(f"Invalid or duplicate pack name: {name!r}")
        pack_names.add(name.casefold())
        packs[name] = entry
    paths = set()
    parents = set()
    counts = Counter()
    direct_packs = set()
    members = {}
    for entry in data["files"]:
        validate_metadata(entry)
        parts = relparts(entry["path"])
        normalized = "/".join(parts).casefold()
        if normalized in paths:
            raise ValueError(f"Duplicate file path: {entry['path']}")
        paths.add(normalized)
        parents.update("/".join(parts[:i]).casefold() for i in range(1, len(parts)))
        name = entry.get("pack")
        if name is not None and name not in packs:
            raise ValueError(f"Unknown pack for {entry['path']}")
        counts[name] += 1
        if type(entry.get("direct", False)) is not bool:
            raise ValueError(f"Invalid direct flag for {entry['path']}")
        if entry.get("direct"):
            if (name != parts[-1] or "member" in entry or name in direct_packs
                    or entry["bytes"] != packs[name]["bytes"]
                    or entry["sha256"] != packs[name]["sha256"]):
                raise ValueError(f"Invalid direct release file: {entry['path']}")
            direct_packs.add(name)
        elif name is not None:
            member = entry.get("member", entry["path"])
            relparts(member)
            identity = (entry["bytes"], entry["sha256"])
            if members.setdefault((name, member), identity) != identity:
                raise ValueError(f"Inconsistent aliases for {name} member {member}")
        elif "member" in entry:
            raise ValueError(f"ZIP member without a pack: {entry['path']}")
    for name in packs:
        if not counts[name]:
            raise ValueError(f"Invalid file count for {name}")
    if paths & parents:
        raise ValueError("A manifest file is also listed as a directory")
    return data, packs


def verify_stream(source, entry, label, *outputs):
    digest = hashlib.sha256()
    remaining = entry["bytes"]
    while remaining:
        block = source.read(min(BLOCK, remaining))
        if not block:
            break
        digest.update(block)
        for output in outputs:
            output.write(block)
        remaining -= len(block)
    if remaining or source.read(1) or digest.hexdigest() != entry["sha256"]:
        raise ValueError(f"Size or SHA-256 mismatch: {label}")


def verify_file(path, entry):
    if not path.is_file() or path.stat().st_size != entry["bytes"]:
        raise ValueError(f"Missing file or size mismatch: {path}")
    with path.open("rb") as stream:
        verify_stream(stream, entry, path)


def publish_new(tmp, target):
    # A hard link publishes atomically without replacing an existing file.
    try:
        os.link(tmp, target)
        return
    except FileExistsError:
        raise
    except OSError as error:
        if error.errno not in (errno.EACCES, errno.EPERM, errno.ENOSYS, errno.ENOTSUP,
                               errno.EOPNOTSUPP, errno.EXDEV, errno.EINVAL):
            raise
    with tmp.open("rb") as src, target.open("xb") as dest:
        try:
            shutil.copyfileobj(src, dest, BLOCK)
            dest.flush()
        except BaseException:
            dest.close()
            target.unlink(missing_ok=True)
            raise


@contextlib.contextmanager
def staged_file(entry, root, name):
    destination = child(root, name)
    destination.parent.mkdir(parents=True, exist_ok=True)
    temp = tempfile.NamedTemporaryFile(prefix=".restore-", dir=destination.parent, delete=False)
    temp_path = Path(temp.name)
    try:
        with temp:
            yield temp
        destination = child(root, name)
        try:
            publish_new(temp_path, destination)
        except FileExistsError:
            verify_file(child(root, name), entry)
    finally:
        temp_path.unlink(missing_ok=True)


def install_stream(source, entry, root, name):
    with staged_file(entry, root, name) as temp:
        verify_stream(source, entry, name, temp)


def get_pack(data, entry, packs_dir, cache, direct, dest):
    name = entry["name"]
    root = packs_dir or cache
    path = child(root, name)
    # Hash each pack once, mirroring the stream into any required direct output.
    with contextlib.ExitStack() as stack:
        outputs = []
        if path.exists() or packs_dir:
            if not path.is_file() or path.stat().st_size != entry["bytes"]:
                raise ValueError(f"Missing file or size mismatch: {path}")
            source = stack.enter_context(path.open("rb"))
        else:
            url = (f"https://github.com/{data['repository']}/releases/download/"
                   f"{quote(data['release'], safe='')}/{quote(name, safe='')}")
            request = Request(url, headers={"User-Agent": "Mizube-asset-restore/1"})
            print(f"Downloading {name} ({entry['bytes']:,} bytes)", flush=True)
            source = stack.enter_context(urlopen(request, timeout=120))
            outputs.append(stack.enter_context(staged_file(entry, root, name)))
        if direct and child(dest, direct["path"]) != path:
            outputs.append(stack.enter_context(staged_file(direct, dest, direct["path"])))
        verify_stream(source, entry, name, *outputs)
    return path


def restore(args):
    manifest = args.manifest.resolve(strict=True)
    data, packs = load_manifest(manifest)
    selected = set(args.only or [])
    unknown = selected.difference(packs)
    if unknown:
        raise ValueError(f"Unknown release file(s): {', '.join(sorted(unknown))}. Use --list.")
    files = [entry for entry in data["files"] if not selected or entry.get("pack") in selected]
    if args.list:
        counts = Counter(entry.get("pack") for entry in files)
        for name, pack in packs.items():
            if counts[name]:
                print(f"{name}\t{pack['bytes']:,} bytes\t{counts[name]} file(s)")
        return
    dest = (args.dest or manifest.parent).resolve()
    dest.mkdir(parents=True, exist_ok=True)
    offline = args.packs_dir.resolve(strict=True) if args.packs_dir else None
    jobs = {}
    verified_packs = {}
    skipped = 0
    # Check existing targets before writing, including files already in a clone.
    for entry in files:
        target = child(dest, entry["path"])
        if target.exists():
            verify_file(target, entry)
            if entry.get("direct"):
                verified_packs[entry["pack"]] = target
            skipped += 1
        else:
            jobs.setdefault(entry.get("pack"), []).append(entry)
    total = len(files) - skipped
    for entry in jobs.pop(None, []):
        source = child(manifest.parent, entry["path"])
        with source.open("rb") as stream:
            install_stream(stream, entry, dest, entry["path"])
    with contextlib.ExitStack() as stack:
        if args.cache_dir:
            cache = args.cache_dir.resolve()
            cache.mkdir(parents=True, exist_ok=True)
        elif not offline:
            cache = Path(stack.enter_context(tempfile.TemporaryDirectory(prefix="mizube-packs-")))
        else:
            cache = None
        for name, entries in jobs.items():
            pack = verified_packs.get(name)
            if pack is None:
                direct = next((e for e in entries if e.get("direct")), None)
                pack = get_pack(data, packs[name], offline, cache, direct, dest)
            print(f"Restoring {len(entries)} file(s) from {name}", flush=True)
            members = [entry for entry in entries if not entry.get("direct")]
            if members:
                with zipfile.ZipFile(pack) as archive:
                    for entry in members:
                        info = archive.getinfo(entry.get("member", entry["path"]))
                        if info.is_dir() or info.file_size != entry["bytes"]:
                            raise ValueError(f"Invalid ZIP member for {entry['path']}")
                        with archive.open(info) as source:
                            install_stream(source, entry, dest, entry["path"])
            if name not in verified_packs and not offline and not args.cache_dir:
                pack.unlink()
    print(f"Restored {total} file(s), verified {skipped} pre-existing file(s). Destination: {dest}")


def main():
    script = Path(__file__).resolve()
    default = next((p / "manifest.json" for p in (script.parent, script.parent.parent)
                    if (p / "manifest.json").is_file()), Path("manifest.json"))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, default=default, help="release manifest.json")
    parser.add_argument("--list", action="store_true", help="list available release files without downloading")
    parser.add_argument("--only", action="append", metavar="PACK", help="restore a named release file (repeatable)")
    parser.add_argument("--dest", type=Path, help="restore location (default: directory containing manifest)")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--packs-dir", type=Path, help="use only local, previously downloaded release files")
    group.add_argument("--cache-dir", type=Path, help="keep downloaded release files in this directory")
    try:
        restore(parser.parse_args())
    except (ValueError, TypeError, KeyError, AttributeError, OSError, RuntimeError, zipfile.BadZipFile) as error:
        print(f"Restore stopped: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
