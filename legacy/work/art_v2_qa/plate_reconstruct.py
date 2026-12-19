"""Render source-preserving mural output and a side-by-side crop for local QA."""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

root=Path(__file__).resolve().parents[2]
art=root/'art_v2'/'plate.jpg'
out=Path(__file__).resolve().parent
size=(7680,2160)
R=Image.Resampling
src=Image.open(art).convert('RGB')
base=src.resize(size,R.LANCZOS)
rgb=np.asarray(src).astype(np.float32)
back=np.asarray(base.resize(src.size,R.LANCZOS)).astype(np.float32)
err=.62*(rgb-back)
# Source residual only. The signed correction is neutral in flat water and sky.
corrections=[Image.fromarray(np.ascontiguousarray(err[:,:,i])).resize(size,R.BICUBIC) for i in range(3)]
full=Image.new('RGB',size)
for y in range(0,size[1],180):
    b=min(y+180,size[1]); y0=max(0,y-12);y1=min(size[1],b+12)
    bounds=(0,y0,size[0],y1)
    raw=np.asarray(base.crop(bounds),dtype=np.float32)
    source_corr=np.stack([np.asarray(c.crop(bounds)) for c in corrections],axis=-1)
    raw+=np.clip(source_corr,-3.0,3.0)
    lum=raw[:,:,0]*.2126+raw[:,:,1]*.7152+raw[:,:,2]*.0722
    guide=ndi.gaussian_filter(lum,.92,mode='nearest')
    gy,gx=np.gradient(guide);sg=np.hypot(gx,gy)
    # Sharpen only continuous edges in their local normal direction.
    # The structure tensor suppresses omnidirectional texture and sky grain.
    xx=ndi.gaussian_filter(gx*gx,2.0); yy=ndi.gaussian_filter(gy*gy,2.0);xy=ndi.gaussian_filter(gx*gy,2.0)
    coherence=np.hypot(xx-yy,2*xy)/(xx+yy+3.0)
    nx=gx/(sg+.0001); ny=gy/(sg+.0001)
    dyy,dyx=np.gradient(gy);dxy,dxx=np.gradient(gx)
    dnn=nx*nx*dxx+ny*ny*dyy+nx*ny*(dxy+dyx)
    edge=np.clip((sg-.62)/6.5,0,1)*coherence
    delta=np.clip(-2.1*dnn,-3.2,3.2)*edge
    # Preserve local extrema (no bright lines ringing dark outlines).
    local_lo=ndi.minimum_filter(lum,size=3,mode='nearest');local_hi=ndi.maximum_filter(lum,size=3,mode='nearest')
    delta=np.clip(lum+delta,local_lo,local_hi)-lum
    tile=np.clip(raw+delta[:,:,None]+.5,0,255).astype(np.uint8)[y-y0:b-y0]
    full.paste(Image.fromarray(tile),(0,y))
full.save(out/'plate8k.webp',lossless=True,method=2)
# Matched 1:1 source-detail crops; no transfer sharpening in this comparison.
areas=[(.16,.10),(.56,.39),(.84,.44),(.34,.73)]
preview=Image.new('RGB',(960,520))
for i,(cx,cy) in enumerate(areas):
    lx=round(size[0]*cx)-120;ty=round(size[1]*cy)-130;box=(lx,ty,lx+240,ty+260)
    preview.paste(base.crop(box),(i*240,0))
    preview.paste(full.crop(box),(i*240,260))
preview.save(out/'plate8k-comparison.png')
rec=np.asarray(full.resize(src.size,R.LANCZOS)).astype(np.float32)
metrics={'source':src.size,'target':size,'output_bytes':(out/'plate8k.webp').stat().st_size,
         'rms_source_roundtrip_lanczos':float(np.mean((rgb-back)**2)**.5),
         'rms_source_roundtrip_reconstructed':float(np.mean((rgb-rec)**2)**.5)}
print(json.dumps(metrics),flush=True)

