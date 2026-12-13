from pathlib import Path
import sys,json
import numpy as np
from PIL import Image
D=Path(sys.argv[1]); S=D/'living2/stage'; dest=Path(__file__).resolve().parent/'assets';dest.mkdir(exist_ok=True)
Image.MAX_IMAGE_PIXELS=None
def im(p):return Image.open(p).convert('RGBA')
def put(a,name,scale=.5):
 if scale!=1:a=a.resize(tuple(round(n*scale) for n in a.size),Image.Resampling.LANCZOS)
 a.save(dest/(name+'.png'),compress_level=3)
 print(name,a.size,flush=True)
def metadata(name):return json.loads((S/name).read_text('utf8').split('=',1)[1].strip(';\r\n '))
base=im(D/'native.png')
def patch(p,x,y):base.alpha_composite(im(S/p),(x,y))
layers=metadata('rail-data.js')
for l in layers:patch(l['clear'],*l['box'][:2])
for i,(x,y) in enumerate([(8184,354),(8483,187),(9039,323),(9226,133),(8632,497),(8843,441)]):patch('birds/clear-%d.png'%(i+1),x,y)
for p,x,y in [('mammals/squirrel/branch.webp',3014,227),('canopy/perch.webp',1020,2400),('mammals/rabbit/grass.png',2856,3298),('fish/water-0.png',8220,3620),('fish/water-1.png',9260,3700),('fish/sand-0.png',8420,3940),('fish/sand-1.png',9320,4050),('turtles/pond.png',11013,3398),('turtles/stone.png',5278,3982),('railpass/boom-clear.png',11452,1611)]:patch(p,x,y)
plate=base.convert('RGB').resize((7680,2160),Image.Resampling.LANCZOS); del base
put(plate,'plate',1)
plate.resize((1920,540),Image.Resampling.LANCZOS).save(dest.parent/'qa/clean.jpg',quality=96)
# R = moving pond, G = blocked rail, B = blocked reflection. All artwork remains registered.
pond=Image.new('L',plate.size);pond.paste(im(S/'pond/shore.png').getchannel('A').resize((7680,1195),Image.Resampling.BILINEAR),(0,965))
blocks=[]
for layer in layers:
 matte=Image.new('L',(15360,4320))
 for occ in layer['occlusion']:
  tile=im(S/occ['file']).getchannel('A');matte.paste(tile,tuple(occ['box'][:2]))
 blocks.append(matte.resize(plate.size,Image.Resampling.LANCZOS))
put(Image.merge("RGB",(pond,*blocks)),'matte',1)
for i,s in enumerate(['blue-right','vermilion-left','express-blue','express-red']):
 p=D/('concept3/trains' if i<2 else 'concept4/assets')
 for j in range(2):
  suf=(['-four','-reflection'] if i<2 else ['','-water'])[j]
  put(im(p/(s+suf+'.png')),('mirror' if j else 'train')+str(i))
for name in ['boom','pivot','lamp0','lamp1','lamp2','lamp3','water0','water1']:put(im(S/'railpass'/(name+'.png')),'rail'+name,1)
# A scaled icon drawn from the same lead car and the summer mountains.
icon=plate.crop((4360,186,5340,1166)).convert('RGBA')
train=im(D/'concept3/trains/blue-right-four.png').crop((4140,5,5468,591))
icon.alpha_composite(train.resize((1000,441),Image.Resampling.LANCZOS),(-92,339))
from PIL import ImageDraw
alpha=Image.new('L',icon.size);ImageDraw.Draw(alpha).rounded_rectangle((30,30,950,950),radius=219,fill=255)
icon.putalpha(alpha);icon.save(dest.parent/'mizube.ico',sizes=[(n,n) for n in [16,24,32,48,64,128,256]])
