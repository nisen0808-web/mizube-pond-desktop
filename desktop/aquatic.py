"""Prepare registered swimmer layers from the original Mizube painting.

Usage: python aquatic.py /path/to/living_master
This is a build step only. The desktop application loads the resulting textures.
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops


def smooth(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3.0 - 2.0 * x)


def rgba(rgb, alpha):
    pixels = np.empty((*alpha.shape, 4), dtype=np.uint8)
    pixels[..., :3] = np.clip(np.rint(rgb), 0, 255)
    pixels[..., 3] = np.clip(np.rint(255 * alpha), 0, 255)
    return Image.fromarray(pixels)


def koi_atlas(source, hinge, axis_slope, n):
    # Frame zero retains the original body. The moving part starts at the thin
    # peduncle. Only the final ~25% is ever resampled, including the caudal fin.
    width, height = source.width // 8, source.height // 4
    w, h = (width + 13) // 2, (height + 13) // 2
    body = Image.new("RGBA", (2*w, 2*h))
    dx = w - width // 2
    dy = h - height // 2
    body.paste(source.crop((0, 0, width, height)), (dx, dy))
    pixels = np.asarray(body, dtype=np.float32)
    ox, oy = hinge[0] + dx, hinge[1] + dy
    # Restrict all calculations to the caudal patch.
    left = ox - 64
    py, px = np.mgrid[:2*h, left:2*w].astype(np.float32)
    x, y = px - ox, py - oy
    longitudinal = (x + y * axis_slope) / np.hypot(1, axis_slope)
    lateral = (y - x * axis_slope) / np.hypot(1, axis_slope)
    blend = smooth((longitudinal + 4) / 31) * (1 - smooth((abs(lateral) - 64) / 15))
    c = pixels.copy()
    c[..., :3] *= c[..., 3:4] / 255
    pages = Image.new("RGBA", (7*w, 7*h))
    for i in range(49):
        # A rigid hinge with a small smooth root transition. Map the output into
        # the original fin, with premultiplied bilinear sampling at the edges.
        angle = (0.243 if n == 0 else 0.231) * ((i-24)/24) * blend
        cs, sn = np.cos(angle), np.sin(angle)
        u = np.clip(ox + x*cs + y*sn, 0, 2*w-1.01)
        v = np.clip(oy + y*cs - x*sn, 0, 2*h-1.01)
        ix, iy = u.astype(np.int32), v.astype(np.int32)
        fx, fy = (u-ix)[..., None], (v-iy)[..., None]
        top = c[iy, ix] * (1-fx) + c[iy, ix+1] * fx
        low = c[iy+1, ix] * (1-fx) + c[iy+1, ix+1] * fx
        remapped = top*(1-fy) + low*fy
        remapped[..., :3] *= 255 / np.maximum(remapped[..., 3:4], 1)
        pose = pixels.copy()
        pose[:, left:] = remapped
        im = Image.fromarray(np.clip(np.rint(pose), 0, 255).astype(np.uint8))
        l, t, r, b = im.getbbox()
        assert l >= 6 and t >= 6 and r <= 2*w-6 and b <= 2*h-6, (i, l, t, r, b, im.size)
        im = im.resize((w, h), Image.Resampling.LANCZOS)
        pages.paste(im, (w*(i % 7), h*(i // 7)))
    return pages


def rings():
    # Interrupted specular arcs around the bow, with a slim darker trough on
    # the lower edge. Four different sectors avoid concentric repeated outlines.
    py, px = np.mgrid[0:128, 0:800] + 0.5
    x, y = (px - 400)/374, (py - 64)/53
    angle = np.arctan2(y, x)
    distance = np.hypot(x, y)
    pages = Image.new("RGBA", (800, 512))
    for i in range(4):
        a = angle + i * 1.35
        ridge = distance - 1 + 0.009 * np.sin(8*a) + 0.006*np.sin(17*a + 0.5)
        band = np.exp(-((ridge / 0.024)**2))
        dims = np.exp(-(((ridge - 0.036) / 0.036)**2))
        gain = 0.24 + 0.76*smooth(0.60 + 0.43*np.sin(5*a) + 0.49*np.sin(11*a+1))
        strength = band + 0.64 * dims
        tint = (band / np.maximum(strength, 0.0001))[..., None]
        rgb = [15, 100, 145] + np.array([184, 139, 107]) * tint
        pages.paste(rgba(rgb, 0.93 * gain * strength), (0, i * 128))
    return pages


def build(root, out):
    stage = root / "living2" / "stage"
    out.mkdir(exist_ok=True, parents=True)
    for i, (hinge, slope) in enumerate([((345, 113), -0.322), ((329, 105), -0.319)]):
        image = Image.open(stage / "fish" / ("koi-%s.png" % i)).convert("RGBA")
        sheet = koi_atlas(image, hinge, slope, i)
        sheet.save(out / ("akoi%s.png" % i), compress_level=4)
        print("koi", i, "frame", sheet.width//7, sheet.height//7)
        shade = Image.open(stage / "fish" / ("shade-%s.png" % i))
        shade.save(out / ("ashade%s.png" % i))
    layers = "fore rfront rhead rhind rshell rtail reflection wfront whead whind wshell"
    for name in layers.split():
        im = Image.open(stage / "turtles" / (name+".png")).convert("RGBA")
        if name == "fore":
            # The original hue-keyed mask has openings in the dark leaves.
            # Keep the tortoise behind those leaves and behind the near bank
            # while it first comes up from the stream.
            cover = Image.new("L", im.size)
            draw = ImageDraw.Draw(cover)
            draw.polygon([(0,0), (393,0), (397,145), (412,174), (430,215),
                          (398,238), (388,271), (398,306), (390,326), (0,365)], fill=255)
            draw.polygon([(360,406), (549,384), (597,392), (628,401), (637,520),
                          (350,520)], fill=255)
            im.putalpha(ImageChops.lighter(im.getchannel("A"),
                                          cover.filter(ImageFilter.GaussianBlur(2.0))))
        im.save(out / ("a"+name+".png"))
    rings().save(out / "arings.png")
    yy, xx = np.mgrid[:64, :256] + 0.5
    strength = smooth(1 - ((xx-128)/121)**2 - ((yy-32)/30)**2)
    rgba([20, 33, 26], strength * 0.71).save(out / "acontact.png")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="original living_master directory")
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parent / "assets")
    args = parser.parse_args()
    build(args.root, args.out)
