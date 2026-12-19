"""Extract and articulate the actual native koi; reconstruct the exposed pond with nearby source water."""
from pathlib import Path
import json
import cv2
import numpy as np
from PIL import Image,ImageFilter,ImageChops,ImageDraw
HERE=Path(__file__).resolve().parent
PKG=HERE/'pkg/fish'; QA=HERE/'fishqa'
Image.MAX_IMAGE_PIXELS=None
SPEC=[
  {'region':[8220,3620,8910,4080],'head':(227,292),'tail':(603,122),
   'outline':[(218,294),(226,277),(235,258),(255,239),(277,220),(306,205),(344,184),(355,166),(372,150),(391,137),(406,130),(412,135),(412,151),(400,167),(432,164),(478,160),(511,157),(531,152),(554,133),(577,113),(605,100),(634,90),(637,95),(619,119),(605,141),(595,159),(604,171),(626,188),(632,196),(621,199),(590,195),(564,189),(537,184),(521,190),(488,218),(486,220),(499,223),(506,232),(497,239),(480,248),(464,240),(455,239),(421,265),(396,276),(416,285),(432,298),(431,307),(415,312),(386,312),(363,309),(347,308),(339,299),(331,295),(314,301),(272,309),(243,313),(225,309)]},
  {'region':[9260,3700,9900,4170],'head':(125,346),'tail':(485,191),
   'outline':[(115,347),(120,329),(136,308),(155,290),(184,272),(213,257),(235,247),(244,225),(257,211),(269,204),(282,199),(287,204),(295,227),(322,227),(349,224),(383,219),(410,216),(427,203),(447,185),(465,173),(487,163),(514,155),(518,159),(498,185),(477,211),(465,224),(490,235),(508,249),(517,258),(511,264),(486,266),(460,264),(432,257),(410,249),(399,251),(371,272),(367,277),(382,281),(387,291),(374,295),(360,290),(350,288),(312,315),(288,330),(300,334),(314,343),(320,352),(314,358),(303,360),(286,354),(270,352),(253,351),(239,344),(229,341),(211,348),(176,356),(150,364),(140,368),(130,363),(120,358)]}
]
N_FRAMES=32
ATLAS_COLS=8
PAD=32
RNG=np.random.default_rng(44)
def arr(im):return np.asarray(im).copy()
def extract_mask(rgb,spec):
    h,w=rgb.shape[:2]
    hard=np.zeros((h,w),np.uint8);cv2.fillPoly(hard,[np.array(spec['outline'],np.int32)],255)
    kernel=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17))
    inner=cv2.erode(hard,kernel)>0; outer=cv2.dilate(hard,kernel)>0
    initial=np.zeros((h,w),np.uint8)
    initial[outer]=cv2.GC_PR_BGD;initial[hard>0]=cv2.GC_PR_FGD;initial[inner]=cv2.GC_FGD
    a=np.zeros((1,65),np.float64);b=a.copy()
    cv2.setRNGSeed(34)
    cv2.grabCut(cv2.cvtColor(rgb,cv2.COLOR_RGB2BGR),initial,None,a,b,4,cv2.GC_INIT_WITH_MASK)
    shape=np.where((initial==cv2.GC_FGD)|(initial==cv2.GC_PR_FGD),255,0).astype(np.uint8)
    contours=cv2.findContours(shape,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)[0]
    clean=np.zeros_like(shape);cv2.drawContours(clean,[max(contours,key=cv2.contourArea)],0,255,cv2.FILLED)
    return cv2.GaussianBlur(clean,(7,7),1.05)
def softmask(mask):
    hard=np.where(mask>2,255,0).astype(np.uint8)
    def dilate(n):return cv2.dilate(hard,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(n,n)))
    full=dilate(27)
    bound=dilate(63)
    soft=cv2.GaussianBlur(dilate(43),(33,33),5)
    return full,bound,np.maximum(soft,full)
def repaint(water,rgb,mask,other,fbox,offset):
    h,w=mask.shape;x,y=fbox[:2]
    inside=np.where(mask>128)
    mx,my=float(np.mean(inside[1])),float(np.mean(inside[0]))
    heavy,limit,alpha=softmask(mask)
    rings=(cv2.dilate(limit,np.ones((11,11),np.uint8))>0)&(heavy==0)
    points=np.column_stack(np.where(rings))[::20]
    py,px=points.T
    source_rgb=rgb[py,px].astype(np.float32)
    ex=[];xoff,yoff=offset
    for dy in range(-230,231,14):
        for dx in range(-1050,1051,14):
            if not (0<=y-yoff+dy and y-yoff+dy+h<=water.shape[0] and 0<=x-xoff+dx and x-xoff+dx+w<=water.shape[1]): continue
            # None of the donor area covering this silhouette may contain either original fish.
            if any((abs(x+dx+mx-ox)<450 and abs(y+dy+my-oy)<200) for ox,oy in other):continue
            b=water[y-yoff+dy+py,x-xoff+dx+px].astype(np.float32)
            shift=b.mean(axis=0)-source_rgb.mean(axis=0)
            cost=float(np.mean(np.minimum((source_rgb-(b-shift))**2,900)))+.10*float(np.dot(shift,shift))+.001*(abs(dx)+2*abs(dy))
            ex.append((cost,dx,dy))
    best=min(ex);_,dx,dy=best
    donor=water[y-yoff+dy:y-yoff+dy+h,x-xoff+dx:x-xoff+dx+w].copy()
    # Poisson stitch retains coherent ripple detail from a single uninterrupted section of the same pond.
    xx,yy,ww,hh=cv2.boundingRect(limit)
    fixed=cv2.seamlessClone(donor,rgb,limit,(xx+ww//2,yy+hh//2),cv2.NORMAL_CLONE)
    return fixed,alpha,[dx,dy]
def atlas(sprite,head,tail):
    h,w=sprite.shape[:2]; yy,xx=np.mgrid[:h,:w].astype(np.float32)
    axis=np.float32(tail)-np.float32(head); length=np.linalg.norm(axis);axis/=length
    nx,ny=-axis[1],axis[0]
    along=(xx-head[0])*axis[0]+(yy-head[1])*axis[1]
    s=np.clip(along/length,0,1.13)
    k=np.clip((s-.19)/.84,0,1.12)
    envelope=k*k*(3-2*np.minimum(k,1))
    # Opposing body and tail curvature: the slender peduncle leads each tail tip,
    # while the head and eyes hold their authored shape and direction.
    phase=2.85*s
    gain=length*.085*envelope
    premul=sprite.astype(np.float32);premul[:,:,:3]*=premul[:,:,3:4]/255
    out=Image.new('RGBA',(w*ATLAS_COLS,h*(N_FRAMES//ATLAS_COLS)))
    for i in range(N_FRAMES):
        if i==0:im=Image.fromarray(sprite)
        else:
            t=i*2*np.pi/N_FRAMES
            d=gain*(np.sin(t)*np.cos(phase)+.50*(np.cos(t)-1)*np.sin(phase))
            warped=cv2.remap(premul,xx-d*nx,yy-d*ny,cv2.INTER_LINEAR)
            warped[:,:,:3]*=255/np.maximum(warped[:,:,3:4],.001)
            im=Image.fromarray(np.rint(warped).clip(0,255).astype('uint8'))
        out.paste(im,(i%ATLAS_COLS*w,i//ATLAS_COLS*h))
    return out
if __name__=='__main__':
    cv2.setNumThreads(3);PKG.mkdir(parents=True,exist_ok=True);QA.mkdir(parents=True,exist_ok=True)
    native=Image.open(HERE/'native.png').convert('RGB'); water_box=(7100,3150,11100,4320);water=arr(native.crop(water_box))
    anchors=[(s['region'][0]+float(np.mean(np.array(s['outline'])[:,0])),s['region'][1]+float(np.mean(np.array(s['outline'])[:,1]))) for s in SPEC]
    records=[]
    for i,spec in enumerate(SPEC):
        box=spec['region'];rgb=arr(native.crop(box));mask=extract_mask(rgb,spec); fixed,clean,shift=repaint(water,rgb,mask,anchors,box,water_box[:2])
        area=Image.fromarray(fixed);area.putalpha(Image.fromarray(clean));area.save(PKG/f'water-{i}.png',optimize=True)
        xx,yy,ww,hh=cv2.boundingRect(mask);l,t=xx-PAD,yy-PAD;r,b=xx+ww+PAD,yy+hh+PAD
        # Edge colour unmixing: when a translucent fin is moved it carries its own painted colour
        # without a strip of the original caustic. The original matte is retained as the shape.
        a=mask.astype(np.float32)[:,:,None]/255.0
        col=np.where(a>0,np.clip((rgb.astype(np.float32)-fixed.astype(np.float32)*(1-a))/np.maximum(a,.001),0,255),0).astype(np.uint8)
        sprite=np.dstack([col,mask])[t:b,l:r];head=(spec['head'][0]-l,spec['head'][1]-t);tail=(spec['tail'][0]-l,spec['tail'][1]-t)
        fish=atlas(sprite,head,tail);fish.save(PKG/f'koi-{i}.png',compress_level=4)
        Image.fromarray(mask).save(QA/f'matte{i}.png')
        preview=native.crop(box);preview.paste(area,(0,0),area);preview.save(QA/f'clear{i}.jpg',quality=95)
        posed=Image.fromarray(sprite);preview.paste(posed,(l,t),posed);preview.save(QA/f'first{i}.jpg',quality=95)
        record={'clear':box,'sprite':[box[0]+l,box[1]+t,box[0]+r,box[1]+b],'donor':shift}
        print(record,flush=True);records.append(record)
    (QA/'measurements.json').write_text(json.dumps(records,indent=2))

