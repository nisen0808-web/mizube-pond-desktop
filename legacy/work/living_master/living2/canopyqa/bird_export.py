from pathlib import Path
import numpy as np
import cv2
from PIL import Image
here=Path(__file__).resolve().parent
out=here.parent/'new'/'canopy';out.mkdir(exist_ok=True);cv2.setNumThreads(2)
im=Image.open(here.parent.parent/'native.png').convert('RGB')
l,t,r,b=1020,2400,1460,2790;w=r-l;h=b-t;pic=np.array(im.crop((l,t,r,b)))
yg,xg=np.mgrid[:h,:w].astype('f');worldx=xg+l;worldy=yg+t
def native(px,py):return ((px-46)/1.3+950-l,(py-22)/1.3+2430-t)
def polygon(points):
 mask=np.zeros((4*h,4*w),np.uint8);coords=np.float32([native(*p) for p in points])*4
 cv2.fillPoly(mask,[np.rint(coords).astype('int32')],255,lineType=cv2.LINE_AA)
 return cv2.resize(mask,(w,h),interpolation=cv2.INTER_AREA)
def ellipse(n):return cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(n,n))
body=polygon([(344,368),(347,360),(369,338),(379,321),(392,309),(407,290),(419,278),(438,260),(457,244),(467,228),(480,213),(493,199),(511,180),(525,170),(544,164),(562,166),(580,172),(595,182),(605,197),(608,209),(604,222),(613,221),(631,232),(635,239),(627,245),(616,251),(605,266),(599,271),(601,284),(605,305),(602,331),(593,357),(581,376),(559,395),(541,405),(525,412),(508,416),(491,421),(467,421),(456,415),(441,410),(429,404),(411,386),(396,376),(388,371),(380,369),(354,375),(348,374)])
leg1=polygon([(458,404),(469,406),(466,416),(462,423),(461,430),(467,437),(483,437),(492,441),(490,445),(481,445),(466,443),(461,440),(459,448),(452,448),(451,444),(454,439),(452,431),(452,419)])
leg2=polygon([(526,401),(535,399),(535,412),(540,422),(549,434),(557,440),(570,439),(584,446),(588,451),(579,452),(569,448),(559,448),(556,453),(548,452),(543,445),(539,439),(532,433),(528,424),(522,414)])
m=np.maximum(body,np.maximum(leg1,leg2))
gc=np.full((h,w),cv2.GC_BGD,'uint8');gc[cv2.dilate(m,ellipse(7))>0]=cv2.GC_PR_BGD;gc[m>64]=cv2.GC_PR_FGD;gc[cv2.erode(m,ellipse(5))>190]=cv2.GC_FGD
cv2.grabCut(cv2.cvtColor(pic,cv2.COLOR_RGB2BGR),gc,None,np.zeros((1,65),'d'),np.zeros((1,65),'d'),4,cv2.GC_INIT_WITH_MASK)
alpha=cv2.GaussianBlur(np.where((gc&1)>0,255,0).astype('uint8'),(3,3),.62)
alpha=np.maximum(alpha,(np.maximum(leg1,leg2)*.87).astype('uint8'))
wing=polygon([(382,348),(381,340),(386,329),(397,313),(412,292),(431,271),(450,252),(470,239),(484,233),(497,237),(511,244),(520,255),(523,263),(519,275),(510,290),(498,307),(482,327),(467,338),(451,343),(431,348),(409,357),(388,363),(380,362)])
wing=cv2.GaussianBlur(np.minimum(wing,alpha),(3,3),.55)
remove=cv2.dilate(alpha,ellipse(11));ring=(cv2.dilate(remove,ellipse(27)).astype('int16')-remove.astype('int16')>100)&(worldy<2740)
sm=cv2.GaussianBlur(pic,(0,0),3.0).astype('f');best=(1e9,None)
for sy in range(-370,-60,12):
 for sx in range(-160,235,12):
  if abs(sy)<204 and abs(sx)<148:continue
  donor=np.array(im.crop((l+sx,t+sy,r+sx,b+sy)))
  diff=cv2.GaussianBlur(donor,(0,0),3).astype('f')-sm
  err=np.minimum(80,np.abs(diff[ring])).mean()
  if err<best[0]:best=(err,(sx,sy))
sx,sy=best[1];donor=np.array(im.crop((l+sx,t+sy,r+sx,b+sy)))
fill=(remove>18).astype('uint8')*255;fill[worldy>2750]=0
bx,by,bw,bh=cv2.boundingRect(fill)
trunk=cv2.seamlessClone(donor,pic,fill,(bx+bw//2,by+bh//2),cv2.NORMAL_CLONE)
trunk[worldy>2746]=donor[worldy>2746]
def cap_y(x):return 2749.5+.00105*(x-1301)**2
capY=cap_y(worldx)
for footX,donorX in [(1268,1250),(1326,1352)]:
 region=(abs(worldx-footX)<42)&(worldy>=capY-3)
 dx=donorX-footX
 sampled=cv2.remap(pic,(xg+dx).astype('f'),(yg+cap_y(worldx+dx)-capY).astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
 trunk[region]=sampled[region]
cleanA=cv2.GaussianBlur(cv2.dilate(remove,ellipse(5)),(7,7),1.1)
Image.fromarray(np.dstack((trunk,cleanA))).save(out/'perch.webp',lossless=True,method=4)
stable=Image.fromarray(pic);stable.paste(Image.fromarray(trunk),mask=Image.fromarray(cleanA));stable.save(here/'empty-perch.png')
Image.fromarray(np.dstack((pic,alpha))).save(here/'bird-segment.png')
Image.fromarray(np.dstack((pic,wing))).save(out/'pinion.webp',lossless=True,method=4)
belly_x=(1346+10*np.sin((worldy-2605)*.022)+.14*(worldx-1276)-l).astype('f');belly_y=(2655+.53*(worldy-2620)+.06*(worldx-1270)-t).astype('f')
flank=cv2.remap(pic,belly_x,belly_y,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
flank=np.clip(flank.astype('f')*np.float32([.80,.76,.70]),0,255).astype('uint8')
flank_a=cv2.GaussianBlur(cv2.erode(wing,ellipse(9)),(9,9),2)
flank_a=(flank_a*np.clip((worldx-1198)/72,0,1)).astype('uint8')
Image.fromarray(np.dstack((flank,flank_a))).save(out/'flank.webp',lossless=True,method=4)
pa=alpha.astype('f')/255;prem=np.dstack((pic.astype('f')*pa[:,:,None],pa))
def smooth(x):
 x=np.clip(x,0,1);return x*x*(3-2*x)
def unprem(img):
 a=np.clip(img[:,:,3:4],0,1);col=np.clip(img[:,:,:3]/np.maximum(a,1e-4),0,255)
 return Image.fromarray(np.dstack((col,a*255)).astype('uint8'))
nod=Image.new('RGBA',(w*3,h*3))
for k in range(9):
 a=k/8;weight=smooth((2750-worldy)/144);leanx=21*a*weight;leany=a*weight*(15+.28*(worldx-1290))
 moved=cv2.remap(prem,(xg-leanx).astype('f'),(yg-leany).astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)
 nod.paste(unprem(moved),(k%3*w,k//3*h))
nod.save(out/'sparrow-look.webp',quality=97,method=4)
print('perch donor',best)
im.resize((3840,1080),Image.Resampling.LANCZOS).save(here/'reference-3840.jpg',quality=94)
im.crop((540,2380,1540,3060)).save(here/'native-close.png')
