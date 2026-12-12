import argparse
import json
import os
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageStat

HERE = Path(__file__).resolve().parent
PREVIOUS = HERE.parent / 'still_x4'
sys.path.insert(0, str(PREVIOUS))
import export_panorama as exporter


def resolve_asset(manifest, name):
    for variant in (manifest.parent / name, HERE / name, HERE.parent.parent / name):
        if variant.is_file():
            return variant
    raise FileNotFoundError(name)


def apply_manifest(canvas, manifest):
    patches = json.loads(manifest.read_text(encoding='utf-8-sig'))
    for entry in patches:
        box = tuple(entry['box'])
        w,h = box[2]-box[0],box[3]-box[1]
        assert 0<=box[0]<box[2]<=canvas.width and 0<=box[1]<box[3]<=canvas.height
        with Image.open(resolve_asset(manifest,entry['image'])) as raw, Image.open(resolve_asset(manifest,entry['mask'])) as opacity:
            patch = raw.convert('RGB')
            mask = opacity.convert('L')
            assert mask.size == patch.size == (w,h) and mask.getextrema()[1]>180
            canvas.paste(patch, box[:2],mask)


def render(rail, turtle):
    with Image.open(exporter.SOURCE) as orig:
        icc = exporter.get_icc(orig)
        canvas = orig.convert('RGB')
    for manifest in (PREVIOUS/'animals.json', PREVIOUS/'rail.json', rail, turtle):
        apply_manifest(canvas, manifest)
    return canvas, icc


def view_scene(canvas):
    pan = canvas.resize((1440,405),Image.Resampling.LANCZOS)
    pan.save(HERE/'scene-check.jpg',quality=95)
    # Check the road, middle of the embankment and exit separately, with the same zoom on all three panels.
    areas = [(10800,1380,12600,1870),(12360,1380,14160,1870),(13560,1380,15360,1870)]
    out = Image.new('RGB',(1100,3*300))
    for i, area in enumerate(areas):
        crop=canvas.crop(area).resize((1100,300),Image.Resampling.LANCZOS)
        out.paste(crop,(0,i*300))
    out.save(HERE/'rail-inspection.jpg',quality=95)
    bank=canvas.crop((5050,3630,6130,4290))
    bank.thumbnail((740,505),Image.Resampling.LANCZOS)
    bank.save(HERE/'bank-inspection.jpg',quality=95)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--turtle',choices=('turtle','alternate'),required=True)
    parser.add_argument('--write',action='store_true')
    args=parser.parse_args()
    turtle=HERE/args.turtle/'manifest.json'
    canvas,icc=render(HERE/'rail'/'manifest.json',turtle)
    view_scene(canvas)
    if not args.write:
        return
    size = (30720,8640)
    assert canvas.size == (15360,4320) and size==tuple(2*s for s in canvas.size)
    pending=HERE/'finished.pending.jpg'
    target=HERE.parent.parent/'outputs'/'Mizube_Railside_30720x8640.jpg'
    report=exporter.stream_encode(canvas,pending,icc,target_size=size)
    checks=exporter.checked_decode(pending,size)
    assert checks['actual_rows_decoded']==size[1]
    with Image.open(pending) as written:
        written.draft('RGB',(3840,1080))
        decoded=written.convert('RGB')
    expected=canvas.resize(decoded.size,Image.Resampling.LANCZOS)
    canvas.close()
    diff=ImageChops.difference(decoded,expected)
    samples=[(0,0,3840,1080),(2940,400,3840,444),(1250,930,1525,1079)]
    errors=[max(ImageStat.Stat(diff.crop(box)).mean) for box in samples]
    assert max(errors)<5,(decoded.size,errors)
    os.replace(pending,target)
    print(json.dumps({'final':str(target),'encode':report,'decode':checks,'check_errors_8bit':errors}))


if __name__=='__main__':
    main()
