"""Replace only the meadow formerly occupied by the hare using the registered empty art and grass samples."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE=Path(__file__).resolve().parent
WORK=HERE.parents[2]
PROJECT=WORK.parent.parent
OUTPUT=WORK/'living2/new/mammals/rabbit'
BOX=(2780,3230,3600,3865)
LAND=(1950,2745,4450,3990)
R=Image.Resampling
np.random.seed(81)

def softstep(x):
    t=np.clip(x,0,1)
    return t*t*(3-2*t)

def pil(a):
    return Image.fromarray(np.rint(np.clip(a,0,255)).astype('uint8'))

def blur(a,n):
    return np.asarray(pil(a).filter(ImageFilter.GaussianBlur(n)),np.float32)

def coverage():
    # Vertices in the proportionally reduced 1300x970 source inspection.
    points=[(216,396),(220,382),(237,376),(240,354),(249,326),(264,309),(287,292),
            (319,282),(344,280),(369,284),(398,285),(396,278),(405,268),(420,270),
            (449,283),(471,299),(471,274),(469,246),(474,223),(480,212),(490,209),
            (503,216),(513,237),(521,265),(526,298),(528,331),(539,346),(548,356),
            (559,381),(562,400),(574,406),(578,427),(570,440),(554,447),(526,450),
            (500,446),(481,454),(450,457),(431,463),(376,465),(341,464),(314,465),
            (280,463),(259,454),(248,442),(225,432),(214,419)]
    xy=[(round(2550+x/0.6-BOX[0]),round(3000+y/0.6-BOX[1])) for x,y in points]
    mask=Image.new('L',(BOX[2]-BOX[0],BOX[3]-BOX[1]))
    ImageDraw.Draw(mask).polygon(xy,fill=255)
    return mask

def seam(distance):
    h,w=distance.shape
    curve=np.empty(h,dtype=int); prev=distance[0]
    steps=np.zeros((h,w),np.int8)
    for y in range(1,h):
        choices=np.stack([np.r_[1e8,prev[:-1]]+1.3,prev,np.r_[prev[1:],1e8]+1.3])
        steps[y]=choices.argmin(0)-1
        prev=distance[y]+choices.min(0)
    curve[-1]=prev.argmin()
    for y in range(h-1,0,-1):curve[y-1]=curve[y]+steps[y,curve[y]]
    return curve

def weave(sample,target,mask):
    edge,step=108,72
    samples=np.asarray(sample,np.float32)
    source=blur(samples,6)
    targetlow=blur(target,7)
    h,w=target.shape[:2]
    idx=np.array([8,21,37,53,69,85,100])
    ys,xs=np.meshgrid(np.arange(10,source.shape[0]-edge,16),np.arange(10,source.shape[1]-edge,16),indexing='ij')
    ys,xs=ys.ravel(),xs.ravel()
    # Prefer nearby grass with the same brush scale. Skip the old rabbit, roots, and pond.
    X,Y=xs+LAND[0]+edge/2,ys+LAND[1]+edge/2
    blocked=(X>2840)&(X<3555)&(Y>3280)&(Y<3835)
    inside=(Y>2940)&(Y<3865)&(X>2330)&(X<4275)&(Y>3210-.15*(X-2600))
    ok=inside&~blocked
    ys,xs=ys[ok],xs[ok]
    samples_descr=source[ys[:,None,None]+idx[None,:,None],xs[:,None,None]+idx[None,None,:]]
    weights=np.array([.37,.48,.15],np.float32)
    pale=(samples_descr[:,:,:,0]>221)&(samples_descr[:,:,:,2]>133)
    rock=(samples_descr[:,:,:,0]-samples_descr[:,:,:,1]>12)
    ok=(pale.mean((1,2))<.12)&(rock.mean((1,2))<.055)
    ys,xs,samples_descr=ys[ok],xs[ok],samples_descr[ok]
    out=target.copy(); hits=np.zeros(len(xs))
    # Reserve minimum-energy overlap cuts for the most visible brush edges.
    for y in range(0,h,step):
        sy=min(y,h-edge)
        for x in range(0,w,step):
            sx=min(x,w-edge)
            if mask[sy:sy+edge,sx:sx+edge].max()<.002:continue
            descriptor=targetlow[sy+idx[:,None],sx+idx[None,:]]
            cost=(np.abs(samples_descr-descriptor)*weights).sum(3).mean((1,2))
            cost+=.005*np.abs(ys+LAND[1]-(sy+BOX[1]))+hits*4
            # Also compare painted overlap of previously placed patches.
            mode=np.zeros((len(idx),len(idx)),bool)
            if sy:mode[:2,:]=True
            if sx:mode[:,:2]=True
            if mode.any():
                old=out[sy+idx[:,None],sx+idx[None,:]]
                cost+=.29*(np.abs(samples_descr[:,mode]-old[mode])*weights).sum(2).mean(1)
            k=int(np.argmin(cost))
            hits+=np.exp(-((xs-xs[k])**2+(ys-ys[k])**2)/(2*78**2))
            block=samples[ys[k]:ys[k]+edge,xs[k]:xs[k]+edge]
            before=out[sy:sy+edge,sx:sx+edge]
            md=(np.abs(block-before)*weights).sum(2)
            contour=np.ones((edge,edge),bool)
            if sy:
                path=seam(md[:edge-step,:].T)
                contour&=np.arange(edge)[:,None]>=path[None,:]
            if sx:
                path=seam(md[:,:edge-step])
                contour&=np.arange(edge)[None,:]>=path[:,None]
            m=np.asarray(Image.fromarray(np.uint8(contour)*255).filter(ImageFilter.GaussianBlur(2.4)),np.float32)/255
            out[sy:sy+edge,sx:sx+edge]=block*m[:,:,None]+before*(1-m[:,:,None])
    return out

def main():
    src=Image.open(WORK/'native.png')
    orig=src.crop(BOX).convert('RGB')
    body=coverage()
    # The matte is fully opaque well beyond the old fur and contact shadow.
    alpha=body.filter(ImageFilter.MaxFilter(31)).filter(ImageFilter.GaussianBlur(14))
    bw=np.asarray(alpha,np.float32)/255
    old=Image.open(PROJECT/'art_day/plate-detail.jpg')
    coords=tuple(c*old.width/15360 if i%2==0 else c*old.height/4320 for i,c in enumerate(BOX))
    guide=np.array(old.resize(orig.size,R.LANCZOS,box=coords),np.float32)
    current=np.asarray(orig,np.float32)
    stable=(bw<.005)
    # Match both shaded and sunny colors to the finished print, not the earlier low-res print.
    for channel in range(3):
        x=np.percentile(guide[:,:,channel][stable],np.arange(1,100,4))
        y=np.percentile(current[:,:,channel][stable],np.arange(1,100,4))
        guide[:,:,channel]=np.interp(guide[:,:,channel],x,y)
    guide=guide+.7*(guide-blur(guide,4))
    broad=body.filter(ImageFilter.MaxFilter(67)).filter(ImageFilter.GaussianBlur(21))
    use=np.asarray(broad,np.float32)[:,:,None]/255
    target=current*(1-use)+guide*use
    quilt=weave(src.crop(LAND),target,bw)
    er=quilt-blur(quilt,7)
    low=blur(quilt,18)
    strength=np.asarray(Image.fromarray(np.uint8(bw*255)).filter(ImageFilter.GaussianBlur(12)),np.float32)[:,:,None]/255
    # Keep most of each actual sample inside the concealed grass, while bringing its broad light into register.
    native=quilt+np.clip(blur(guide,18)-low,-33,33)*.58
    guideFine=guide+np.clip(er,-34,34)*.73
    result=native*.75+guideFine*.25
    after=Image.composite(pil(result),orig,alpha)
    OUTPUT.mkdir(parents=True,exist_ok=True)
    l,t,r,b=alpha.getbbox()
    final=pil(result).crop((l,t,r,b));final.putalpha(alpha.crop((l,t,r,b)))
    final.save(OUTPUT/'grass.png',compress_level=6)
    record={'x':BOX[0]+l,'y':BOX[1]+t,'width':r-l,'height':b-t}
    (HERE/'grass.json').write_text(json.dumps(record),encoding='utf-8')
    after.save(HERE/'clean-native.png')
    proof=Image.new('RGB',(orig.width*2,orig.height));proof.paste(orig,(0,0));proof.paste(after,(orig.width,0))
    proof.thumbnail((980,500),R.LANCZOS);proof.save(HERE/'proof.jpg',quality=95)
    after.resize((635,490),R.LANCZOS).save(HERE/'empty-close.jpg',quality=93)
    print(record)

if __name__=='__main__':main()
