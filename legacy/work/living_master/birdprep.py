"""Prepare the cleared sky and articulated wing frames from the six native painted cutouts."""
import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageChops, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
SPRITES = ROOT / 'work/daylight_details/birds/manifest.json'
DEST = HERE / 'pkg/birds'
# Shoulder shared by both individual wings, followed by two wing tip coordinates
# and angular half width as seen from above or beneath, for each painted pose.
WINGS = [
    ((.65,.58),[(.38,.01,.46,1),(.85,.98,.56,-1)]),
    ((.21,.43),[(.985,.01,.42,1),(.27,.97,.50,-1)]),
    ((.70,.21),[(.35,.985,.53,-1)]),
    ((.34,.54),[(.20,.01,.47,1),(.985,.62,.49,-1)]),
    ((.28,.23),[(.34,.97,.44,-1),(.66,.91,.49,1)]),
    ((.67,.61),[(.985,.015,.40,1),(.015,.985,.32,-1)]),
]
GRID, NEUTRAL, MARGIN = 5, 12, 12
Image.MAX_IMAGE_PIXELS = None

def smooth(x):
    x=np.clip(x,0,1)
    return x*x*(3-2*x)

def deformed(sprite, wing, amount):
    if amount == 0:
        return sprite.copy()
    H,W=sprite.shape[:2]
    yy,xx=np.mgrid[:H,:W].astype(np.float32)
    w,h=W-2*MARGIN,H-2*MARGIN
    shoulder, tips=wing
    origin=np.float32(shoulder)*[w,h]+MARGIN
    def displacement(x,y):
        xd,yd=x-origin[0],y-origin[1]
        vx=np.zeros_like(xd);vy=np.zeros_like(yd); strongest=np.zeros_like(xd)
        for tx,ty,spread,side in tips:
            dx,dy=tx*w+MARGIN-origin[0],ty*h+MARGIN-origin[1]
            length=np.hypot(dx,dy);dx/=length;dy/=length
            along=(xd*dx+yd*dy)/length
            across=(-xd*dy+yd*dx)/length
            width=.07+np.maximum(along,0)*spread
            area=smooth((width-np.abs(across))/(.055+.32*width))*smooth((along-.035)/.32)
            # The wing shoulder stays immobile. The outer primary feathers sweep
            # around it while the bird's body, head and tail retain their drawn pose.
            forward=along*(.20*amount-.075*amount**2)*length
            sweep=np.maximum(along,0)**1.4 * (side*.22*amount)*length
            take=area>strongest
            vx=np.where(take,area*(dx*forward-dy*sweep),vx)
            vy=np.where(take,area*(dy*forward+dx*sweep),vy)
            strongest=np.maximum(strongest,area)
        return vx,vy
    sx,sy=xx.copy(),yy.copy()
    for _ in range(6):
        dx,dy=displacement(sx,sy)
        sx,sy=xx-dx,yy-dy
    # Remap premultiplied linear opacity to avoid importing a sky fringe at wing edges.
    body=sprite.astype(np.float32); body[:,:,:3]*=body[:,:,3:4]/255
    mapped=cv2.remap(body,sx.astype(np.float32),sy.astype(np.float32),cv2.INTER_LINEAR)
    mapped[:,:,:3]=mapped[:,:,:3]*255/np.maximum(mapped[:,:,3:4],.001)
    return np.rint(mapped.clip(0,255)).astype(np.uint8)

def main():
    DEST.mkdir(exist_ok=True,parents=True)
    clean=Image.open(ROOT/'outputs/Mizube_Railside_15360x4320.png')
    completed=Image.open(HERE/'native.png')
    entries=json.loads(SPRITES.read_text())
    assert len(entries)==len(WINGS)
    for i,(e,wing) in enumerate(zip(entries,WINGS),1):
        box=e['box']; x,y,r,b=box
        color=Image.open(ROOT/e['image']).convert('RGB')
        opacity=Image.open(ROOT/e['mask']).convert('L')
        test=clean.crop(box).convert('RGB');test.paste(color,(0,0),opacity)
        assert not ImageChops.difference(test,completed.crop(box).convert('RGB')).getbbox()
        clear_box=(x-MARGIN,y-MARGIN,r+MARGIN,b+MARGIN)
        sz=clear_box[2]-clear_box[0],clear_box[3]-clear_box[1]
        restored=clean.crop(clear_box).convert('RGBA')
        # Fully restore every previously painted pixel and smoothly blend back
        # into the untouched sky in a narrow surrounding area.
        silhouette=Image.new('L',sz)
        silhouette.paste(opacity.point(lambda v:255 if v else 0),(MARGIN,MARGIN))
        full=silhouette.filter(ImageFilter.MaxFilter(11))
        rim=full.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(2.1))
        restored.putalpha(ImageChops.lighter(full,rim))
        restored.save(DEST/f'clear-{i}.png',optimize=True)
        color.putalpha(opacity); sprite=Image.new('RGBA',sz);sprite.paste(color,(MARGIN,MARGIN))
        frame=np.array(sprite)
        atlas=Image.new('RGBA',(GRID*sz[0],GRID*sz[1]))
        for j in range(GRID**2):
            a=(j-NEUTRAL)/NEUTRAL
            posed=Image.fromarray(deformed(frame,wing,a))
            atlas.paste(posed,((j%GRID)*sz[0],(j//GRID)*sz[1]))
        atlas.save(DEST/f'wings-{i}.png',optimize=True)
    print('Prepared 6 verified clean-sky patches, 150 source-derived wing poses.')

if __name__=='__main__':
    main()

