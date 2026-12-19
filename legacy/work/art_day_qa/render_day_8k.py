"""Reuse the tested reconstruction body for either corrected daylight master."""
import sys
from pathlib import Path
from PIL import Image
import numpy as np
from scipy import ndimage as ndi
root=Path(__file__).resolve().parents[2]
folder=Path(__file__).resolve().parent
kind=sys.argv[1]
assert kind in ('keyframe','backplate')
art=folder/(kind+'-day.png')
size=(7680,2160)
R=Image.Resampling
method=(root/'work/art_v2_qa/plate_reconstruct.py').read_text(encoding='utf-8')
start=method.index("src=Image.open(art)")
end=method.index("full.save(out/")
exec(compile(method[start:end],str(root/'work/art_v2_qa/plate_reconstruct.py'),'exec'))
dest=root/('outputs/Mizube_Daylight_Artwork_7680x2160.jpg' if kind=='keyframe' else 'art_day/plate-detail.jpg')
dest.parent.mkdir(parents=True,exist_ok=True)
quality=97 if kind=='keyframe' else 94
full.save(dest,quality=quality,subsampling=0,optimize=True)
original=np.asarray(src).astype(np.float32)
before=np.asarray(base.resize(src.size,R.LANCZOS)).astype(np.float32)
after=np.asarray(full.resize(src.size,R.LANCZOS)).astype(np.float32)
if kind=='keyframe':
    full.resize((1920,540),R.LANCZOS).save(folder/'keyframe-preview.jpg',quality=95,subsampling=0,optimize=True)
print(kind,src.size,full.size,dest,dest.stat().st_size,round(float(np.mean((before-original)**2)**.5),3),round(float(np.mean((after-original)**2)**.5),3),flush=True)

