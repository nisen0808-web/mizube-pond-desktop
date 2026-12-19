"""Derive wind-crest shapes from actual brush marks in the approved water."""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

QA=Path(__file__).resolve().parent
DEST=QA.parent/"new"/"pond"
src=QA.parents[1]/"native.png"
im=np.array(Image.open(src).convert("RGB").resize((3072,864),Image.Resampling.LANCZOS))
lum=cv2.cvtColor(im,cv2.COLOR_RGB2GRAY).astype(np.float32)
def blur(a,x,y):return cv2.GaussianBlur(a,(0,0),x,sigmaY=y)
s=blur(lum,1,.6)-blur(lum,1.4,5.4)
yy,xx=np.mgrid[:864,:3072]
zone=(xx>1150)&(xx<2710)&(yy>530)&(yy<745)
zone &= ~((xx>2200)&(xx<2560)&(yy>678))
zone &= ~((xx>1650)&(xx<2000)&(yy>724))
zone &= ~((xx>2460)&(yy<652))
cl=cv2.morphologyEx(((s>5.1)&zone).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((1,5),np.uint8))
n,lab,stats,centres=cv2.connectedComponentsWithStats(cl)
rng=np.random.default_rng(882)
cs=[]
for i in range(1,n):
 x,y,w,h,area=stats[i]
 if 16<=w<=155 and 2<=h<=20 and w/h>=3.4 and area>=21:
  vals=s[y:y+h,x:x+w][lab[y:y+h,x:x+w]==i]
  cs.append((i,x,y,w,h,float(np.percentile(vals,82))))
rng.shuffle(cs)
selected=[]
for c in sorted(cs,key=lambda c:abs(c[-1]-15)+rng.uniform(0,16)):
 if all((c[1]-p[1])**2+(c[2]-p[2])**2>17**2 for p in selected):selected.append(c)
 if len(selected)==48:break
assert len(selected)>=12,len(selected)
selected=(selected*4)[:48]
atlas=Image.new("RGBA",(1152,216))
for j,(i,x,y,w,h,contrast) in enumerate(selected):
 reg=s[y-6:y+h+8,x-6:x+w+6]
 origin=(lab[y-6:y+h+8,x-6:x+w+6]==i).astype(np.float32)
 near=blur(cv2.dilate(origin,np.ones((8,9),np.uint8)),1.8,1.45)
 pos=np.clip(reg/max(8,contrast)/1.33,0,1)*near
 neg=np.clip(-reg/max(8,contrast)/1.45,0,1)*near
 under=cv2.warpAffine(blur(pos,1.3,1.1),np.float32([[1,0,1],[0,1,2.6]]),(reg.shape[1],reg.shape[0]))
 neg=np.maximum(.73*neg,.64*under)*(1-pos)
 ratio=pos/np.maximum(.0001,pos+neg)
 shade=np.float32([11,77,111])+rng.uniform(-4,4,3)
 sky=np.float32([169,222,227])+rng.uniform(-6,6,3)
 pix=np.zeros((*reg.shape,4),np.uint8)
 pix[:,:,:3]=np.uint8(shade*(1-ratio[:,:,None])+sky*ratio[:,:,None]);pix[:,:,3]=np.uint8(np.maximum(neg,pos)*248)
 part=Image.fromarray(pix)
 part=part.crop(part.getchannel("A").getbbox()).resize((135,27),Image.Resampling.LANCZOS)
 atlas.paste(part,((j%8)*144+4,(j//8)*36+4))
atlas.save(DEST/"brushwater.png",optimize=True)
vis=Image.new("RGBA",atlas.size,(35,137,175,255))
Image.alpha_composite(vis,atlas).convert("RGB").save(QA/"native-wave-brushes.jpg",quality=93)
print(len(cs),len(selected),(DEST/"brushwater.png").stat().st_size)
