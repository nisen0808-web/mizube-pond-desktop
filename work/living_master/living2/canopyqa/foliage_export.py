from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import numpy as np
import cv2
from PIL import Image
root=Path(__file__).resolve().parent
dest=root.parent/'new'/'canopy'
dest.mkdir(exist_ok=True); cv2.setNumThreads(2)
source=Image.open(root.parent.parent/'native.png')
regions=[
 ('alderWest',(0,400,443,1020),[(145,493,188,932,26,5,184),(112,516,13,846,21,9,124)]),
 ('alderEast',(456,390,1113,1050),[(902,456,838,995,28,8,175),(646,458,554,786,20,10,131)]),
 ('underbough',(3730,719,4454,1150),[(3993,753,4250,1091,21,12,166),(3896,760,3798,958,17,2,103)]),
 ('sunlit',(4360,333,5520,987),[(4535,684,5390,592,11,26,220),(4550,715,5267,878,5,23,173),(4759,635,4890,448,19,-2,138)]),
 ('hangingWest',(5555,30,6275,536),[(5985,88,5891,424,25,8,188),(5828,80,5652,281,15,11,107)]),
 ('hangingEast',(6259,0,7020,635),[(6425,75,6500,529,29,10,205),(6485,88,6858,430,13,19,180),(6420,58,6800,153,8,15,125)]),
 ('farTip',(7135,0,8150,455),[(7550,40,7958,380,22,21,225),(7497,11,7421,288,22,7,155)])]
scale=.575
def smooth(x):
 x=np.clip(x,0,1)
 return x*x*(3-2*x)
def make(row):
 name,box,members,pic=row
 l,t,r,b=box;W=round((r-l)*scale);H=round((b-t)*scale)
 src=np.array(pic.resize((W,H),Image.Resampling.LANCZOS).convert('RGB'))
 yi,xi=np.mgrid[:H,:W].astype('f');xx=xi/scale+l;yy=yi/scale+t
 dx=np.zeros_like(xx);dy=dx.copy()
 for x0,y0,x1,y1,amx,amy,radius in members:
  ax=x1-x0;ay=y1-y0;length=np.hypot(ax,ay)
  u=((xx-x0)*ax+(yy-y0)*ay)/(length*length)
  lateral=np.abs((xx-x0)*ay-(yy-y0)*ax)/length
  radial=np.hypot(np.maximum(u-1.,0)*length,lateral)
  weight=smooth((u-.06)/.93)*(1-smooth((radial/radius-.18)/1.05))
  cross=((xx-x1)*(-ay)+(yy-y1)*ax)/length/radius
  dx+=weight*(amx+3.2*np.sin(2.1*cross));dy+=weight*(amy+3.0*cross)
 red,green,blue=np.moveaxis(src.astype('f'),2,0)
 leaves=((green>1.23*blue+2)&(green>red*.68)&(green>36)).astype('uint8')
 leaves=cv2.morphologyEx(leaves,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(13,13)))
 near=cv2.distanceTransform(1-leaves,cv2.DIST_L2,5)/scale
 local=1-smooth((near-12)/44)
 margin=np.minimum.reduce([np.full_like(xi,98) if l==0 else xi/scale,(W-1-xi)/scale,np.full_like(xi,98) if t==0 else yi/scale,(H-1-yi)/scale])
 taper=smooth(margin/55);dx*=local*taper;dy*=local*taper
 alpha=(255*smooth((np.maximum(abs(dx),abs(dy))-.06)/1.1)).astype(np.uint8)
 atlas=Image.new('RGBA',((W+4)*5,(H+4)*3))
 for k in range(15):
  amp=(k-7)/7
  relocated=cv2.remap(src,xi-amp*dx*scale,yi-amp*dy*scale,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
  tile=Image.fromarray(cv2.copyMakeBorder(np.dstack((relocated,alpha)),2,2,2,2,cv2.BORDER_REPLICATE))
  atlas.paste(tile,(k%5*(W+4),k//5*(H+4)))
 atlas.save(dest/(name+'.webp'),quality=91,method=4)
 return name
args=[(*q,source.crop(q[1])) for q in regions]
with ThreadPoolExecutor(max_workers=3) as pool: print(list(pool.map(make,args)))
