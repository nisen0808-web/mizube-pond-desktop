from pathlib import Path
import cv2
import numpy as np
from PIL import Image
q=Path(__file__).resolve().parent
out=q.parent/'new'/'canopy'
im=Image.open(q.parent.parent/'native.png')
l,t,r,b=1000,2410,1500,2820
w,h=r-l,b-t
pic=np.asarray(im.crop((l,t,r,b)).convert('RGB'))
y,x=np.mgrid[:h,:w].astype('f')
wx=x+l;wy=y+t
seg=np.asarray(Image.open(q/'bird-segment.png').getchannel('A'))
m=np.zeros((h,w),'uint8')
m[:380,20:460]=seg[10:]
m=(m>12).astype('uint8')
dist=cv2.distanceTransform(1-m,cv2.DIST_L2,5)
def smooth(v):
 v=np.clip(v,0,1);return v*v*(3-2*v)
mask=1-smooth((dist-14)/55)
# Follow the direction of bark flutes into an undisturbed piece of the same trunk.
# Colour match only against the clean outer annulus. No colour of the original bird enters.
ring=((dist>15)&(dist<55)&(wy<2732)).astype('f')
best=(1e6,None)
for dy in range(-425,-200,12):
 for dx in range(round(-dy*.2),round(-dy*.8),9):
  c=np.asarray(im.crop((l+dx,t+dy,r+dx,b+dy)).convert('RGB'))
  residual=(c.astype('f')-pic.astype('f'))[ring>0]
  bias=np.median(residual,axis=0)
  s=np.mean(np.minimum(abs(residual-bias*.68),65))+.10*np.mean(abs(bias))
  if s<best[0]:best=(s,(dx,dy))
dx,dy=-88,-238
donor=np.array(im.crop((l+dx,t+dy,r+dx,b+dy)).convert('RGB'),dtype='f')
den=cv2.GaussianBlur(ring,(0,0),32)
col=np.zeros_like(donor)
for ch in range(3):
 col[:,:,ch]=cv2.GaussianBlur((pic[:,:,ch]-donor[:,:,ch])*ring,(0,0),32)/np.maximum(den,.012)
bark=np.clip(donor+np.clip(col,-30,30),0,255)
# Restore the whole run of the cap that was hidden by the toes. Sample the two
# intact ends in coordinates parallel to the actual curved rim of the stump.
def cap(a):return 2746+.00116*(a-1301)**2-.009*(a-1301)
v=wy-cap(wx)
u=(wx-1250)/130
xa=1221+13*np.sin((wx-1256)*.050)
xb=1380+10*np.sin((wx-1374)*.066+.7)
def sample(a):
 return cv2.remap(pic,(a-l).astype('f'),(cap(a)+v-t).astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
mix=smooth(u)[:,:,None]
wood=sample(xa)*(1-mix)+sample(xb)*mix
wcap=smooth((v+4)/6)
replacement=bark*(1-wcap[:,:,None])+wood*wcap[:,:,None]
capmask=smooth((wx-1238)/15)*(1-smooth((wx-1364)/22))*(1-smooth((v-20)/8))
mask=mask*(1-wcap)+capmask*wcap
# Use the public plate's original placement to avoid any runtime position changes.
rgb=Image.fromarray(replacement.round().clip(0,255).astype('uint8'))
a=Image.fromarray((255*mask).round().clip(0,255).astype('uint8'))
plate=rgb.convert('RGBA');plate.putalpha(a)
# Original runtime ROI starts ten pixels above this construction ROI.
final=Image.new('RGBA',(440,390))
final.paste(plate.crop((20,0,460,380)),(0,10))
final.save(out/'perch.webp',lossless=True,method=4)
orig=im.crop((1020,2400,1460,2790)).convert('RGBA')
orig.alpha_composite(final);orig.convert('RGB').save(q/'empty-perch.png')
print('bark sample',best)
