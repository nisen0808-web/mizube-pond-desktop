"""Occasional swivel of one ear. All visible fur/grass comes from the accepted master."""
from pathlib import Path
import json, math, sys
import numpy as np
from PIL import Image, ImageChops, ImageFilter

HERE=Path(__file__).resolve().parent
WORK=HERE.parent
sys.path.insert(0,str(WORK/'breeze-review'))
from prepare_breeze import sample_float, smooth, encode_rgb

ORIGIN=(3210,3270)
LOCAL=(99,65,229,272)
W,H=LOCAL[2]-LOCAL[0],LOCAL[3]-LOCAL[1]
BOX=tuple(ORIGIN[i%2]+v for i,v in enumerate(LOCAL))
DEST=WORK/'pkg'/'shorelife'
FRAMES=49
PAD=2

def shape(p,xx,yy):
    # Identify the continuous, pinkish-brown ear against the actual cel-painted green grass.
    data=[(82,149,149),(86,148,153),(90,143,158),(100,138,168),(120,135,178),
          (145,133,187),(170,133,196),(198,138,202),(215,144,205),
          (235,150,209),(254,156,211),(271,163,214)]
    lines=np.asarray(data)
    left=np.interp(yy,lines[:,0],lines[:,1])
    right=np.interp(yy,lines[:,0],lines[:,2])
    inside=(xx>left-8)&(xx<right+8)&(yy>82)&(p[:,:,0]-p[:,:,1]>-12)
    m=np.zeros_like(inside)
    for row in range(H):
        hits=np.flatnonzero(inside[row])
        if hits.size:
            m[row,hits[0]:hits[-1]+1]=True
    return Image.fromarray(m.astype('uint8')*255).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(.9))

def main():
    with Image.open(WORK/'native.png') as im:
        reference=im.crop(BOX).convert('RGB')
    pixels=np.asarray(reference,np.float32)
    yy,xx=np.indices((H,W),dtype=np.float32)
    x=xx+LOCAL[0]; y=yy+LOCAL[1]
    root_x,root_y=178.,285.
    mobility=1-smooth(y,179,262)
    base=shape(pixels,x,y)
    base_arr=np.asarray(base,dtype=np.float32)
    pack=np.dstack((pixels,base_arr))
    sheet=Image.new('RGBA',((W+2*PAD)*7,(H+2*PAD)*7))
    peaks={}
    for i in range(FRAMES):
        value=(i-24)/24
        ang=value*math.radians(4.0)*mobility
        ca,sa=np.cos(ang),np.sin(ang)
        sx=root_x + ca*(x-root_x)+sa*(y-root_y)-LOCAL[0]
        sy=root_y - sa*(x-root_x)+ca*(y-root_y)-LOCAL[1]
        got=sample_float(pack,sx,sy)
        # Cover only the union of the former and current silhouette. Newly visible grass
        # is sampled immediately beside the original ear; surrounding stems stay fixed.
        weight=np.maximum(base_arr, np.clip(got[:,:,3],0,255))
        weight*=1-smooth(y,248,265)
        weight*=smooth(np.minimum.reduce([xx,yy,W-1-xx,H-1-yy]),0,3)
        alpha=Image.fromarray(np.rint(weight).astype('uint8'))
        frame=Image.fromarray(encode_rgb(got[:,:,:3]))
        composite=Image.composite(frame,reference,alpha)
        if i==24:
            assert ImageChops.difference(composite,reference).getbbox() is None
        region=ImageChops.difference(composite,reference).getbbox()
        if i in (0,24,48):
            peaks[i]=composite
        if i in (0,48): print(i,'changed',region)
        rgba=np.dstack([np.asarray(frame),np.asarray(alpha)])
        rgba[np.asarray(alpha)==0]=0
        tile=Image.fromarray(np.pad(rgba,((PAD,PAD),(PAD,PAD),(0,0)),mode='edge'))
        sheet.paste(tile,((i%7)*(W+2*PAD),(i//7)*(H+2*PAD)))
    DEST.mkdir(parents=True,exist_ok=True)
    sheet.save(DEST/'ear.webp',lossless=True,method=4)
    check=Image.new('RGB',(W*3,H))
    for n,i in enumerate((0,24,48)):
        check.paste(peaks[i],(W*n,0))
    check.resize((W*4,H*4//3),Image.Resampling.LANCZOS).save(HERE/'swivel-check.jpg',quality=95)
    print('full crop',BOX,W,H,'atlas',sheet.size,'bytes',(DEST/'ear.webp').stat().st_size)

if __name__=='__main__':
    main()
