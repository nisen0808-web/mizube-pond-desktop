from pathlib import Path
from PIL import Image,ImageDraw
import numpy as np
import cv2
from scipy.ndimage import gaussian_filter1d, median_filter
import json
Q=Path(__file__).resolve().parent
assets=Q.parent/'assets'

def segment_groups(signal,minimum,gap=8):
    hot=np.where(signal)[0]
    if not len(hot):return []
    edges=np.where(np.diff(hot)>gap)[0]
    a=np.r_[0,edges+1];b=np.r_[edges,len(hot)-1]
    return [(int(hot[i]),int(hot[j]+1)) for i,j in zip(a,b) if hot[j]-hot[i]+1>=minimum]

def data(sheet):
    rgb=np.asarray(sheet.convert('RGB'))
    alpha=np.asarray(sheet.getchannel('A')) if 'A' in sheet.getbands() else np.full(rgb.shape[:2],255,'uint8')
    h,w=alpha.shape
    isnative=np.mean(alpha<16)>.13
    if isnative: rough=alpha
    else:
        edge=np.median(np.concatenate([rgb[:,:6].reshape(h*6,3),rgb[:,-6:].reshape(h*6,3)]),axis=0)
        rough=np.where(np.linalg.norm(rgb.astype('f')-edge[None,None,:],axis=2)>32,255,0).astype('uint8')
    counts=np.sum(rough>85,axis=1)
    groups=segment_groups(counts>w*.055,max(8,h//23),max(7,h//120))
    print(sheet.size,sheet.mode,'native alpha',isnative,'alpha quantiles',np.percentile(alpha,[0,20,55,90,100]),'rows',groups)
    # For imperfect generated transparency discard dust that is disconnected from the car.
    coords=[]
    for i,(y0,y1) in enumerate(groups):
        y0=max(0,y0-10);y1=min(h,y1+9)
        a=rough[y0:y1]
        n,labs,stats,cent=cv2.connectedComponentsWithStats((a>55).astype('uint8'))
        s=stats[1:];largest=1+np.argmax(s[:,4])
        xt,yt,wt,ht,area=stats[largest]
        if wt<w*.32:continue
        left,right=max(0,xt-3),min(w,xt+wt+3)
        top,bottom=max(0,y0+yt-3),min(h,y0+yt+ht+3)
        coords.append([int(v) for v in (left,top,right,bottom)])
    return coords,rough,isnative

if __name__=='__main__':
    stock=Image.open(assets/'stock.png').convert('RGBA')
    rows,mask,native=data(stock)
    h,w=mask.shape
    s=min(1300/w,1050/h)
    comp=Image.new('RGB',stock.size,(137,147,149))
    comp.paste(stock,mask=stock.getchannel('A'))
    c=comp.resize((round(w*s),round(h*s)),Image.Resampling.LANCZOS)
    canvas=Image.new('RGB',(c.width+40,c.height+26),(18,30,36))
    canvas.paste(c,(40,26));d=ImageDraw.Draw(canvas)
    step=100 if w<2300 else 200
    for x in range(0,w,step):
        px=round(x*s)+40;d.text((px,1),str(x),fill='white');d.line((px,14,px,26),fill='white')
    for y in range(0,h,step//2):
        py=round(y*s)+26;d.text((0,py-5),str(y),fill='white');d.line((28,py,40,py),fill='white')
    canvas.save(Q/'contact-grid.jpg',quality=96)
    for i,b in enumerate(rows):
        p=comp.crop(b);p.thumbnail((1600,400),Image.Resampling.LANCZOS);p.save(Q/f'row-{i}.jpg',quality=96)
    print('car bounds',rows)
    (Q/'detected.json').write_text(json.dumps({'rows':rows,'native_alpha':bool(native)}))
