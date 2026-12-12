from pathlib import Path
import json,math
import cv2
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
root=Path(__file__).resolve().parent
out=root/'new'/'railpass'
out.mkdir(parents=True,exist_ok=True)
Image.MAX_IMAGE_PIXELS=None
master=Image.open(root.parent/'native.png')
train=Image.open(root.parent/'rail'/'train-sprite.png').convert('RGBA')
centres=[(235,531),(406,532),(986,531),(1153,531),(1496,530),(1681,529),(2329,529),(2526,528)]
sheet=Image.new('RGBA',(8*47,32*47))
for j,(cx,cy) in enumerate(centres):
    src=np.array(train.crop((cx-23,cy-23,cx+24,cy+24)))[:,:,:3]
    yy,xx=np.indices(src.shape[:2],dtype=np.float32)-23
    dist=(xx*xx+yy*yy)**.5
    alpha=np.clip((22-dist)/3,0,1)*np.clip((dist-7)/4,0,1)*np.clip((yy+7)/6,0,1)
    for k in range(32):
        a=np.arctan2(yy,xx)-2*math.pi*k/32
        grain=cv2.remap(src,np.float32(23+dist*np.cos(a)),np.float32(23+dist*np.abs(np.sin(a))),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
        art=Image.fromarray(np.dstack((np.uint8(.6*grain+.4*src),np.uint8(255*alpha))))
        sheet.paste(art,(j*47,k*47))
sheet.save(out/'gear.png')
box=(11452,1611,12136,1660)
roi=master.crop(box).convert('RGB'); pix=np.array(roi)
l,t,r,b=box
ed=[(11452,1633,1646),(11478,1633,1647),(11595,1634,1648),(11720,1632,1646),(11830,1632,1648),(11920,1633,1648),(12012,1636,1649),(12060,1636,1649),(12134,1638,1649)]
mask=Image.new('L',roi.size)
ImageDraw.Draw(mask).polygon([(x-l,y-t) for x,y,z in ed]+[(x-l,z-t) for x,y,z in reversed(ed)],fill=255)
mask=mask.filter(ImageFilter.GaussianBlur(.65));beam=roi.convert('RGBA');beam.putalpha(mask)
beam.paste(beam.crop((12000-l,0,12028-l,roi.height)),(12022-l,0));beam.save(out/'boom.png')
empty=pix.copy()
for x in range(roi.width):
    upper=int(np.interp(x+l,[e[0] for e in ed],[e[1] for e in ed]))-t-2
    lower=int(np.interp(x+l,[e[0] for e in ed],[e[2] for e in ed]))-t+2
    for y in range(upper,lower+1):
        f=(y-upper+1)/(lower-upper+2)
        empty[y,x]=(1-f)*pix[upper-1,x]+f*pix[lower+1,x]
clean=Image.fromarray(empty).convert('RGBA');clean.putalpha(mask.filter(ImageFilter.MaxFilter(5)));clean.save(out/'boom-clear.png')
pb=(11437,1621,11482,1670); pivot=master.crop(pb).convert('RGBA');pm=Image.new('L',pivot.size)
ImageDraw.Draw(pm).polygon([(0,0),(28,1),(40,8),(41,47),(0,48)],fill=255);pivot.putalpha(pm.filter(ImageFilter.GaussianBlur(.6)));pivot.save(out/'pivot.png')
lights=[]
for water,area in [(False,(11232,1240,11530,1485)),(True,(11255,2480,11500,2620))]:
    arr=np.array(master.crop(area).convert('RGB')).astype(float)
    if not water:
        R,G,B=arr.transpose(2,0,1)
        m=np.uint8(((R>1.55*G+20)&(R>1.3*B+20)&(R>120))*255)
        _,labels,stats,cens=cv2.connectedComponentsWithStats(m)
        items=[(area[0]+x,area[1]+y,29,28) for (x,y),s in zip(cens[1:],stats[1:]) if s[4]>100]
        assert len(items)==4,items
    else: items=[(11284,2559,24,77),(11444,2559,25,77)]
    for i,(cx,cy,rx,ry) in enumerate(items):
        l,t=int(cx-rx),int(cy-ry)
        arr=np.asarray(master.crop((l,t,l+2*rx+1,t+2*ry+1)).convert('RGB'),dtype=float)
        y,x=np.indices(arr.shape[:2]); dist=((x-rx)/rx)**2+((y-ry)/ry)**2
        if not water:
            alpha=np.clip((1-dist)*4,0,1); dim=arr*np.array([.235,.40,.52])+[8,5,2]
        else:
            alpha=np.clip((1-dist)*2.2,0,1)*np.clip((arr[:,:,0]-.72*arr[:,:,1]+5)/43,0,1)
            dim=.33*arr+.67*np.roll(arr,rx-1,axis=1);dim[:,:,0]*=.70
        name=('water' if water else 'lamp')+str(i)+'.png'
        Image.fromarray(np.dstack((np.uint8(np.clip(dim,0,255)),np.uint8(alpha*255)))).save(out/name)
        lights.append(dict(file='railpass/'+name,x=l,y=t,side=int(cx>11368)))
(out.parent/'rail-fixtures.js').write_text('window.RailFixtures='+json.dumps(dict(centres=centres,lamps=lights,arm=box,pivot=pb))+';',encoding='utf8')
print(lights)
