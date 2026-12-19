from pathlib import Path
from PIL import Image,ImageDraw,ImageFilter
import numpy as np
import cv2
from prepare import HERE,DEST
native=Image.open(HERE.parent.parent.parent/'native.png').convert('RGB')
box=(2850,3650,4150,3789)
bg=native.crop(box)
clean=Image.open(DEST/'grass.png').convert('RGBA')
bg.paste(clean,(2856-box[0],3298-box[1]),clean)
rgb=np.asarray(bg).copy();raw=np.asarray(native.crop(box));y,x=np.indices(rgb.shape[:2]);x0,y0=box[:2]
alpha=np.zeros(rgb.shape[:2],np.uint8)
def blade(a,b,c,width,raw_blade=False):
    t=np.linspace(0,1,21)[:,None]
    pts=(1-t)**2*np.asarray(a)+2*t*(1-t)*np.asarray(b)+t*t*np.asarray(c)
    nrm=np.gradient(pts,axis=0)
    nrm=np.stack((-nrm[:,1],nrm[:,0]),axis=1)/np.maximum(np.linalg.norm(nrm,axis=1)[:,None],.0001)
    widths=width*(.98-.98*t**.75)
    polygon=np.concatenate([pts+widths*nrm,(pts-widths*nrm)[::-1]])-[x0,y0]
    mask=np.zeros_like(alpha);cv2.fillPoly(mask,[np.int32(np.round(4*polygon))],255,lineType=cv2.LINE_AA,shift=2)
    if raw_blade:
        p=raw.astype(float)
        evidence=np.clip((p[:,:,1]-p[:,:,0]+1)/13,0,1)*np.clip((p[:,:,1]-p[:,:,2]-25)/35,0,1)
        mask=np.uint8(mask*evidence)
        np.copyto(rgb,raw,where=(mask>0)[:,:,None])
    np.maximum(alpha,mask,out=alpha)
# The three tall blades at the original hock come directly from the original foreground occlusion.
for a,b,c,w in [
 ((2984,3731),(3000,3696),(3042,3660),4),
 ((3080,3764),(3106,3734),(3133,3712),4),
 ((3175,3763),(3181,3733),(3181,3688),4),
 ((3173,3762),(3188,3728),(3220,3688),4),
 ((3193,3764),(3207,3728),(3242,3698),3.5)]:
    blade(a,b,c,w,True)
# Small foreground tips at landing height. Every pixel uses the underlying matching meadow texture.
for a,b,c,w in [
 ((3406,3751),(3410,3739),(3425,3727),3.0),((3472,3750),(3474,3740),(3481,3732),2.6),
 ((3512,3746),(3522,3735),(3526,3724),2.6),((3547,3747),(3541,3736),(3541,3729),2.7),
 ((3675,3745),(3679,3730),(3690,3719),3.3),((3711,3744),(3707,3728),(3703,3721),2.9),
 ((3768,3744),(3774,3731),(3783,3719),3.0),((3811,3746),(3821,3728),(3832,3718),3.2),
 ((3885,3744),(3892,3735),(3899,3723),2.9),((3928,3740),(3936,3729),(3940,3724),2.5)]:
    blade(a,b,c,w)
rgba=np.dstack([rgb,alpha]);rgba[alpha==0]=0
Image.fromarray(rgba).save(DEST/'grassfront.png')
