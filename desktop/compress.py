"""Bake GPU-ready BC7 textures for Mizube Desktop.

Each PNG in assets/ whose width and height are multiples of 4 is premultiplied,
reduced to a full mip chain with a 2 x 2 box filter, encoded as BC7_UNORM and
written as a gzip-compressed DDS file to assets/bc7/<name>.dds.gz.
Build.cmd embeds the .dds.gz in place of the PNG when it exists. The renderer
then uploads it directly, which uses a quarter of the video memory of RGBA8,
and skips PNG decoding and GenerateMips at start-up.

Run once after changing any texture (Python 3.10+, Pillow, NumPy, etcpak):
    python compress.py            rebuild stale textures
    python compress.py --all      rebuild everything
    python compress.py --check    only verify assets/bc7/sources.txt (no etcpak needed)

Textures with a width or height that is not a multiple of 4 stay PNG, because
padding them would change their texture coordinates.
"""
from pathlib import Path
import gzip
import hashlib
import struct
import sys

HERE = Path(__file__).resolve().parent
ASSETS = HERE / "assets"
OUT = ASSETS / "bc7"
SOURCES = OUT / "sources.txt"
# Kept as RGBA8 on purpose: none at the moment. Add a name here to opt out.
KEEP_PNG = set()
DXGI_FORMAT_BC7_UNORM = 98


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def eligible():
    for png in sorted(ASSETS.glob("*.png")):
        with png.open("rb") as f:
            head = f.read(24)
        w, h = struct.unpack(">II", head[16:24])
        if png.stem not in KEEP_PNG and w % 4 == 0 and h % 4 == 0:
            yield png


def read_sources():
    table = {}
    if SOURCES.exists():
        for line in SOURCES.read_text(encoding="utf-8").splitlines():
            if line.strip():
                sha, name = line.split(None, 1)
                table[name] = sha
    return table


def check():
    table = read_sources()
    problems = []
    names = set()
    for png in eligible():
        names.add(png.name)
        out = OUT / (png.stem + ".dds.gz")
        if not out.exists():
            problems.append("missing " + out.name)
        elif table.get(png.name) != digest(png):
            problems.append("stale " + out.name)
    for out in OUT.glob("*.dds.gz"):
        if out.name[:-7] + ".png" not in names:
            problems.append("orphan " + out.name)
    for p in problems:
        print(p)
    print("BC7 textures up to date" if not problems else "Run: python compress.py")
    return 1 if problems else 0


def dds_header(w, h, levels):
    # DDS_HEADER with DDPF_FOURCC 'DX10', followed by DDS_HEADER_DXT10.
    flags = 0x1 | 0x2 | 0x4 | 0x1000 | 0x20000 | 0x80000  # caps|height|width|pixelformat|mipcount|linearsize
    linear = max(1, (w + 3) // 4) * 16 * max(1, (h + 3) // 4)
    header = struct.pack("<4sIIIIII", b"DDS ", 124, flags, h, w, linear, 0) + struct.pack("<I", levels)
    header += b"\0" * 44
    header += struct.pack("<II4sIIIII", 32, 0x4, b"DX10", 0, 0, 0, 0, 0)
    header += struct.pack("<IIIII", 0x1000 | 0x400000 | 0x8, 0, 0, 0, 0)  # texture|mipmap|complex
    header += struct.pack("<IIIII", DXGI_FORMAT_BC7_UNORM, 3, 0, 1, 1)  # 2D, array 1, premultiplied alpha
    assert len(header) == 148
    return header


def shrink(a, axis, n, np):
    size = a.shape[axis]
    if size == n:
        return a
    edges = (np.arange(n + 1) * size) // n
    total = np.cumsum(a, axis=axis, dtype=np.float64)
    total = np.concatenate([np.zeros_like(np.take(total, [0], axis=axis)), total], axis=axis)
    sums = np.take(total, edges[1:], axis=axis) - np.take(total, edges[:-1], axis=axis)
    shape = [1] * a.ndim
    shape[axis] = n
    return (sums / (edges[1:] - edges[:-1]).reshape(shape)).astype(np.float32)


def bake(png, etcpak, np, Image, params):
    image = Image.open(png).convert("RGBA")
    rgba = np.asarray(image, dtype=np.float32)
    alpha = rgba[..., 3:4] / 255.0
    level = np.concatenate([rgba[..., :3] * alpha, rgba[..., 3:4]], axis=-1)
    blocks = []
    while True:
        h, w = level.shape[:2]
        pixels = np.clip(np.rint(level), 0, 255).astype(np.uint8)
        bw, bh = (w + 3) // 4 * 4, (h + 3) // 4 * 4
        if (bw, bh) != (w, h):
            pixels = np.pad(pixels, ((0, bh - h), (0, bw - w), (0, 0)), mode="edge")
        blocks.append(etcpak.compress_bc7(np.ascontiguousarray(pixels).tobytes(), bw, bh, params))
        if w == 1 and h == 1:
            break
        # D3D11 mip size is floor(n / 2). Each new texel averages the source
        # texels it covers, so an odd last row or column is folded in.
        level = shrink(shrink(level, 1, max(1, w // 2), np), 0, max(1, h // 2), np)
    data = dds_header(image.width, image.height, len(blocks)) + b"".join(blocks)
    out = OUT / (png.stem + ".dds.gz")
    tmp = out.with_suffix(".tmp")
    with gzip.GzipFile(tmp, "wb", compresslevel=9, mtime=0) as f:
        f.write(data)
    tmp.replace(out)
    return out


def main(argv):
    if "--check" in argv:
        return check()
    import numpy as np
    import etcpak
    from PIL import Image
    params = etcpak.BC7CompressBlockParams()
    params.init_linear_weights()
    params.m_uber_level = 4
    params.m_max_partitions = 64
    params.m_try_least_squares = True
    params.m_mode17_partition_estimation_filterbank = True
    OUT.mkdir(exist_ok=True)
    table = read_sources()
    rebuild_all = "--all" in argv
    keep = {}
    for png in eligible():
        sha = digest(png)
        out = OUT / (png.stem + ".dds.gz")
        if rebuild_all or table.get(png.name) != sha or not out.exists():
            bake(png, etcpak, np, Image, params)
            print("baked", out.name, out.stat().st_size // 1024, "KB", flush=True)
        keep[png.name] = sha
    for out in OUT.glob("*.dds.gz"):
        if out.name[:-7] + ".png" not in keep:
            out.unlink()
    SOURCES.write_text("".join("%s  %s\n" % (keep[n], n) for n in sorted(keep)), encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
