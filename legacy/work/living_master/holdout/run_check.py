from pathlib import Path
import json
from PIL import Image,ImageChops
D=Path('work/living_master/holdout'); F=D.parent; native=Image.open(F/'native.png').convert('RGB'); cfg=json.loads((D/'manifest.json').read_text()); train=Image.open(F/'rail/train-sprite.png').convert('RGBA');rw=Image.open(F/'rail/trainReflection-sprite.png').convert('RGBA')
print('train',train.size,'ref',rw.size)
for label,n,box,p0,p1 in [('left',-6870,(0,1100,3150,2770),(6725,1110),(6810,2198)),('bush',-2450,(4350,1120,6180,1715),(6725,1110),(6810,2198)),('cross',4050,(10760,1110,12418,1730),(6725,1110),(6810,2198)),('crosswater',4050,(10760,2200,12418,2745),(6725,1110),(6810,2198)),('home',7750,(14420,1120,15360,1730),(6725,1110),(6810,2198)),('polewater',7520,(14400,2220,15000,2740),(6725,1110),(6810,2198))]:
 bg=native.crop(box)
 for name,actor,pos in [('train',train,p0),('trainReflection',rw,p1)]:
  p=(pos[0]+n,pos[1]+round((1 if name=='train' else -1)*n*.00125)); al=actor.getchannel('A');
  for obj in cfg:
   if obj['target']!=name:continue
   l,t,r,b=obj['box'];m=Image.open(D/obj['mask']);cover=Image.new('L',al.size);cover.paste(m,(l-p[0],t-p[1]));al=ImageChops.multiply(al,ImageChops.invert(cover))
  bg.paste(actor.convert('RGB'),(p[0]-box[0],p[1]-box[1]),al)
 bg.thumbnail((1300,650),Image.Resampling.LANCZOS);bg.save(D/('run-'+label+'.jpg'),quality=94)
