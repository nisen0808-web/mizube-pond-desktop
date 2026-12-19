from pathlib import Path
from PIL import Image, ImageChops, ImageStat
import json

root = Path(__file__).resolve().parent
pairs = [("spring", "autumn"), ("spring", "winter"), ("spring", "storm")]
out = {}
for a,b in pairs:
    first, second = root / (a+".png"), root / (b+".png")
    if not first.exists() or not second.exists(): continue
    image = Image.open(first).convert("RGB")
    alt = Image.open(second).convert("RGB")
    assert image.size==alt.size
    w,h=image.size
    # Exclude UI at screen corners. The wide scene's center, upper bank and left bank remain.
    regions={"scene":(int(w*.09),int(h*.10),int(w*.80),int(h*.88)),
             "upper_bank":(int(w*.12),int(h*.04),int(w*.67),int(h*.22)),
             "water":(int(w*.34),int(h*.40),int(w*.64),int(h*.65))}
    for tag, box in regions.items():
        old, new = image.crop(box), alt.crop(box)
        diff=ImageChops.difference(old,new)
        mean=ImageStat.Stat(diff).mean
        out[f"{a}-{b}-{tag}"]={
            "abs_mean_rgb_255":[round(v,2) for v in mean],
            "mean_rgb_a":[round(v,2) for v in ImageStat.Stat(old).mean],
            "mean_rgb_b":[round(v,2) for v in ImageStat.Stat(new).mean],
        }
print(json.dumps(out,indent=2))
