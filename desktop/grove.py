"""Pack the existing Mizube animation art for the desktop renderer. No runtime dependencies."""
from pathlib import Path
import json
import math
import re
import sys

from PIL import Image


def pack(stage, out):
    stage = Path(stage)
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    count = byte_count = texels = 0

    def save(name, image):
        nonlocal count, byte_count, texels
        assert image.mode == "RGBA" and max(image.size) <= 4096
        path = out / ("g" + name + ".png")
        image.save(path, compress_level=7)
        count += 1
        byte_count += path.stat().st_size
        texels += image.width * image.height

    def art(name):
        with Image.open(stage / name) as image:
            return image.convert("RGBA")

    # Register each pose on a fixed point between the feet. Pose edges are
    # transparent so neighbouring tiles never bleed into the filtered samples.
    source = (stage / "mammals.js").read_text(encoding="utf8")
    meta = json.loads(re.search(r"const atlas = (.*);", source)[1])
    names = ["r%d-%d" % (g, f) for g in (1, 2, 3) for f in range(24)]
    names += ["i%d" % f for f in range(17)] + ["p%d" % f for f in range(21)]
    assert set(names) == set(meta["records"]) and len(names) == 110
    atlas = Image.new("RGBA", (11 * 240, 10 * 152))
    last = -1
    for i, name in enumerate(names):
        page, x, y, w, h, dx, dy = meta["records"][name]
        if page != last:
            source = art("mammals/squirrel/" + meta["pages"][page])
            last = page
        tile = Image.new("RGBA", (480, 304))
        assert dx + 280 >= 6 and dy + 280 >= 6
        assert dx + 280 + w < 475 and dy + 280 + h < 299
        tile.paste(source.crop((x, y, x + w, y + h)), (280 + dx, 280 + dy))
        atlas.paste(tile.resize((240, 152), Image.Resampling.LANCZOS),
                    ((i % 11) * 240, (i // 11) * 152))
    save("squirrel", atlas)

    # Original 5x3 foliage sheets contain a two-pixel gutter. Retile them
    # at half master resolution, preserving that gutter after resampling.
    groups = [("alderWest", 443, 620), ("alderEast", 657, 660),
              ("underbough", 724, 431), ("sunlit", 1160, 654),
              ("hangingWest", 720, 506), ("hangingEast", 761, 635),
              ("farTip", 1015, 455)]
    for i, (name, width, height) in enumerate(groups):
        src = art("canopy/" + name + ".webp")
        tw, th = src.width // 5, src.height // 3
        w, h = (width + 1) // 2, (height + 1) // 2
        sheet = Image.new("RGBA", ((w + 4) * 5, (h + 4) * 3))
        for n in range(15):
            col, row = n % 5, n // 5
            x, y = col * tw, row * th
            tile = src.crop((x + 2, y + 2, x + tw - 2, y + th - 2))
            tile = tile.resize((w, h), Image.Resampling.LANCZOS)
            x, y = col * (w + 4) + 2, row * (h + 4) + 2
            sheet.paste(tile, (x, y))
            for d in (1, 2):
                sheet.paste(tile.crop((0, 0, w, 1)), (x, y - d))
                sheet.paste(tile.crop((0, h - 1, w, h)), (x, y + h - 1 + d))
                sheet.paste(tile.crop((0, 0, 1, h)), (x - d, y))
                sheet.paste(tile.crop((w - 1, 0, w, h)), (x + w - 1 + d, y))
        save("can%d" % i, sheet)

    # Six rows of swallows, 25 poses each. Each 84x80 cell contains a
    # centred silhouette with a few pixels of space around it.
    sky = Image.new("RGBA", (25 * 84, 6 * 80))
    for row in range(6):
        src = art("birds/wings-%d.png" % (row + 1))
        tw, th = src.width // 5, src.height // 5
        for i in range(25):
            x, y = (i % 5) * tw, (i // 5) * th
            cell = Image.new("RGBA", (168, 160))
            cell.paste(src.crop((x, y, x + tw, y + th)), ((168 - tw) // 2, (160 - th) // 2))
            sky.paste(cell.resize((84, 80), Image.Resampling.LANCZOS), (i * 84, row * 80))
    save("sky", sky)
    for name, dst in (("sparrow-look", "sparrow"), ("flank", "flank"), ("pinion", "wing")):
        image = art("canopy/" + name + ".webp")
        save(dst, image.resize((image.width // 2, image.height // 2), Image.Resampling.LANCZOS))
    for name, dst in (("upstairs", "up"), ("downstairs", "down")):
        image = art("breeze/" + name + ".webp")
        save(dst, image.resize((image.width // 2, image.height // 2), Image.Resampling.LANCZOS))

    shadow = Image.new("RGBA", (96, 24))
    for y in range(shadow.height):
        for x in range(shadow.width):
            r = math.hypot((x - 47.5) / 47, (y - 11.5) / 11)
            shadow.putpixel((x, y), (27, 25, 12, round(110 * max(0, 1 - r*r)**2)))
    save("shadow", shadow)
    print("Grove:", count, "atlases,", byte_count, "bytes,", 4 * texels, "bytes of RGBA")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: python grove.py PATH_TO_living2/stage [PATH_TO_assets]")
    pack(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else Path(__file__).parent / "assets")
