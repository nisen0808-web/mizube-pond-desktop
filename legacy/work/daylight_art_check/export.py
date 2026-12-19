from pathlib import Path
from PIL import Image,ImageChops
import json
Image.MAX_IMAGE_PIXELS=None
r=Path.cwd(); b=Image.open(r/'outputs/Mizube_Railside_15360x4320.png');target=Image.open(r/'outputs/Mizube_Daylight_Livery_23040x6480.png');print('dimensions',target.size,'profile',len(target.info.get('icc_profile',b'')))
items=[]
for g in ('train','house','birds','reflection'):
 d=r/'work/daylight_details'/g
 for q in json.loads((d/'manifest.json').read_text(encoding='utf-8-sig')):
  def p(n):return next(a for a in (d/n,r/n) if a.exists())
  items.append((q['box'],p(q['image']),p(q['mask'])))
for n,box in [('paint',(7000,1390,7650,1620)),('wing',(8450,150,8700,400)),('home',(13240,1250,13690,1660)),('room reflection',(13260,2240,13710,2610)),('track right edge',(15100,1630,15360,1760))]:
 crop=b.crop(box).convert('RGB')
 for (l,t,rr,bb),c,m in items:
  if l<box[2] and rr>box[0] and t<box[3] and bb>box[1]:crop.paste(Image.open(c).convert('RGB'),(l-box[0],t-box[1]),Image.open(m).convert('L'))
 w,h=crop.size;ex=crop.resize((w*3//2,h*3//2),Image.Resampling.LANCZOS);br=target.crop(tuple(v*3//2 for v in box)); dd=ImageChops.difference(ex,br).crop((6,6,br.width-6,br.height-6)); print(n,dd.getbbox(),dd.getextrema())
