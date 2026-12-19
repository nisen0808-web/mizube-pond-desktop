"""Inspect register-to-reference values, tile seams and important composition details."""
from pathlib import Path
import json
import cv2
import numpy as np
from PIL import Image, ImageDraw
from composite import ROOT, read, gray, resize


def sheet(im):
    sheet=Image.new("RGB",(1100,750),"#f2f1ec")
    pen=ImageDraw.Draw(sheet)
    areas=[
        ((5430,95,6530,345), (0,0), (1100,250), "Powerline and upper-right panel boundary"),
        ((2915,585,4035,895), (0,275), (525,155), "Left train and adjacent field"),
        ((4880,900,6290,1300), (545,275), (540,155), "Crossing and reflection"),
        ((800,1570,1690,2040), (0,465), (395,235), "Rabbit"),
        ((960,35,1570,375),(415,465),(300,235),"Squirrel"),
        ((5830,1710,6490,2110),(735,465),(355,235),"Turtle")
    ]
    for box,xy,wanted,title in areas:
        tile=im.crop(box); tile.thumbnail(wanted,Image.Resampling.LANCZOS)
        sheet.paste(tile,xy); pen.text((xy[0]+5,xy[1]+tile.height+5),title, fill="#202020")
    return sheet


def run():
    source=ROOT/"composite.png"
    im=Image.open(source)
    sheet(im).save(ROOT/"qa-subjects.jpg",quality=95)
    im.crop((5900,112,6500,274)).save(ROOT/"qa-wire-join.png")
    base=read(ROOT/"base.jpg")
    comp=read(source)
    ag, bg=gray(base),gray(comp)
    out={}
    for (key, y, axis) in [("horizontal-1090",1090,0),("vertical-1560",1560,1),
                            ("vertical-3020",3020,1),("vertical-5100",5100,1),("vertical-6270",6270,1)]:
        a=np.swapaxes(ag,0,axis); b=np.swapaxes(bg,0,axis)
        base_gradient=np.abs(a[y-30:y+30].astype(np.int16)-a[y-31:y+29].astype(np.int16)).mean(axis=1)
        composite_gradient=np.abs(b[y-30:y+30].astype(np.int16)-b[y-31:y+29].astype(np.int16)).mean(axis=1)
        out[key]=dict(peak_to_median=round(float(np.max(composite_gradient)/np.median(composite_gradient)),2),
                      base_peak_to_median=round(float(np.max(base_gradient)/np.median(base_gradient)),2))
    print(json.dumps(out,indent=2),flush=True)


if __name__=="__main__":
    run()
