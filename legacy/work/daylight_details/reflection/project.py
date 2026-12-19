"""Project colour changes in the train and sash openings into their existing painted reflections."""
import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image


R=Path(__file__).resolve().parent
PROJECT=R.parents[2]
BASE=PROJECT/"outputs"/"Mizube_Railside_15360x4320.png"
cv2.setNumThreads(4)


def load_asset(folder,name,mode):
    for path in [folder/name,PROJECT/name]:
        if path.is_file():
            return cv2.imread(str(path),mode)
    raise FileNotFoundError(name)


def patches(kind):
    folder=R.parent/kind
    records=json.loads((folder/"manifest.json").read_text(encoding="utf-8-sig"))
    return [(r["image"].split("/")[-1].split(".")[0],r["box"],
             load_asset(folder,r["image"],1),load_asset(folder,r["mask"],0)) for r in records]


def easing(start,end,value):
    t=np.clip((value-start)/(end-start),0,1)
    return t*t*(3-2*t)


def blur(x,wx,wy):
    return cv2.GaussianBlur(np.ascontiguousarray(x),(0,0),wx,sigmaY=wy,borderType=cv2.BORDER_REPLICATE)


def sample(image,x,y):
    return cv2.remap(image,np.float32(x),np.float32(y),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)


def u8(x):
    return np.rint(np.clip(x,0,255)).astype(np.uint8)


def water_terms(water,x,y):
    # Derive local bright wavelets before introducing any upside-down paint.
    lum=cv2.cvtColor(water,cv2.COLOR_BGR2GRAY).astype(np.float32)
    hor=blur(lum,5.2,.65)
    vert=blur(lum,.85,5.0)
    bright=easing(5,32,hor-vert)
    dark=easing(8,35,vert-hor)
    # Direction changes and periods coincide across the three panes and train.
    dx=(2.55*np.sin(y*.132+np.sin(x*.0045)*1.5)
        +1.15*np.sin(y*.473+x*.006)+.67*np.sin(y*.769-x*.002)
        +2.7*bright*np.sin(y*.279+x*.002))
    dy=(.66*np.sin(x*.031+y*.108)+.63*np.sin(x*.011-y*.165))
    trans=np.clip(1-.69*bright-.26*dark,.2,1)
    return dx,dy,trans


def quadrilateral(mask):
    # The true opening follows sloping lintels. Determine each corner from its original alpha.
    rows=[]
    for x in [min(8,mask.shape[1]//15),mask.shape[1]-min(8,mask.shape[1]//15)-1]:
        yy=np.nonzero(mask[:,x]>165)[0]
        if not len(yy):
            raise ValueError("Invalid pane mask")
        rows.append([x,yy[0],yy[-1]])
    x0,t0,b0=rows[0]; x1,t1,b1=rows[1]
    # The foreground shrub masks out the right-bottom corner of the lower room. It is explicitly
    # preserved in the water from its reflected vegetation mask, never used to estimate carpentry.
    if mask.shape[0]>255:
        b1=b0-5
    pts=[]
    for x,idx in [(0,1),(mask.shape[1]-1,1),(mask.shape[1]-1,2),(0,2)]:
        val=np.interp(x,[x0,x1],[rows[0][idx],rows[1][idx]])
        if idx==2 and mask.shape[0]>255:
            val=b0+(b1-b0)*np.clip((x-x0)/(x1-x0),0,1)
        pts.append([x,val])
    return np.float32(pts)


# Corners follow the surviving frame in the existing reflection, ordered in upper-subject space.
PANE={
    "upper-left":([(12916,2975),(13145,2983),(13145,2754),(12917,2747)],(12897,2736,13166,2998)),
    "upper-right":([(13477,2983),(13737,2995),(13737,2785),(13477,2775)],(13455,2758,13762,3013)),
    "lower-main":([(13314,2561),(13632,2576),(13632,2311),(13314,2301)],(13292,2283,13658,2592))
}


def project(base,spec,kind):
    name,source_box,paint,alpha=spec
    a,b,c,d=source_box
    original=base[b:d,a:c]
    if kind=="train":
        box=(6810,2282,9480,2476)
    else:
        corners,box=PANE[name]
    x0,y0,x1,y1=box
    water=base[y0:y1,x0:x1]
    y,x=np.mgrid[y0:y1,x0:x1].astype(np.float32)
    dx,dy,trans=water_terms(water,x,y)
    if kind=="train":
        # Track-to-nose horizontal drift uses the two window banks, joint and cab of the actual reflection.
        u=np.interp(x+dx,[6815,6880,8100,9342,9640],[6754,6825,8070,9335,9640]).astype(np.float32)
        live_edge=np.interp(u,[6800,7420,7990,8650,9170,9460],[1487,1478,1468,1457,1449,1443])
        mirrored_edge=np.interp(u,[6800,7420,7990,8650,9170,9460],[2394,2403,2414,2426,2441,2448])
        v=live_edge+(mirrored_edge-y-dy)/.84
        sx,sy=u-a,np.float32(v-b)
    else:
        tr=cv2.getPerspectiveTransform(np.float32(corners),quadrilateral(alpha))
        pts=np.stack([x+dx*.64,y+dy],axis=2).astype(np.float32)
        src=cv2.perspectiveTransform(pts,tr)
        sx,sy=src[:,:,0],src[:,:,1]

    m=alpha.astype(np.float32)/255
    old=original.astype(np.float32)
    delta=(paint.astype(np.float32)-old)*m[:,:,None]
    premul=sample(delta,sx,sy)
    coverage=sample(m,sx,sy)
    if kind=="train":
        # Shallow distant water compresses colour and vertical contrast. Keep the painted
        # ripple flares and use existing blue body pixels to protect pale trim and doors.
        w=water.astype(np.float32)
        blue=easing(-1,25,w[:,:,0]-w[:,:,1])*easing(14,68,w[:,:,0]-w[:,:,2])
        premul=blur(premul,2.6,1.05)
        effective=(.42+.58*blue)*trans
        # B,G,R channel responses: warm paint is especially muted in the cyan reflection.
        applied=premul*np.float32([.54,.66,.58])[None,None,:]*effective[:,:,None]
    else:
        # Glass-to-room changes are applied as signed deltas under the local water colour.
        # Where the pane is fully reworked, compress the old fine vertical curtain marks.
        premul=blur(premul,2.15,1.05)
        coverage=blur(coverage,1.7,.9)
        mag=np.max(np.abs(premul),axis=2)
        w=water.astype(np.float32)
        green=easing(2,31,w[:,:,1]-w[:,:,0])*easing(-5,24,w[:,:,1]-w[:,:,2])
        gate=np.clip(1-green,0,1)
        wide=blur(w,3.5,.85)
        # Preserve old horizontal wave trails while clearing their unrelated vertical glass weave
        # inside an opened aperture. Muted surroundings keep the opening from reading as black.
        detail=(wide-w)*easing(12,80,mag)[:,:,None]*coverage[:,:,None]*.65
        response=premul*np.float32([.60,.67,.63])[None,None,:]+detail
        # New openings displace old curtain pleats. In substantially changed areas,
        # estimate the new reflected colour while retaining horizontal water modulation.
        new=blur(sample(paint,sx,sy),2.15,1.05).astype(np.float32)
        horizontal=np.clip(blur(w,8,.75)-blur(w,8,6),-25,25)
        optical=new*np.float32([.69,.68,.65])+np.float32([45,33,5])+horizontal*.62
        rebuild=.79*easing(18,69,mag)*coverage
        applied=(response*(1-rebuild[:,:,None])+(optical-w)*rebuild[:,:,None])*(trans*gate)[:,:,None]
        # In the opened part there is no longer curtain glass through which old pleats can show.
        # Rebuild the whole aperture from the actual upside-down room, including the gathered
        # cloth, then return only horizontally coherent strokes from the painted water.
        uu=np.clip(sx/(m.shape[1]-1),0,1)
        if name=="upper-left":
            open_part=1-easing(.485,.524,uu)
        elif name=="upper-right":
            open_part=1-easing(.596,.632,uu)
        else:
            open_part=easing(.438,.485,uu)
        open_part*=np.clip(coverage*1.05,0,1)*gate
        water_strokes=np.clip(blur(w,14,.7)-blur(w,14,7),-28,29)
        # Highest contrast crests receive only a horizontally filtered glint, so vertical
        # linen lines cannot leak into the room even where a wave interrupts the reflection.
        line=blur(w,19,1)-blur(w,19,9)
        glint=np.clip(line.mean(axis=2),0,24)[:,:,None]*np.float32([.42,.47,.42])
        room=blur(sample(paint,sx,sy),2.3,1.0).astype(np.float32)
        room=room*np.float32([.68,.68,.64])+np.float32([52,37,10])+water_strokes*.64+glint
        applied=applied*(1-open_part[:,:,None])+(room-w)*open_part[:,:,None]
    out=u8(water.astype(np.float32)+applied)
    # Everything outside the actual edited, water-filtered delta is pixel-identical.
    mask=np.any(out!=water,axis=2).astype(np.uint8)*255
    mask=cv2.dilate(mask,np.ones((3,5),np.uint8))
    ys,xs=np.where(mask>0)
    xx0,xx1=int(xs.min()),int(xs.max())+1
    yy0,yy1=int(ys.min()),int(ys.max())+1
    target=[x0+xx0,y0+yy0,x0+xx1,y0+yy1]
    layer_name=f"{kind}-{name}"
    cv2.imwrite(str(R/(layer_name+".png")),out[yy0:yy1,xx0:xx1],[cv2.IMWRITE_PNG_COMPRESSION,2])
    cv2.imwrite(str(R/(layer_name+"-mask.png")),mask[yy0:yy1,xx0:xx1])
    return {"image":layer_name+".png","mask":layer_name+"-mask.png","box":target}


def paste(img,box,art,mask):
    a,b,c,d=box
    m=mask.astype(np.float32)[:,:,None]/255
    img[b:d,a:c]=u8(art*m+img[b:d,a:c]*(1-m))


def main():
    base=cv2.imread(str(BASE)); records=[]
    working=base.copy()
    for kind in ("train","house"):
        for spec in patches(kind):
            records.append(project(base,spec,kind))
            _,box,art,mask=spec
            paste(working,box,art,mask)
    (R/"manifest.json").write_text(json.dumps(records,indent=2))
    for rec in records:
        paste(working,rec["box"],cv2.imread(str(R/rec["image"])),cv2.imread(str(R/rec["mask"]),0))
    for name,bbox,outw in [("train-integrated",(6610,1170,9810,2675),1350),
                           ("house-integrated",(12500,770,14250,3070),690),
                           ("overall",(0,0,15360,4320),1800)]:
        a,b,c,d=bbox
        view=cv2.resize(working[b:d,a:c],(outw,round((d-b)*outw/(c-a))),interpolation=cv2.INTER_AREA)
        cv2.imwrite(str(R/(name+".jpg")),view,[cv2.IMWRITE_JPEG_QUALITY,95])
    print(json.dumps(records),flush=True)


if __name__=="__main__":
    main()
