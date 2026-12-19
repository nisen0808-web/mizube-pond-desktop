"""Inspect the actual right approach revision in full-master coordinates."""
import json
from pathlib import Path
from statistics import median
from PIL import Image, ImageDraw, ImageStat

ROOT=Path(__file__).resolve().parent.parent
P=ROOT/"check"
im=Image.open(ROOT/"current.png").crop((11200,1400,15360,1880)).convert("RGB")
for obj in json.loads((ROOT/"rail/manifest.json").read_text(encoding="utf-8-sig")):
    p=ROOT/"rail"
    def locate(n):
        return next(path for path in [p/n,ROOT/n,ROOT.parent.parent/n] if path.is_file())
    x0,y0,x1,y1=obj["box"]
    patch=Image.open(locate(obj["image"])).convert("RGB")
    alpha=Image.open(locate(obj["mask"])).convert("L")
    im.paste(patch,(x0-11200,y0-1400),alpha)
def local(box):return (box[0]-11200,box[1]-1400,box[2]-11200,box[3]-1400)
def crop(name,box,scale):
    img=im.crop(local(box))
    img=img.resize((round(img.width*scale), round(img.height*scale)),Image.Resampling.LANCZOS)
    img.save(P/f"new-{name}.jpg",quality=96)
crop("full",(11200,1440,15360,1850),.43)
crop("entry",(11400,1580,12600,1795),1)
crop("door",(12400,1510,13900,1820),.9)
crop("exit",(13900,1480,15360,1820),.9)
crop("last",(14900,1560,15360,1810),1.2)
print("Projected rail intensity profiles from non-pole regions, with source x/y positions.")
for x in (11560,12485,12685,12985,13285,13685,14085,14385,14785,15085,15285):
    far=round(1675.7+.0012*(x-10300))
    # A strong drop immediately beneath a warm rim locates the actual rail surface.
    lum=[]
    for y in range(far-8,far+40):
        vals=ImageStat.Stat(im.crop(local((x-12,y,x+13,y+1)))).median
        lum.append(.299*vals[0]+.587*vals[1]+.114*vals[2])
    resp=[lum[i]-lum[i+3] for i in range(len(lum)-3)]
    ya=max(range(0,16),key=resp.__getitem__)
    yb=max(range(17,38),key=resp.__getitem__)
    print(x,round(resp[ya]),round(resp[yb]),"crests",ya+far-8,yb+far-8)
