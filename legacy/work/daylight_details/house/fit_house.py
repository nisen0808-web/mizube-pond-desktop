"""Project three painted sash interiors onto the unchanged house's existing wood jambs."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

HERE=Path(__file__).resolve().parent
ROOT=HERE.parent.parent.parent
MASTER=ROOT/'outputs/Mizube_Railside_15360x4320.png'
SOURCE_BOX={'upper':(12790,690,13930,1270),'lower':(13060,1200,14015,1755)}
LANCZOS=Image.Resampling.LANCZOS
# Ordered left/right horizontal lines on the original guide and native paint.
# The upper balcony's rail top gives a third independent correspondence in both apertures.
WINDOWS={
    'upper-left':('upper',
        [[(84,148),(243,138)],[(84,243),(242,236)],[(84,285),(242,278)]],
        [[(191,332),(542,313)],[(191,546),(540,531)],[(192,646),(540,633)]]),
    'upper-right':('upper',
        [[(475,124),(650,114)],[(475,227),(650,219)],[(475,269),(650,263)]],
        [[(1063,279),(1457,262)],[(1064,535),(1457,518)],[(1064,617),(1457,596)]]),
    'lower-main':('lower',
        [[(200,131),(466,121)],[(201,354),(466,350)]],
        [[(419,278),(988,257)],[(420,747),(986,741)]])
}

def matrix(old,new):
    rows,values=[],[]
    for (x,y),(u,v) in zip(old,new):
        rows.extend(((x,y,1,0,0,0,-x*u,-y*u),(0,0,0,x,y,1,-x*v,-y*v)))
        values.extend((u,v))
    return tuple(np.linalg.solve(np.asarray(rows,float),np.asarray(values,float)))

def build(name,spec):
    plate,guide_rows,native_rows=spec
    base=Image.open(HERE/f'{plate}-source.png').convert('RGB')
    art=Image.open(HERE/f'{plate}-raw.png').convert('RGB')
    with Image.open(HERE/f'{plate}-guide.jpg') as guide:
        sx,sy=base.width/guide.width,base.height/guide.height
    row=[[(x*sx,y*sy) for x,y in side] for side in guide_rows]
    patch=base.copy()
    matte=Image.new('L',base.size)
    for i in range(len(row)-1):
        quad=row[i]+row[i+1][::-1]
        gen=native_rows[i]+native_rows[i+1][::-1]
        warped=art.transform(base.size,Image.Transform.PERSPECTIVE,matrix(quad,gen),Image.Resampling.BICUBIC)
        part=Image.new('L',base.size)
        ImageDraw.Draw(part).polygon(quad,fill=255)
        patch.paste(warped,(0,0),part)
        matte=ImageChops.lighter(matte,part)
    matte=matte.filter(ImageFilter.GaussianBlur(.8))
    if plate=='lower':
        # Retain original shrub in front of the threshold and near jamb. Its sunlit leaves are
        # yellow-green, while the unedited window on this side is blue glass with white linen.
        src=np.asarray(base,dtype=float)
        yy,xx=np.indices((base.height,base.width))
        r,g,b=src[:,:,0],src[:,:,1],src[:,:,2]
        green=np.clip((g-b-8)/23,0,1)*np.clip((g-r+18)/27,0,1)
        green*=((xx>397*sx)&(yy>254*sy))
        matte=Image.fromarray(np.rint(np.asarray(matte)*(1-green)).astype('uint8'))
    bounds=matte.getbbox()
    xp,yp=SOURCE_BOX[plate][:2]
    box=[xp+bounds[0],yp+bounds[1],xp+bounds[2],yp+bounds[3]]
    ip,mp=HERE/f'{name}.png',HERE/f'{name}-alpha.png'
    patch.crop(bounds).save(ip)
    matte.crop(bounds).save(mp)
    return {'image':ip.relative_to(ROOT).as_posix(),'mask':mp.relative_to(ROOT).as_posix(),'box':box}

def main():
    records=[build(k,v) for k,v in WINDOWS.items()]
    master=Image.open(MASTER).convert('RGB')
    before=master.crop((12625,620,14170,1770))
    for rec in records:
        patch=Image.open(ROOT/rec['image'])
        matte=Image.open(ROOT/rec['mask'])
        assert patch.size==matte.size==(rec['box'][2]-rec['box'][0],rec['box'][3]-rec['box'][1])
        master.paste(patch,tuple(rec['box'][:2]),matte)
    house=master.crop((12625,620,14170,1770))
    house.thumbnail((850,635),LANCZOS)
    house.save(HERE/'integrated-house.jpg',quality=94)
    before.thumbnail((850,635),LANCZOS)
    before.save(HERE/'before-house.jpg',quality=92)
    inset=master.crop((11300,160,15050,1850))
    inset.thumbnail((930,465),LANCZOS)
    inset.save(HERE/'integrated-bank.jpg',quality=92)
    (HERE/'manifest-ready.json').write_text(json.dumps(records,indent=2)+'\n',encoding='utf-8')
    print(records)

if __name__=='__main__':
    main()
