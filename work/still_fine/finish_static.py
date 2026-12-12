"""Restore the accepted picture's full view, then make the exact double-size print and a native crop sheet."""
import ast
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageCms

from composite import register

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent.parent
OUT = PROJECT / 'outputs'
W, H = 7680, 2160
PREFIX = 'Mizube_Daylight_Fine'
MASTER = OUT / f'{PREFIX}_15360x4320.png'
DESKTOP = OUT / f'{PREFIX}_7680x2160.jpg'
DETAIL = OUT / f'{PREFIX}_100pct.png'
PROFILE = ImageCms.ImageCmsProfile(ImageCms.createProfile('sRGB')).tobytes()


def fade(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2*x)


def geometry():
    # Use the same mesh points that were used to prepare the art guides.
    code = ast.parse((HERE / 'layout.py').read_text(encoding='utf-8'))
    items = [p for p in code.body if
             (isinstance(p, ast.FunctionDef) and p.name == 'cubic') or
             (isinstance(p, ast.Assign) and any(isinstance(t, ast.Name) and t.id in ('X', 'Y') for t in p.targets))]
    ns = {}
    exec(compile(ast.Module(body=items, type_ignores=[]), 'geometry', 'exec'), ns)
    def mapping(axis, size, step):
        local = np.r_[np.arange(0, size, step, dtype=float), float(size)]
        orig = np.array([ns['cubic'](ns[axis], i / 4)*4 for i in local])
        assert np.min(np.diff(orig)) > 0
        idx = np.arange(size) + .5
        uv = np.interp(idx, orig, local).astype(np.float32)-.5
        alpha = fade(np.minimum(idx-orig[0], orig[-1]-idx)/70).astype(np.float32)
        return uv, alpha
    return mapping('X', W, 96), mapping('Y', H, 90)


def apply_edges(im):
    records = {}
    for name, x0, x1 in [('edge-left', 0, 820), ('edge-right', 6890, W)]:
        source = HERE / 'render' / f'{name}.png'
        if not source.exists():
            records[name] = 'original'
            continue
        region = im[:, x0:x1]
        panel, valid, info = register(cv2.imread(str(source)), region)
        records[name] = info
        if info['dense_score'] >= .72:
            coord = np.arange(x1-x0, dtype=np.float32) + .5
            inward = (x1-x0-coord) if x0 == 0 else coord
            mask = (valid.astype(np.float32)/255 * fade(inward[None,:]/160))[:,:,None]
            im[:, x0:x1] = np.clip(region*(1-mask)+panel*mask+.5, 0, 255).astype(np.uint8)
    return records


def restored():
    original = cv2.imread(str(OUT / 'Mizube_Daylight_Artwork_7680x2160.jpg'))
    painted = cv2.imread(str(HERE / 'composite.png'))
    assert original.shape == painted.shape == (H,W,3)
    stats = apply_edges(original)
    (xx, ax), (yy, ay) = geometry()
    for i in range(0,H,160):
        j = min(i+160,H)
        mx, my = np.meshgrid(xx, yy[i:j])
        mapped = cv2.remap(painted,mx,my,cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE)
        weight = (ay[i:j,None]*ax[None,:])[:,:,None]
        original[i:j] = np.rint(original[i:j]*(1-weight)+mapped*weight).astype(np.uint8)
    return Image.fromarray(cv2.cvtColor(original, cv2.COLOR_BGR2RGB)), stats


def proof(im):
    # Coordinates are original frame landmarks read on a 1200px-wide proof.
    positions = [(252,28), (733,112), (251,277), (930,285)]
    pw, ph, gutter = 676, 490, 12
    sheet = Image.new('RGB',(2*pw+gutter,2*ph+gutter),(243,243,235))
    boxes = []
    for i,(cx,cy) in enumerate(positions):
        left = round(im.width*cx/1200)-pw//2
        top = round(im.width*cy/1200)-ph//2
        box = (left, top, left+pw, top+ph)
        area = im.crop(box)
        dest = ((i%2)*(pw+gutter),(i//2)*(ph+gutter))
        sheet.paste(area, dest)
        boxes.append({'source':box, 'dest':dest})
    sheet.save(DETAIL,compress_level=6,icc_profile=PROFILE)
    reopened = Image.open(DETAIL)
    for rec in boxes:
        x,y=rec['dest']
        assert reopened.crop((x,y,x+pw,y+ph)).tobytes() == im.crop(rec['source']).tobytes()
    return boxes


def main():
    cv2.setNumThreads(4)
    im, edges = restored()
    im.save(DESKTOP,quality=96,subsampling=0,optimize=True,icc_profile=PROFILE,dpi=(96,96))
    im.resize((1504,423),Image.Resampling.LANCZOS).save(HERE/'final-overview.jpg',quality=93)
    doubled = im.resize((W*2,H*2),Image.Resampling.LANCZOS)
    doubled.save(MASTER,compress_level=5,icc_profile=PROFILE,dpi=(96,96))
    with Image.open(MASTER) as saved:
        assert saved.size == (15360,4320) and saved.width*9 == saved.height*32
        boxes = proof(saved)
    with Image.open(DESKTOP) as saved:
        assert saved.size == (W,H)
    with Image.open(DETAIL) as sheet:
        sheet.thumbnail((880,680),Image.Resampling.LANCZOS)
        sheet.save(HERE/'proof-overview.jpg',quality=93)
    print(json.dumps({'master':str(MASTER),'desktop':str(DESKTOP),'proof':str(DETAIL),
                    'twice_width_and_height':True,'crop_pixel_equality':True,'boxes':boxes,
                    'sizes_bytes':[p.stat().st_size for p in [MASTER,DESKTOP,DETAIL]],
                    'outer_edge_registration':edges},indent=2))

if __name__ == '__main__':
    main()
