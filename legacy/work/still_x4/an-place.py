"""Register native animal repaints to the large print and cut local low-error joins."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

HERE = Path(__file__).resolve().parent
LZ = Image.Resampling.LANCZOS
POLICY = {
    'sq': {'origin': (2640, 0), 'ref': (760, 554), 'anchor': (397, 344),
           'gen_anchor': (396, 331), 'factor': 1.18,
           'inner': (270, 148, 510, 366), 'fade': (106, 88), 'torso': True,
           'seams': ((111, 206), (558, 653), (27, 78), (365, 410))},
    'ha': {'origin': (2600, 3020), 'ref': (752, 590), 'anchor': (354, 476),
           'gen_anchor': (354, 473), 'factor': 1.0,
           'inner': (197, 203, 595, 490), 'fade': (80, 55),
           'seams': ((109, 177), (620, 696), (139, 184), (498, 552))}
}

def smooth(x):
    t = max(0.0, min(1.0, x))
    return t*t*(3 - 2*t)

def register(native, base, cfg):
    w, h = base.size
    rw, rh = cfg['ref']
    rx, ry = w/rw, h/rh
    left, top, right, bottom = cfg['inner']
    dx, dy = cfg['fade']
    target, observed = cfg['anchor'], cfg['gen_anchor']
    factor = cfg['factor']
    def relocate(x, y):
        a, b = x/rx, y/ry
        if cfg.get('torso'):
            q = smooth(1-max(0,345-a,a-499)/41)*smooth(1-max(0,224-b,b-353)/32)
            a += q*(416+(a-416)/1.17-a)
            b += q*(345+(b-345)/1.08-b)
        outside_x = max(0, left - a, a - right)
        outside_y = max(0, top - b, b - bottom)
        t = smooth(1 - outside_x/dx) * smooth(1 - outside_y/dy)
        gen_x = (1-t)*a + t*(observed[0] + (a-target[0])/factor)
        gen_y = (1-t)*b + t*(observed[1] + (b-target[1])/factor)
        return gen_x*native.width/rw, gen_y*native.height/rh
    mesh = []
    for y in range(0, h, 32):
        for x in range(0, w, 32):
            r, b = min(w, x+32), min(h, y+32)
            vertices = (*relocate(x,y), *relocate(x,b), *relocate(r,b), *relocate(r,y))
            mesh.append(((x,y,r,b), vertices))
    return native.transform((w,h), Image.Transform.MESH, mesh, Image.Resampling.BICUBIC)

def distance(im1, im2):
    def arr(im,r):
        if r:
            im=im.filter(ImageFilter.GaussianBlur(r))
        return np.asarray(im,dtype=np.float32)
    cost = np.zeros((im1.height,im1.width),np.float32)
    for r, w in [(0,.35),(2,.45),(6,.2)]:
        cost += w*np.mean(np.abs(arr(im1,r)-arr(im2,r)), axis=2)
    return cost

def line(cost, start, end):
    c = cost[:,start:end+1]
    rows, cols = c.shape
    previous = c[0].copy()
    backwards = np.zeros((rows,cols),np.int8)
    for i in range(1,rows):
        choices = np.stack((np.r_[1e7,previous[:-1]]+2.7,
                             previous, np.r_[previous[1:],1e7]+2.7))
        step = np.argmin(choices,axis=0)
        backwards[i] = step-1
        previous = c[i]+np.min(choices,axis=0)
    seam = np.zeros(rows,np.int32)
    seam[-1] = np.argmin(previous)
    for i in range(rows-1, 0, -1):
        seam[i-1] = seam[i]+backwards[i,seam[i]]
    return seam+start

def prepare(name,cfg):
    with Image.open(HERE/f'an-{name}-source.png') as src:
        original=src.convert('RGB')
    with Image.open(HERE/f'an-{name}-run1.png') as src:
        painting=register(src.convert('RGB'),original,cfg)
    ref=cfg['ref']
    cost=distance(original.resize(ref,LZ),painting.resize(ref,LZ))
    left,right,top,bottom=cfg['seams']
    yl,yr=line(cost,*left),line(cost,*right)
    xt,xb=line(cost.T,*top),line(cost.T,*bottom)
    xs,ys=np.meshgrid(np.arange(ref[0]),np.arange(ref[1]))
    mask=(xs>=yl[:,None]) & (xs<=yr[:,None]) & (ys>=xt) & (ys<=xb)
    cut=Image.fromarray(np.uint8(mask)*255).resize(original.size,LZ)
    # Transition in brush density over a broad area, preserving leaf and bark edges at the cut.
    old,new=original,painting
    accumulated=np.zeros((original.height,original.width,3),np.float32)
    for radius,transition in [(2.0,10.0),(7.5,8.0),(19.0,10.5),(0.0,15.0)]:
        m=np.asarray(cut.filter(ImageFilter.GaussianBlur(transition)),np.float32)[:,:,None]/255
        if radius:
            old_blur=original.filter(ImageFilter.GaussianBlur(radius))
            new_blur=painting.filter(ImageFilter.GaussianBlur(radius))
            channel_old=np.asarray(old,np.float32)-np.asarray(old_blur,np.float32)
            channel_new=np.asarray(new,np.float32)-np.asarray(new_blur,np.float32)
            old,new=old_blur,new_blur
        else:
            channel_old,channel_new=np.asarray(old,np.float32),np.asarray(new,np.float32)
        accumulated+=channel_old + m*(channel_new-channel_old)
    proof=Image.fromarray(np.clip(np.rint(accumulated),0,255).astype('uint8'))
    alpha=cut.filter(ImageFilter.GaussianBlur(18)).point(lambda v:min(255,60*v)).filter(ImageFilter.GaussianBlur(2))
    patch_box=alpha.getbbox()
    imgpath=f'work/still_x4/an-{name}-patch.png'
    maskpath=f'work/still_x4/an-{name}-opacity.png'
    proof.crop(patch_box).save(HERE/Path(imgpath).name)
    alpha.crop(patch_box).save(HERE/Path(maskpath).name)
    proof=Image.composite(proof,original,alpha)
    proof.resize(ref,LZ).save(HERE/f'an-{name}-proof.jpg',quality=95)
    ox,oy=cfg['origin']
    return {'image':imgpath,'mask':maskpath,'box':[ox+patch_box[0],oy+patch_box[1],ox+patch_box[2],oy+patch_box[3]]}

if __name__=='__main__':
    records=[prepare(name,cfg) for name,cfg in POLICY.items()]
    (HERE/'an-matte-preview.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    print(records)
