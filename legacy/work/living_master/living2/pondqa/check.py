from pathlib import Path
import json
import numpy as np
from PIL import Image,ImageDraw
p=Path(__file__).parent
mask=np.zeros((270,960),dtype=bool)
mask[120:]=np.array(Image.open(p.parent/'new/pond/shore.png').getchannel('A').resize((960,150),Image.Resampling.LANCZOS))>220
res={}
for k in ('gpu','2d'):
    a=np.asarray(Image.open(p/f'{k}-960-0.jpg'),dtype='float32')
    r={}
    for t in (1,2,4,8,31.99,32):
        b=np.asarray(Image.open(p/f'{k}-960-{t}.jpg'),dtype='float32')
        d=np.abs(b-a).max(2)
        r[str(t)]={'water_mean':round(float(d[mask].mean()),2),'water_5_pct':round(float((d[mask]>=5).mean()*100),2),'water_10_pct':round(float((d[mask]>=10).mean()*100),2),'sky_land_max':int(d[:116].max())}
    c0=np.asarray(Image.open(p/f'{k}-device-crop-0.png').convert('RGB'),dtype='float32')
    c2=np.asarray(Image.open(p/f'{k}-device-crop-2.png').convert('RGB'),dtype='float32')
    diff=np.abs(c2-c0).max(2)
    r['device_crop_2s_change_pct']=round(float((diff>=8).mean()*100),2)
    r['same_loop_bytes']=(p/f'{k}-960-0.jpg').read_bytes()==(p/f'{k}-960-32.jpg').read_bytes()
    res[k]=r
print(json.dumps(res))
(p/'metrics.json').write_text(json.dumps(res,indent=2))
sheet=Image.new('RGB',(960,562),(30,34,37))
for i,t in enumerate([0,2]):
    sheet.paste(Image.open(p/f'gpu-960-{t}.jpg'),(0,i*281+11))
    ImageDraw.Draw(sheet).text((3,i*281-1),f'{t} s',fill='white')
sheet.save(p/'water-overview.jpg',quality=91)
display=Image.new('RGB',(600,330),(30,34,37))
for i,t in enumerate([0,2]):
    src=Image.open(p/f'gpu-device-crop-{t}.png')
    display.paste(src.crop((70,70,670,223)),(0,165*i+12))
    ImageDraw.Draw(display).text((3,165*i-1),f'{t} s - display pixels',fill='white')
display.save(p/'detail-check.jpg',quality=95)
frames=[Image.open(f).convert('RGB') for f in sorted((p/'frames').glob('f*.jpg'))]
frames[0].save(p/'water-3sec.webp',save_all=True,append_images=frames[1:],duration=71,loop=0,quality=84,method=2)
