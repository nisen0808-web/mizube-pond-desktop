"""Composite local scene paintings, export one exact 1.5x lossless panorama."""
import argparse
import json
import os
from pathlib import Path

from PIL import Image, ImageChops

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / 'outputs'
SOURCE = OUT / 'Mizube_Railside_15360x4320.png'
TARGET = OUT / 'Mizube_Daylight_Livery_23040x6480.png'
Image.MAX_IMAGE_PIXELS = None


def asset(manifest, name):
    for p in [manifest.parent/name, HERE/name, ROOT/name]:
        if p.is_file():
            return p
    raise FileNotFoundError(name)


def apply_group(canvas, name):
    manifest = HERE/name/'manifest.json'
    entries=json.loads(manifest.read_text(encoding='utf-8-sig'))
    assert isinstance(entries,list) and entries, manifest
    for entry in entries:
        l,t,r,b=entry['box']
        assert 0<=l<r<=canvas.width and 0<=t<b<=canvas.height
        with Image.open(asset(manifest,entry['image'])) as color, Image.open(asset(manifest,entry['mask'])) as opacity:
            assert color.size==opacity.size==(r-l,b-t),(name,entry['box'],color.size,opacity.size)
            cutout=color.convert('RGB')
            mask=opacity.convert('L')
            assert mask.getbbox()
            canvas.paste(cutout,(l,t),mask)
    return len(entries)


def proof(canvas):
    for name,box,wh in [
        ('overview',(0,0,15360,4320),(1536,432)),
        ('train',(6670,1080,9780,1720),(1140,370)),
        ('home',(12190,430,15130,1720),(950,435)),
        ('sky',(4450,0,14000,870),(1350,320)),
        ('reflected-train',(6670,2050,9780,2840),(1140,360)),
        ('reflected-house',(12200,2020,15130,3270),(940,438)),
    ]:
        crop=canvas.crop(box)
        crop.thumbnail(wh,Image.Resampling.LANCZOS)
        crop.save(HERE/('qa-'+name+'.jpg'),quality=95)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--write',action='store_true')
    parser.add_argument('--groups',nargs='+',default=['house','train','birds','reflection'])
    args=parser.parse_args()
    with Image.open(SOURCE) as source:
        icc=source.info['icc_profile']
        canvas=source.convert('RGB')
    assert canvas.size==(15360,4320)
    landmarks = [(2800,0,3675,687),(2730,3180,3700,3895),(5050,3860,5870,4320),
                 (11495,1671,11910,1706),(14525,1670,15360,1730)]
    protected = [canvas.crop(box) for box in landmarks]
    counts={g:apply_group(canvas,g) for g in args.groups}
    for original, box in zip(protected, landmarks):
        assert ImageChops.difference(original,canvas.crop(box)).getbbox() is None,box
    proof(canvas)
    print('patches',counts,flush=True)
    if not args.write:
        return
    assert set(args.groups)=={'house','train','birds','reflection'}
    size=tuple(n*3//2 for n in canvas.size)
    assert size==(23040,6480) and 9*size[0]==32*size[1]
    target_image=canvas.resize(size,Image.Resampling.LANCZOS)
    canvas.close()
    pending=HERE/'lossless-output.pending.png'
    target_image.save(pending,format='PNG',compress_level=6,icc_profile=icc)
    with Image.open(pending) as check:
        check.verify()
    with Image.open(pending) as check:
        assert check.size==size and check.format=='PNG' and check.mode=='RGB'
        assert check.info.get('icc_profile')==icc
        check.load()
        for y in range(0,size[1],96):
            box=(0,y,size[0],min(size[1],y+96))
            assert ImageChops.difference(check.crop(box),target_image.crop(box)).getbbox() is None
    os.replace(pending,TARGET)
    print(json.dumps({'final':str(TARGET),'width':size[0],'height':size[1],
                      'lossless_pixels_checked':size[0]*size[1], 'bytes':TARGET.stat().st_size}))


if __name__=='__main__':
    main()
