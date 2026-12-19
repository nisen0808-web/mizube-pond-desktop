from pathlib import Path
import json
import os
import numpy as np
from PIL import Image, ImageChops, ImageStat
from export_panorama import ROOT, SOURCE, apply_edits, stream_encode, checked_decode, get_icc


folder = ROOT.parent.parent / 'outputs'
original = folder / 'Mizube_Daylight_61440x17280.jpg'
with Image.open(original) as previous:
    old_width,old_height = previous.size

width,height = old_width*7//10,old_height*7//10
assert (width,height) == (43008,12096) and width*9 == height*32
target = folder / f'Mizube_Daylight_{width}x{height}.jpg'
pending = ROOT / 'resize70.pending.jpg'
with Image.open(SOURCE) as master:
    profile = get_icc(master)
    art = master.convert('RGB')
assert apply_edits(art) == 4
report = stream_encode(art,pending,profile,target_size=(width,height))
art.close()
checks = checked_decode(pending,(width,height))

# Confirm the full frame and all edits still match the last delivered JPEG.
def proof(path):
    with Image.open(path) as im:
        im.draft('RGB',(1500,420))
        return im.resize((2048,576),Image.Resampling.LANCZOS)

base = proof(original)
new = proof(pending)
delta = ImageChops.difference(base,new)
areas = [(0,0,2048,576),(363,12,505,98),(371,425,502,539),
         (711,500,807,568),(1298,209,1630,245)]
errors = [max(ImageStat.Stat(delta.crop(area)).mean) for area in areas]
if max(errors)>5:
    raise ValueError(f'Frame/texture cross-check failed: {errors}')
os.replace(pending,target)
print(json.dumps({'file': str(target),'encode':report,'decode':checks,'compared':errors},indent=2))
