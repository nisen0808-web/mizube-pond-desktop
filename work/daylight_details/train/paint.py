"""Transfer only the newly painted river livery to the original metal body panels."""
from pathlib import Path
import json
import cv2
import numpy as np
from PIL import Image
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import gaussian_filter

D=Path(__file__).resolve().parent
BOX=(6690,1070,9750,1770)
BODY=(6798,1425,9410,1588)
def smooth(x):
    t=np.clip(x,0,1)
    return t*t*(3-2*t)
def write(name,data):
    Image.fromarray(np.clip(np.rint(data),0,255).astype('uint8')).save(D/name)
def read(name):
    return np.asarray(Image.open(D/name).convert('RGB'))
orig=read("source.png")
gen=read("native.png")
active=gen[114:609]
g=cv2.cvtColor(active,cv2.COLOR_RGB2GRAY)
src=cv2.resize(orig,(g.shape[1],g.shape[0]),interpolation=cv2.INTER_AREA)
a=cv2.cvtColor(src,cv2.COLOR_RGB2GRAY)
sift=cv2.SIFT_create(nfeatures=11500,contrastThreshold=.018)
ka,da=sift.detectAndCompute(a,None); kb,db=sift.detectAndCompute(g,None)
matches=cv2.BFMatcher().knnMatch(da,db,k=2)
good=[m for m,n in matches if m.distance<.70*n.distance]
pa=np.float32([ka[m.queryIdx].pt for m in good]);pb=np.float32([kb[m.trainIdx].pt for m in good])
transform,inliers=cv2.estimateAffine2D(pa,pb,method=cv2.RANSAC,ransacReprojThreshold=3,maxIters=5000)
pred=cv2.transform(pa.reshape(1,-1,2),transform)[0]
err=np.linalg.norm(pb-pred,axis=1)
valid=err<3.2
print('Registration matches/within 3.2 px',len(pa),np.sum(valid),'median/90%',np.percentile(err,[50,90]),'affine',transform)

# Smooth, locally measured offset on the door posts and upper panel borders. The trim in
# the original is held out independently of what was drawn by the image generator.
step=85
gy,gx=np.mgrid[-step:g.shape[0]+2*step:step,-step:g.shape[1]+2*step:step]
coarse=np.zeros((*gx.shape,2),'float32')
for j in range(gy.shape[0]):
    for i in range(gx.shape[1]):
        d=((pa[:,0]-gx[j,i])/156)**2+((pa[:,1]-gy[j,i])/80)**2
        picks=valid&(d<1.3)
        if np.count_nonzero(picks)>=4:coarse[j,i]=np.median(pb[picks]-pred[picks],axis=0)
coarse=gaussian_filter(coarse,sigma=(.48,.56,0))
y,x=np.mgrid[BODY[1]-BOX[1]:BODY[3]-BOX[1],BODY[0]-BOX[0]:BODY[2]-BOX[0]]
v=(y+.5)*g.shape[0]/orig.shape[0]-.5;u=(x+.5)*g.shape[1]/orig.shape[1]-.5
offset=cv2.remap(coarse,((u+step)/step).astype('float32'),((v+step)/step).astype('float32'),cv2.INTER_CUBIC)
mx=(transform[0,0]*u+transform[0,1]*v+transform[0,2]+offset[:,:,0]).astype('float32')
my=(114+transform[1,0]*u+transform[1,1]*v+transform[1,2]+offset[:,:,1]).astype('float32')
base=orig[y,x].astype('float32')
oy,ox=np.mgrid[:gen.shape[0],:gen.shape[1]]
paint=gen.astype('float32');r,gg,b=paint.transpose(2,0,1)
# Chromatic selection distinguishes the native ivory, deep teal and gold pigments from
# sky-blue enamel. The spatial gate prevents painted window reflections and roof trim
# from participating. Smooth pigment fringes retain the generated antialiasing.
teal=smooth((214-b)/44)*smooth((176-gg)/28)
ivory=smooth((r-gg+38)/37)*smooth((r-b+42)/43)
ink=np.maximum(teal,ivory)
left=(ox>=193)&(ox<=929)&(oy>410-(ox-193)*.010)&(oy<474-(ox-193)*.005)
right=(ox>=1069)&(ox<=1911)&(oy>403-(ox-1069)*.021)&(oy<467-(ox-1069)*.003)
ink=ink*(left|right)
# Around native panel fittings the renderer also reproduced original locks and door seams.
# Omit those from the transfer based on local shape rather than importing duplicate fittings.
def poly(comp,points):
    p=np.zeros(ink.shape,'uint8'); cv2.fillPoly(p,[np.array(points,'int32')],255)
    return comp*(p/255)
left_shape=[(190,454),(216,443),(241,425),(268,415),(300,414),(333,415),(368,419),
    (405,421),(455,425),(509,438),(546,439),(580,438),(629,427),(670,416),(704,414),
    (750,411),(781,411),(828,415),(880,415),(930,433),(928,440),(887,443),(854,440),
    (814,431),(789,426),(752,432),(704,446),(669,460),(615,471),(555,474),(496,476),
    (462,472),(412,460),(377,450),(339,440),(310,436),(289,436),(252,441),(219,454),(190,464)]
right_shape=[(1068,441),(1119,420),(1157,413),(1206,408),(1245,408),(1287,413),
    (1345,424),(1384,431),(1423,434),(1461,429),(1518,415),(1587,400),(1659,391),
    (1718,389),(1771,395),(1820,406),(1882,421),(1913,425),(1913,434),
    (1880,438),(1843,435),(1810,428),(1778,421),(1748,417),(1719,416),(1692,415),
    (1656,420),(1616,431),(1577,447),(1534,459),(1482,469),(1445,473),(1396,472),
    (1347,469),(1302,458),(1258,446),(1216,432),(1178,426),(1141,427),(1100,440),(1068,453)]
shape=np.maximum(poly(ink,left_shape),poly(ink,right_shape)).astype("float32")

# Lift only the authentic antialiased round emblems out of their native car panels, then
# fit them to three quarters of the painted body height for the actual operating scale.
def sample(im,xx,yy):
    return cv2.remap(im,xx.astype('float32'),yy.astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
rgb=sample(paint,mx,my)
alpha=sample(shape,mx,my)
for cx,cy,rx,ry in ((158.2,441.5,31.6,33.0),(1039.9,430.6,34.7,36.0)):
    shrink=.78
    u0=cx+(mx-cx)/shrink;v0=cy+(my-cy)/shrink
    rad=np.hypot((u0-cx)/rx,(v0-cy)/ry)
    mask=smooth((1.012-rad)*ry/1.12)
    rgb=rgb*(1-mask[...,None])+sample(paint,u0,v0)*mask[...,None]
    alpha=np.maximum(alpha,mask)

# Select the actual daylight blue metal and use its local diffuse luminance and detail.
# This keeps hardware, lower body trim, existing seams and highlights at their original
# pixel positions even where the latest photographic reference differs from the transfer.
br,bg,bb=base.transpose(2,0,1)
meta=smooth((bg-br-12)/29)*smooth((bb-bg-1)/17)*smooth((bb-85)/70)
lt=(br*.27+bg*.53+bb*.20)
diffuse=cv2.GaussianBlur(lt,(0,0),6.5)
light=np.clip(diffuse/166,.84,1.13)
relief=np.clip((lt-diffuse)*.69,-42,31)
coating=np.clip(rgb*(.50+.50*light[...,None])+relief[...,None],0,255)
alpha=np.clip(alpha,0,1)*meta*.965
patch=np.rint(coating).astype('uint8')
mask=np.rint(alpha*255).astype('uint8')
write('bodysides.png',patch);write('bodysides-opacity.png',mask)
merged=np.clip(base+(patch.astype('float32')-base)*mask[...,None]/255,0,255)
proof=Image.fromarray(orig);proof.paste(Image.fromarray(np.rint(merged).astype('uint8')),(BODY[0]-BOX[0],BODY[1]-BOX[1]))
proof.resize((1920,439),Image.Resampling.LANCZOS).save(D/"integrated-train.jpg",quality=95)
proof.crop((50,285,2980,550)).resize((2100,190),Image.Resampling.LANCZOS).save(D/"paint-detail.jpg",quality=95)
manifest=[{"image":"bodysides.png","mask":"bodysides-opacity.png","box":BODY}]
(D/"manifest.json").write_text(json.dumps(manifest),encoding='utf-8')
print('coverage',np.count_nonzero(mask>120),mask.shape)
