"""Composite three signed displacements against the approved scene and real holdouts."""
from pathlib import Path
import json
from PIL import Image,ImageDraw
D=Path(__file__).resolve().parent
cfg=json.loads((D/'manifest.json').read_text())['subjects']
hc=json.loads((D.parent/'holdout/manifest.json').read_text())
master=Image.open(D.parent/'native.png')
band=master.crop((0,1030,15360,2780)).convert('RGB')
for q in cfg:
    x,y,_,_=q['box']
    band.paste(Image.open(D/q['clean']),(x,y-1030),Image.open(D/q['cleanMask']))
stacked=Image.new('RGB',(1620,3*378))
for i,(shift,view) in enumerate([(-5600,(0,1050,4720,2770)),(3450,(10250,1050,14535,2770)),(5100,(11550,1050,15360,2770))]):
    scene=band.copy()
    for q in cfg:
        top=q['box'][1]-1030; sx=shift+q['box'][0]
        dy=round(shift*.00125)*(1 if q['id']=='train' else -1)
        sp=Image.open(D/q['sprite']).convert('RGBA')
        scene.paste(sp,(sx,top+dy),sp)
        for o in hc:
            if o['target']!=q['id']:continue
            a,b,c,d=o['box']
            if c<=sx or a>=sx+sp.width:continue
            mask=Image.open(D.parent/'holdout'/o['mask'])
            hold=(a,b-1030,c,d-1030);scene.paste(band.crop(hold),hold[:2],mask)
    full=scene.resize((1920,219),Image.Resampling.LANCZOS);full.save(D/f'displacement-{int(shift)}.jpg',quality=95)
    l,t,r,b=view;crop=scene.crop((l,t-1030,r,b-1030))
    for m,(y0,y1) in enumerate(((1100,1720),(2210,2730))):
        close=scene.crop((l,y0-1030,r,y1-1030));close.thumbnail((1620,187),Image.Resampling.LANCZOS)
        stacked.paste(close,(0,i*378+m*189))
stacked.save(D/'signed-route-review.jpg',quality=96)
