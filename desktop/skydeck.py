"""Precompute the sky cutouts for the animated stage from the original 32:9 plate."""
import os,sys
from pathlib import Path
import numpy as np
from PIL import Image,ImageFilter
from summit import ramp,clamp,mix,fn
os.chdir(Path(__file__).resolve().parent)
src=Image.open('assets/plate.png').convert('RGB')
def save(name,col,a,blur=0):
 a=Image.fromarray((a*255+.5).clip(0,255).astype('uint8'))
 if blur:a=a.filter(ImageFilter.GaussianBlur(blur))
 im=Image.fromarray(np.uint8(np.clip(col,0,255)))
 im.putalpha(a)
 im.save('assets/'+name+'.png',compress_level=3)
def air():
 y,x=np.mgrid[:576,:2048].astype('f')
 c=mix((2,137,247),(69,188,255),clamp(.86*y/545+.013*fn(x,y,30,30,81)))
 c=mix(c,(190,232,255),ramp(121,548,y)*.98)
 c+=(.83*fn(x,y,7,7,34)+.8*fn(x,y,1,1,2))[...,None]
 Image.fromarray(c.clip(0,255).astype('uint8')).save('assets/atmos.png',compress_level=3)
def canopy():
 # Preserve the actual foliage, hardware, valley and wires in front of the sky.
 a=np.zeros((576,7680),'f')
 color=np.array(src.crop((0,0,7680,576)))
 for start in range(0,7680,640):
  rgb=color[:,start:start+640].astype('f')
  r,g,b=rgb.transpose(2,0,1)
  y,x=np.mgrid[:576,start:start+640].astype('f')
  left=ramp(28,-18,b-g)*ramp(237,200,b)
  tree=np.maximum.reduce((left,ramp(185,126,b),ramp(155,105,g)*ramp(228,186,b),ramp(-1,32,r-b)))
  tree*=((x<4080) & ((y<290) | (x<2695)))
  # Exclude the pale-blue facets in the distant skyline from the tree key.
  tree*=np.where((b-r>77)&(b-g>26)&(b>126)&(y>170),ramp(179,123,b),1)
  knots=[(0,288),(345,297),(540,422),(1150,452),(1530,379),(1800,438),(2050,484),
   (2280,503),(2634,492),(2740,474),(2780,463),(2825,471),(2957,448),(3002,456),
   (3076,474),(3198,480),(3290,476),(3400,466),(3520,483),(3640,471),(3720,477),
   (3890,446),(3980,454),(4070,440),(4200,420),(4260,404),(4360,389),(4510,413),
   (4600,413),(4690,403),(4780,399),(4908,374),(5015,389),(5140,407),(5286,366),
   (5400,349),(5460,342),(5615,307),(5750,341),(5980,376),(7680,350)]
  edge=np.interp(x,*zip(*knots))
  f=fn(x,0,39,5,101)*3.3+fn(x,0,12,1,102)*1.6+fn(x,0,3,1,103)*.78
  ridge=ramp(-1.3,1.4,y-edge-f)
  match=ramp(144,80,r)*ramp(251,234,b)
  match*=ramp(-28,-12,y-edge)
  ridge=np.maximum(match,ramp(2,9,y-edge))
  # Across the centre the taller old peak gives way to a lower shoulder.
  ridge=np.where((x>2960)&(x<4230),ramp(-1.7,1.4,y-edge-f),ridge)
  ridge=np.where(x<2690,np.maximum(ramp(181,91,r)*ramp(-21,-12,y-edge),ramp(0,6,y-edge)),ridge)
  # The forest behind the house is much nearer than the distant mountains.
  forest=np.minimum(ramp(242,201,b),np.maximum(ramp(43,8,b-g),ramp(137,91,r)))
  forest*=((x>5904)&(y>151))
  forest=np.maximum(forest,((x>5950)&(y>345)).astype('f'))
  # Two telephone poles, hardware and wires. Core mask retains small sunlit insulators.
  metal=ramp(225,174,b)*ramp(178,136,g)
  first=((x>5370)&(x<5512)&(y>176)&(y<359))
  pole=np.maximum(metal,ramp(28,0,b-r)*ramp(239,208,b))*first
  pole=np.maximum(pole,((abs(x-5442)<=10)&(y>180)&(y<361)).astype('f'))
  pole=np.maximum(pole,((abs(x-7318)<22)&(y<360)).astype('f'))
  pole=np.maximum(pole,((x>7290)&(x<7352))*ramp(243,194,b))
  wire=ramp(213,144,b)*ramp(164,96,g)
  wire=np.maximum(wire,ramp(134,66,g))
  wire*=((x>5478)&(x<7540)&(y<267)&((x<7070)|(x>7164)))
  wire=np.maximum(wire,ramp(230,160,b)*((x>7425)&(x<7530)&(abs(x-7445-y*.285)<7)))
  tree=np.maximum(tree,(x<2380)*ramp(1,22,r-b))
  a[:,start:start+640]=np.maximum.reduce((tree,ridge,forest,pole,wire))
 save('skyline',color,a,.49)
def clouds():
 # Pick the rounded, sunlit tops of five distinct cloud masses. Reconstruct soft bases.
 keys=[(3434,126,3828,350,145,1694),(4302,257,4588,406,275,940),
       (2786,260,3095,453,276,962),(4567,197,4865,400,211,750),(3201,270,3397,449,286,940)]
 for idx,(l,t,r,b,top,seed) in enumerate(keys):
  h,w=b-t,r-l
  y,x=np.mgrid[:h,:w].astype('f')
  z=np.array(src.crop((l,t,r,b))).astype('f')
  # Recover transparency against each sampled patch of blue.
  red=(.066*(y+t)+11) if idx in [0,2,4] else (.076*(y+t)+2)
  a=ramp(5,65,z[:,:,0]-red)*ramp(186,236,z[:,:,2])
  n=fn(x,y,35,30,seed)*2.7+fn(x,y,13,11,seed+1)*2.4+fn(x,y,4,5,seed+3)*1.25+fn(x,y,2,2,seed+4)*.62
  nx=(x-w*.5)/(w*.5)
  base=h*.925-h*.15*nx**2+n
  a*=ramp(1,.78,abs(nx)+n*.006)*ramp(-2,8,base-y)*ramp(0,6,y)*ramp(h-2,h-12,y)
  if idx>=2: a*=ramp(.03,.16,x/w)*ramp(.864,.68,x/w+.05*(1-y/h)+n*.005)
  # Unspill old sky blue on the sunlit edges.
  inner=np.asarray(Image.fromarray(z.astype('uint8')).filter(ImageFilter.MaxFilter(5))).astype('f')
  z=mix(z,inner,ramp(146,45,z[:,:,0]-red)*.87)
  z=mix(z,(149,206,250),.88*ramp(.51,.97,(y-n)/h))
  z=mix(z,(109,186,248),.59*ramp(20,0,base-y))
  save('cumulus'+str(idx),z,a,.58)
 # Humid air catches on the flanks below the snow. Make irregular, broken horizontal strands.
 for k in range(3):
  y,x=np.mgrid[:104,:704].astype('f')
  f=fn(x,y,69,15,71+k)*.35+fn(x,y,24,9,81+k)*.2+fn(x,y,9,4,91+k)*.12+fn(x,y,3,2,101+k)*.07
  h=y+6*np.sin(x*.011+k)+4*fn(x,y,42,15,31+k)
  s=(1.15-((x-352)/328)**2-abs((h-57)/25)**1.22+f)
  a=ramp(-.08,.42,s)*ramp(0,66,x)*ramp(704,611,x)*ramp(0,20,y)*ramp(103,88,y)
  c=mix((251,254,255),(155,209,249),ramp(30,71,h+f*9))
  save('scud'+str(k),c,a,.78)
def belts():
 def make(name,width,poses):
  a=Image.new('RGBA',(width,576))
  for k,x,y,w,h in poses:
   el=Image.open('assets/'+('scud' if name=='scuds' else 'cumulus')+str(k)+'.png')
   el=el.resize((w,h),Image.Resampling.LANCZOS)
   for off in (-width,0,width):
    a.alpha_composite(el,(x+off,y))
  a.save('assets/'+name+'.png',compress_level=3)
 make('horizon',2870,[(1,-142,327,356,173),(3,62,303,379,194),(0,302,346,286,154),
  (4,532,359,207,139),(2,648,320,330,175),(3,805,287,351,207),(0,1015,251,415,244),
  (1,1330,324,357,172),(4,1598,298,309,205),(1,1742,262,422,234),(0,1993,190,535,306),
  (4,2362,334,218,159),(3,2455,325,345,171),(0,2306,361,307,148)])
 make('banks',5060,[(2,3671,209,666,372),(1,4190,112,719,391),(3,4524,47,755,485),
   (0,4786,-183,1220,690),(2,510,59,804,445),(1,920,177,646,333),
   (0,1381,110,645,365),(3,1800,220,500,268),(2,2290,246,408,228),
   (1,2563,269,389,191),(0,2721,171,522,301),(2,3111,251,415,231),
   (3,3987,249,436,249),(0,4438,216,423,258),(1,37,177,602,319)])
 make('scuds',3750,[(1,3561,309,781,73),(0,452,286,354,53),(2,778,385,737,81),
   (1,1480,280,459,44),(0,2181,356,973,85),(2,2721,235,526,75),(1,3092,286,271,36)])
 for key,n in [('cumulus',5),('scud',3)]:
  for j in range(n):Path('assets/'+key+str(j)+'.png').unlink()
if __name__=='__main__':
 air();canopy();clouds();belts()
