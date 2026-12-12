from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageFilter
D=Path('work/daylight_details/birds')
base=Image.open('outputs/Mizube_Railside_15360x4320.png').convert('RGB')
sheet=Image.open(D/'avian.png').convert('RGBA')
# Six poses were separately painted on the same native sheet. The wings are never cloned.
cells=[(0,0,512,510),(530,0,1012,510),(1025,0,1536,510),(0,515,522,1024),(540,520,1010,1010),(1040,520,1536,1024)]
arrangement=[(8242,422,112,.09),(8563,262,136,.07),(9092,360,83,.15),(9284,188,92,.13),(8663,518,39,.27),(8877,478,51,.23)]
patches=[]
for i,(box,(x,y,length,haze)) in enumerate(zip(cells,arrangement)):
    a=sheet.crop(box)
    alpha=np.array(a.getchannel('A'));alpha[alpha<12]=0
    a.putalpha(Image.fromarray(alpha)); a=a.crop(a.getchannel('A').getbbox())
    dims=tuple(round(n*length/max(a.size)) for n in a.size)
    a=a.resize(dims,Image.Resampling.LANCZOS)
    left,top=x-a.width//2,y-a.height//2
    coords=left,top,left+a.width,top+a.height
    bg=np.asarray(base.crop(coords),dtype=np.float32)
    art=np.asarray(a.convert('RGB'),dtype=np.float32)
    # A hint of the actual surrounding sky softens the paler plume edges with distance.
    # Retain warmer lit undersides, deep blue dorsal feathers and fine taper at the wingtips.
    art=art*(1-haze)+bg*haze
    im=Image.fromarray(np.rint(art).astype(np.uint8))
    mask=a.getchannel('A').point(lambda p: 0 if p<3 else round(p*.98))
    im.save(D/f'swallow-{i+1}.png');mask.save(D/f'swallow-{i+1}-alpha.png')
    patches.append(dict(image=(D/f'swallow-{i+1}.png').as_posix(),mask=(D/f'swallow-{i+1}-alpha.png').as_posix(),box=coords))
    base.paste(im,(left,top),mask)
(D/'manifest.json').write_text(json.dumps(patches,indent=2))
base.resize((1920,540),Image.Resampling.LANCZOS).save(D/'overview.jpg',quality=96)
ctx=base.crop((7600,0,9860,790));ctx.resize((1176,411),Image.Resampling.LANCZOS).save(D/'flight-preview.jpg',quality=96)
base.crop((8090,100,9340,620)).save(D/'flight-100pct.jpg',quality=97)
print(patches)

