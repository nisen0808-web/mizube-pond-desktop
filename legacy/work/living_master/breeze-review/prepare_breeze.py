"""Bake two small, periodic displacements from the final painted pixels, with fixed sash edges."""
from pathlib import Path
import json
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

WORK=Path(__file__).resolve().parents[1]
HERE=WORK/'breeze-review'
DEST=WORK/'pkg'/'breeze'
FRAMES=256
COLS=16
PAD=2

specs=[
    dict(name='upstairs',origin=(13480,850),box=(119,88,243,168),
         support=[(126,149),(137,137),(156,130),(180,124),(199,114),(217,101),
                  (229,90),(238,98),(238,125),(228,144),(222,162),(183,166),
                  (153,167),(144,157),(129,163),(123,161)]),
    dict(name='downstairs',origin=(13299,1340),box=(5,136,71,286),
         support=[(8,142),(25,144),(28,160),(33,187),(37,208),(43,231),
                  (53,251),(59,265),(45,275),(32,281),(18,285),(8,283),
                  (8,244),(10,216),(9,174)])
]

def smooth(a,l,r):
    v=np.clip((a-l)/(r-l),0,1)
    return v*v*(3-2*v)

def fixed_line(a,center,core,falloff):
    return smooth(np.abs(a-center),core,core+falloff)

def cubic_weights(t):
    tt=t*t
    ttt=tt*t
    return [-.5*t+tt-.5*ttt,1-2.5*tt+1.5*ttt,.5*t+2*tt-1.5*ttt,-.5*tt+.5*ttt]

def sample_float(picture,x,y):
    ix,iy=np.floor(x).astype(int),np.floor(y).astype(int)
    ax,ay=cubic_weights(x-ix),cubic_weights(y-iy)
    h,w=picture.shape[:2]
    c=np.zeros_like(picture,dtype=np.float32)
    for j in range(4):
        py=np.clip(iy+j-1,0,h-1)
        row=np.zeros_like(c)
        for i in range(4):
            row+=picture[py,np.clip(ix+i-1,0,w-1)]*ax[i][:,:,None]
        c+=row*ay[j][:,:,None]
    return c

def encode_rgb(c):
    return np.uint8(np.clip(c+.5,0,255))

def separate_veil(pixels,x,y):
    # The translucent fabric includes the wooden sash behind it. Hold that sash rigid by
    # subtracting a reconstruction from the painting's own adjacent clear columns/rows.
    upper=[(126,153),(132,153),(135,150),(139,147.2),(145,144.5),(151,141.2),(160,138.1),
           (168,135.7),(180,132),(190,128),(202,120.5),(212,112),(222,101),(231,94),(243,90)]
    lower=[(126,155),(132,154.5),(136,152),(139,149.9),(143,150.2),(145,152),(148,156.4),
           (151,160.5),(155.5,164.4),(160,165.3),(174,164.6),(205,163),(224,162),(243,155)]
    def interp(curve):
        xx,yy=np.array(curve).T
        return np.interp(x,xx,yy).astype(np.float32)
    top,bottom=interp(upper),interp(lower)
    mask=(smooth(x,127,130)*smooth(y,top-6,top-3.3)*(1-smooth(y,bottom+1.5,bottom+4.4)))
    rail=167.2-(x-120)*.031
    mask*=1-smooth(y,rail-1.5,rail-.15)
    mask*=1-smooth(x,229,240)
    h,w=pixels.shape[:2]
    sy,sx=np.indices((h,w))
    col=np.zeros_like(pixels)
    for offset in (3,4,5,6,7,8):
        row=np.clip(np.rint(top-88-offset).astype(int),0,h-1)
        col+=pixels[row,sx]/6.0
    # The short horizontal shelf on the left is visible all the way to the window frame.
    shelf=np.mean(pixels[:,3:11],axis=1)[:,None,:]
    split=smooth(x,147.5,150.5)[:,:,None]
    estimate=(1-split)*shelf+split*col
    amount=mask[:,:,None]
    resid=(pixels-estimate)*amount
    background=pixels-resid
    density=(.36+.24*np.minimum(1,np.mean(np.abs(pixels-estimate),axis=2)/96))*mask
    density=density[:,:,None]
    premult=np.concatenate([resid+background*density,density],axis=2)
    return background,premult,1-smooth(y,rail-1.5,rail-.15)

def displacement(name,x,y,support,p):
    p=p%(2*math.pi)
    if name=='upstairs':
        # Falloff measured down the hem from the still tie and along the little curled free corner.
        distance=np.clip((233-x)/98,0,1)
        fall=smooth(distance,0,1)
        wave=.63*np.sin(5*p)+.25*np.sin(3*p)+.12*np.sin(9*p)
        curl=.48*(np.sin(7*p-1.1*distance)+np.sin(1.1*distance))+.2*np.sin(4*p)
        # Positive gust opens into the room. The ledge occludes the hem as it settles back.
        lift=wave*(.75+.25*np.tanh(3*wave))
        dx=fall*(-3.9*wave-1.2*curl)
        dy=fall*(-5.8*lift-1.4*curl)
    else:
        distance=np.clip((y-141)/126,0,1)
        fall=distance**1.55*support
        # A heavier curtain behind a different sash answers each change in wind more slowly.
        wave=.60*np.sin(5*p)-.24*np.sin(2*p)+.16*np.sin(3*p)
        curl=.46*(np.sin(5*p-.95*distance)+np.sin(.95*distance))-.22*np.sin(6*p)
        dx=fall*(4.8*wave+1.35*curl)
        dy=fall*(-2.1*wave*(.64+.36*np.tanh(3*wave))-.75*curl)*smooth(y,215,234)
        # Guard the sill, the fixed jamb, and the metal crossbar in front of the original fabric.
        rail=fixed_line(y,198.1,3.9,4.2)
        jamb=smooth(x,9.8,18.5)
        sill=1-smooth(y,279.2,285)
        dx*=rail*jamb*sill
        dy*=rail*jamb*sill
    return dx.astype(np.float32),dy.astype(np.float32)

def bake(source,spec):
    name=spec['name']
    ox,oy=spec['origin']
    x0,y0,x1,y1=spec['box']
    box=(ox+x0,oy+y0,ox+x1,oy+y1)
    patch=source.crop(box).convert('RGB')
    pixels=np.asarray(patch,np.float32)
    w,h=patch.size
    small=Image.new('L',(w,h))
    ImageDraw.Draw(small).polygon([(x-x0,y-y0) for x,y in spec['support']],fill=255)
    support=np.asarray(small.filter(ImageFilter.GaussianBlur(3)),np.float32)/255
    yy,xx=np.indices((h,w),dtype=np.float32)
    # A transparent margin stays exactly on the existing base even at shallow zooms.
    edge=np.minimum.reduce([xx,yy,w-1-xx,h-1-yy])
    support*=smooth(edge,0,4)
    alpha=np.uint8(np.rint(255*smooth(support,0,.58)))
    separated=separate_veil(pixels,xx+x0,yy+y0) if name=='upstairs' else None
    def current(dx,dy):
        if separated is None:
            return encode_rgb(sample_float(pixels,xx-dx,yy-dy))
        bg,cloth,front=separated
        warped=sample_float(cloth,xx-dx,yy-dy)
        face=bg*(1-np.clip(warped[:,:,3:],0,1))+warped[:,:,:3]
        return encode_rgb(pixels+(face-pixels)*front[:,:,None])
    tilew,tileh=w+2*PAD,h+2*PAD
    sheet=Image.new('RGBA',(COLS*tilew,(FRAMES//COLS)*tileh))
    amplitudes=[]
    snapshots={}
    for i in range(FRAMES):
        p=2*math.pi*i/FRAMES
        dx,dy=displacement(name,xx+x0,yy+y0,support,p)
        amplitudes.append([float(np.max(np.hypot(dx,dy))),float(np.max(np.abs(dx))),float(np.max(np.abs(dy)))])
        rgb=current(dx,dy)
        if i==0:
            assert np.array_equal(rgb,np.asarray(patch))
        arr=np.dstack([rgb,alpha])
        # Tidy fully-transparent colors before lossless compression.
        arr[alpha==0]=0
        tile=Image.fromarray(np.pad(arr,((PAD,PAD),(PAD,PAD),(0,0)),mode='edge'),'RGBA')
        sheet.paste(tile,((i%COLS)*tilew,(i//COLS)*tileh))
        if i in (0,11,57,86,135,215,255):
            snapshots[i]=Image.composite(Image.fromarray(rgb),patch,Image.fromarray(alpha))
    best=int(np.argmax(np.asarray(amplitudes)[:,0]))
    dx,dy=displacement(name,xx+x0,yy+y0,support,2*math.pi*best/FRAMES)
    peak=Image.composite(Image.fromarray(current(dx,dy)),patch,Image.fromarray(alpha))
    lip=np.abs(np.asarray(peak,dtype=int)-np.asarray(patch,dtype=int)).max(axis=2)
    assert lip.max()>18 and np.array_equal(np.asarray(peak)[alpha==0],np.asarray(patch)[alpha==0])
    sheet.save(DEST/f'{name}.webp',lossless=True,method=4)
    proof=Image.new('RGB',(2*w,h))
    proof.paste(patch,(0,0));proof.paste(peak,(w,0))
    proof.resize((proof.width*3,proof.height*3),Image.Resampling.LANCZOS).save(HERE/f'{name}-rest-and-peak.jpg',quality=95)
    dx0,dy0=displacement(name,xx+x0,yy+y0,support,2*math.pi)
    assert np.max(np.abs(dx0))+np.max(np.abs(dy0))<1e-9
    return {'name':name,'box':box,'tile':[tilew,tileh],'frames':FRAMES,
            'peak_frame':best,'peak_dxy':np.round(np.max(amplitudes,axis=0),2).tolist(),
            'peak_changed_px':int(np.sum(lip>2)),'file_bytes':(DEST/f'{name}.webp').stat().st_size}

if __name__=='__main__':
    DEST.mkdir(parents=True,exist_ok=True)
    with Image.open(WORK/'native.png') as source:
        results=[bake(source,s) for s in specs]
    (HERE/'bake.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
    print(json.dumps(results,indent=2))
