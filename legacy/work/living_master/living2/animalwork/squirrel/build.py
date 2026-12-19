from pathlib import Path
import sys,json,math
import numpy as np
import cv2
from PIL import Image,ImageDraw,ImageFilter
HERE=Path(__file__).resolve().parent
OUT=HERE.parents[1]/'new/mammals/squirrel'
OUT.mkdir(parents=True,exist_ok=True)
im=Image.open(HERE.parents[2]/'native.png')
zone=np.array(im.crop((2300,0,4800,1010)).convert('RGB'))
src=zone[234:564,730:1141].copy(); h,w=src.shape[:2]
px,py=np.meshgrid(np.arange(w,dtype=np.float32),np.arange(h,dtype=np.float32))
def u8(a):return np.uint8(np.clip(a+.5,0,255))
def smooth(a,b,c):
 t=np.clip((a-b)/(c-b),0,1);return t*t*(3-2*t)
def poly(pts):
 i=Image.new('L',(w*3,h*3));ImageDraw.Draw(i).polygon([(round(x*w*3/658),round(y*h*3/528)) for x,y in pts],fill=255)
 return np.array(i.resize((w,h),Image.Resampling.LANCZOS)).astype('float32')/255
def ker(n):return cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*n+1,2*n+1))
outline=[(42,172),(68,122),(104,82),(147,64),(133,48),(179,55),(198,46),(218,59),(232,49),(250,67),(273,77),(302,95),(312,126),(311,142),(320,140),(317,165),(307,189),(293,228),(260,265),(229,305),(215,338),(212,355),(213,374),(219,390),(227,396),(236,356),(247,322),(261,302),(285,286),(312,277),(339,266),(380,271),(401,265),(423,251),(446,232),(449,208),(453,188),(460,180),(473,187),(491,216),(500,192),(510,180),(518,192),(524,214),(523,223),(540,231),(553,242),(564,254),(573,282),(580,294),(581,303),(573,309),(568,315),(555,319),(532,324),(518,324),(510,337),(533,336),(545,330),(553,328),(561,324),(568,326),(574,331),(578,339),(576,349),(567,360),(558,367),(549,367),(535,365),(516,357),(508,361),(492,366),(481,371),(464,377),(448,379),(437,381),(417,395),(406,405),(404,412),(415,410),(424,417),(428,423),(421,428),(411,429),(399,431),(392,432),(389,437),(408,437),(417,436),(430,441),(441,443),(452,447),(459,450),(462,454),(457,459),(448,455),(449,461),(441,463),(431,459),(415,455),(396,456),(379,455),(369,458),(382,464),(393,470),(396,475),(393,478),(379,474),(383,481),(379,482),(370,477),(370,481),(362,481),(350,475),(338,472),(320,470),(301,470),(280,470),(269,468),(260,462),(251,463),(242,458),(237,463),(227,459),(221,462),(215,455),(205,460),(207,453),(198,455),(188,457),(191,450),(178,457),(181,451),(164,456),(171,448),(155,451),(160,445),(148,447),(151,442),(137,441),(141,436),(127,435),(131,429),(124,426),(131,422),(119,417),(124,413),(115,405),(116,399),(105,386),(110,387),(101,376),(108,375),(97,361),(106,366),(96,345),(103,357),(96,333),(103,341),(94,322),(104,330),(98,308),(104,316),(106,290),(110,300),(114,275),(118,283),(121,266),(126,260),(130,239),(138,228),(139,210),(145,224),(156,204),(162,191),(170,171),(162,164),(149,160),(140,168),(142,159),(130,160),(123,168),(120,160),(103,164),(104,157),(83,167),(87,158),(68,175),(73,162),(54,174),(62,161)]
a=poly(outline);f=src.astype('float32')
ch=f[:,:,0]-np.maximum(f[:,:,1],f[:,:,2]);ch=smooth(ch,-17,7)
hi=np.maximum(cv2.erode(a,ker(3)),ch*cv2.dilate(a,ker(7)))
ft=smooth(py*528/h,394,415);alpha=hi*(1-ft)+a*ft
alpha*=1-poly([(502,325),(529,324),(548,320),(565,317),(578,310),(584,312),(579,323),(575,330),(566,325),(556,325),(546,331),(536,335),(518,338),(501,338)])
Image.fromarray(np.dstack([src,u8(alpha*255)])).save(HERE/'source.png')
Image.fromarray(u8(f*alpha[:,:,None]+np.array([81,96,119])*(1-alpha[:,:,None]))).resize((658,528)).save(HERE/'matte.jpg',quality=95)
def top(x):
 c=np.array([(2280,720),(2420,661),(2500,606),(2650,550),(2780,524),(2860,504),(2945,484),(3020,480),(3100,487),(3180,499),(3250,494),(3340,484),(3430,482),(3500,491),(3630,509),(3740,532),(3880,566),(4030,587),(4160,588),(4280,554),(4400,505),(4600,465)])
 return np.interp(x,c[:,0],c[:,1]).astype('float32')
def sample(x,y):return cv2.remap(zone,(x-2300).astype('float32'),y.astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
bx,by,br,bb=2930,133,3560,651;ww,hh=br-bx,bb-by
x,y=np.meshgrid(np.arange(ww,dtype=np.float32)+bx,np.arange(hh,dtype=np.float32)+by);orig=zone[by:bb,bx-2300:br-2300].copy()
choice=int(sys.argv[1]) if len(sys.argv)>1 else 2
dx=x+526+12*np.sin((y-250)/148)
if choice in (1,2):
 dx=6755-x
 # The near donor uses the same high-detail repainted patch and the original sky breaks.
 if choice==2: dx=6895-x
canopy=sample(dx,y+top(dx)-top(x)-6*np.clip((top(x)-y)/150,0,1))
dx2=6880-x if choice else x-338
bark=sample(dx2,y+top(dx2)-top(x));k=smooth(y-top(x),-5,11)[:,:,None]
fill=u8(canopy*(1-k)+bark*k)
mask=np.zeros((hh,ww),np.uint8);mask[234-by:564-by,3030-bx:3441-bx]=u8(alpha*255)
sh=Image.new('L',(ww,hh));ImageDraw.Draw(sh).polygon([(round(3030-bx+i*w/658),round(234-by+j*h/528)) for i,j in [(120,424),(212,425),(322,431),(402,424),(472,445),(478,465),(453,478),(390,488),(301,490),(196,483),(143,472)]],fill=255)
mask=np.maximum(mask,np.array(sh));dist=cv2.distanceTransform(np.uint8(mask<9),cv2.DIST_L2,5)
if choice>=3:
 # The unresized native brushwork of this exact accepted branch is available from its paint tile.
 # Search empty intervals on either side for the sky/leaf and bark contours that meet the actual hole.
 raw=np.array(Image.open(HERE.parents[3]/'still_x4/an-sq-run1.png').convert('RGB'))
 def rawSample(dx,dy):
  return cv2.remap(raw,((dx-2640)*raw.shape[1]/1160).astype('float32'),(dy*raw.shape[0]/846).astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
 parts=[]; geometries=[]
 for rock in [False,True]:
  rim=(dist>8)&(dist<30)&((y>top(x)-10) if rock else (y<top(x)-3))
  ry,rx=np.where(rim);ry=ry[::8];rx=rx[::8];gx=x[ry,rx];gy=y[ry,rx];known=orig[ry,rx].astype(float);best=None
  iy,ix=np.where((dist<62)&((y>=top(x)-8) if rock else (y<top(x)+10)));ix=ix[::11];iy=iy[::11]
  for reverse in [False,True]:
   for mid in np.arange(2830,3665,11):
    # The emptied patch may only source genuinely unoccupied canopy or bark, from this same branch.
    if 2925<mid<3482:continue
    for scale in [.86,1.03]:
     for shift in ([-1,3,8,13] if rock else [-36,-23,-8,5,21,37]):
      verifyX=mid+(x[iy,ix]-3225)*scale*(-1 if reverse else 1)
      verifyY=y[iy,ix]+top(verifyX)-top(x[iy,ix])+shift
      if np.any((verifyX>=3080)&(verifyX<=3367)&(verifyY>=278)&(verifyY<=519)):continue
      sx=mid+(gx-3225)*scale*(-1 if reverse else 1)
      sy=gy+top(sx)-top(gx)+shift
      rgb0=rawSample(sx[None,:],sy[None,:])[0].astype(float)
      diff=np.abs(known-rgb0).mean(axis=1)
      score=np.mean(np.minimum(diff,95))+.14*np.percentile(diff,75)
      if best is None or score<best[0]:best=(score,reverse,mid,scale,shift)
  _,rev,mid,scale,shift=best
  dx=mid+(x-3225)*scale*(-1 if rev else 1)
  geometries.append((dx,shift))
  parts.append(rawSample(dx,y+top(dx)-top(x)+shift))
  print('matched genuine artwork',rock,best)
 k=smooth(y-top(x),-4,9)[:,:,None];fill=u8(parts[0]*(1-k)+parts[1]*k)
 if choice==4:
  # Preserve the exact ledge silhouette. Shift both sides of a clean native
  # bark/sky boundary together so a leafy donor cannot introduce a second edge.
  nearx=x+435
  nearby=sample(nearx,y+top(nearx)-top(x))
  blend=smooth(y-top(x),-112,-76)[:,:,None]
  fill=u8(fill*(1-blend)+nearby*blend)
 if choice in (5,6):
  # Morph a single sample continuously all the way through its own original
  # leaf/sky/bark silhouette. The bark edge cannot float or split.
  z=smooth(y-top(x),-145,-25)
  ax,asy=geometries[0];cx,csy=geometries[1]
  refx=ax*(1-z)+cx*z
  if choice==6:refx=ax
  rawedge=np.interp(refx,[2635,2660,2710,2760,2810,2860,2910,2960,3010,3060,3110],[552,546,531,516,505,495,489,477,475,479,486])
  shift=(asy*(1-z)+(-1)*z)
  if choice==6:shift=0
  fill=rawSample(refx,y+rawedge-top(x)+shift)
out=cv2.detail_GraphCutSeamFinder('COST_COLOR_GRAD').find([n.astype('float32') for n in [orig,fill]],[(0,0),(0,0)],[u8((dist>13)*255),u8((dist<65)*255)])
chosen=out[1].get() if hasattr(out[1],'get') else out[1]
ma=cv2.GaussianBlur(chosen.astype('float32')/255,(0,0),3.1)
if choice:
 soft=cv2.GaussianBlur(chosen.astype('float32')/255,(0,0),12)
 loOrig=cv2.GaussianBlur(orig.astype('float32'),(0,0),10)
 loFill=cv2.GaussianBlur(fill.astype('float32'),(0,0),10)
 # Bridge low-frequency tonal steps over the chosen seam outside the original animal.
 ring=np.minimum(1,dist/21)*np.clip(1-abs(soft-.5)*2,0,1)
 fill=u8(fill.astype('float32')+(loOrig-loFill)*ring[:,:,None]*.82)
cro=(84,94,530,432) if choice>=4 else Image.fromarray(u8(ma*255)).getbbox();l,t,r,b=cro
Image.fromarray(np.dstack([fill,u8(ma*255)])).crop(cro).save(OUT/'branch.webp',lossless=True,method=3)
Image.fromarray(u8(orig*(1-ma[:,:,None])+fill*ma[:,:,None])).save(HERE/'clean.jpg',quality=94)
(HERE/'clear.json').write_text(json.dumps([bx+l,by+t,r-l,b-t]))
print('prepared',cro)
