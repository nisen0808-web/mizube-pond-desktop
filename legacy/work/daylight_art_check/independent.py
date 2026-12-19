from PIL import Image,ImageChops
from pathlib import Path
import numpy as np,json
root=Path.cwd(); main=root/'work/daylight_details'; dest=root/'work/daylight_art_check';Image.MAX_IMAGE_PIXELS=None
old=Image.open(root/'outputs/Mizube_Railside_15360x4320.png').convert('RGB');new=old.copy()
for group in ('train','house','birds','reflection'):
 p=main/group/'manifest.json'
 if not p.exists():continue
 e=json.loads(p.read_text(encoding='utf-8-sig')); print(group,len(e))
 def get(n): return next(v for v in (p.parent/n,main/n,root/n) if v.is_file())
 for a in e:
  b=a['box']; art=Image.open(get(a['image'])).convert('RGB');m=Image.open(get(a['mask'])).convert('L'); assert art.size==m.size==(b[2]-b[0],b[3]-b[1]); print(' ',b,m.getbbox());new.paste(art,b[:2],m)
views=[('overview',(0,0,15360,4320),.10),('rolling',(6750,1140,9750,1705),.39),('house',(12220,445,15020,1708),.36),('sky',(4200,0,14450,1190),.13),('train-water',(6600,2030,9800,2810),.39),('house-water',(12230,2050,15000,3260),.34)]
for n,box,k in views:
 a=old.crop(box);b=new.crop(box);dw,dh=round(a.width*k),round(a.height*k);f=Image.new('RGB',(dw,dh*2+4),'black');f.paste(a.resize((dw,dh),Image.Resampling.LANCZOS));f.paste(b.resize((dw,dh),Image.Resampling.LANCZOS),(0,dh+4));f.save(dest/(n+'.jpg'),quality=95)
for title,box in [('wheel-contact',(6760,1666,9664,1692)),('crossing',(9650,1670,12140,1707)),('second-corridor',(12366,1675,15360,1708)),('underframe',(6840,1597,9590,1665)),('reflection-left',(6640,2090,9840,2810))]:
 d=np.array(ImageChops.difference(old.crop(box),new.crop(box))).max(2);print(title,'over12',np.sum(d>12),'of',d.size,'max',d.max())
