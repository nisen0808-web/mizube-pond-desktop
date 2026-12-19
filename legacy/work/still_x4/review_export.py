from pathlib import Path
import json
import sys

import numpy as np
from PIL import Image, ImageChops, ImageOps


HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / 'outputs'
OLD = OUT / 'Mizube_Daylight_Fine_15360x4320.png'

def artpath(s):
    p = Path(s)
    return p if p.is_absolute() or p.is_file() else HERE / p


def load_edits():
    with Image.open(OLD) as f:
        source = f.convert('RGB')
    result = source.copy()
    rows = []
    for name in ('animals','turtle','rail'):
        arr = json.loads((HERE / f'{name}.json').read_text(encoding='utf-8-sig'))
        for item in arr:
            x0,y0,x1,y1 = map(int, item['box'])
            local = result.crop((x0,y0,x1,y1))
            with Image.open(artpath(item['image'])) as art, Image.open(artpath(item['mask'])) as mask:
                art = art.convert('RGB')
                mask = mask.convert('L')
                assert art.size == mask.size == local.size, (item,art.size,mask.size)
                assert mask.getextrema()[1] > 150
                assert 0<=x0<x1<=source.width and 0<=y0<y1<=source.height
                original = local.copy()
                local.paste(art,(0,0),mask)
                result.paste(local,(x0,y0))
                changes = np.max(np.array(ImageChops.difference(original, local)), axis=2)
                rows.append({'group':name,'item':item['image'],'box':item['box'],
                             'visibly_edited_pixels':int((changes>10).sum()),
                             'mask_area':int((np.array(mask)>0).sum())})
    return source, result, rows


def visual(source, result):
    params = ((2650,20,3890,850),(2540,3020,3890,4070),
              (4960,3820,5950,4310),(10200,1470,12330,1830))
    sheet=Image.new('RGB',(900,498),(240,239,229))
    for n,box in enumerate(params):
        l,t=(n%2)*450,(n//2)*249
        im=ImageOps.contain(result.crop(box),(446,245),Image.Resampling.LANCZOS)
        sheet.paste(im,(l+(450-im.width)//2,t+(249-im.height)//2))
    sheet.save(HERE/'all-edits-inspected.jpg',quality=94)
    for idx,box in enumerate([(9380,1500,12450,1835),(10500,1470,12320,1840)]):
        im=result.crop(box)
        im.thumbnail((1360,368),Image.Resampling.LANCZOS)
        im.save(HERE/f'rail-revision-{idx}.jpg',quality=96)


def verify_file(path, source, result, rows):
    Image.MAX_IMAGE_PIXELS=None
    with Image.open(path) as f:
        assert f.size == (61440,17280) and f.width*9 == f.height*32
        assert f.width == source.width*4 and f.height == source.height*4
        assert f.format=='JPEG'
        assert f.info.get('icc_profile') and not (f.info.get('progression') or f.info.get('progressive'))
        sample = f.layer
        f.draft('RGB',(7680,2160))
        actual = f.convert('RGB')
    assert actual.size == (7680,2160)
    target = result.resize(actual.size,Image.Resampling.LANCZOS)
    diff = ImageChops.difference(actual, target)
    for row in rows:
        coords = tuple(v//2 for v in row['box'])
        delta = np.array(diff.crop(coords))
        row['encoded_mean_abs_diff_8bit'] = round(float(np.mean(delta)),3)
        assert float(np.mean(delta)) < 5, row
    print(json.dumps({'encoded_dimensions':[61440,17280],'jpeg_sampling':sample,
                      'bytes':path.stat().st_size,'checks':rows},ensure_ascii=True))


if __name__ == '__main__':
    source,result,rows = load_edits()
    visual(source,result)
    if len(sys.argv)>1:
        verify_file(Path(sys.argv[1]),source,result,rows)
    else:
        print(json.dumps(rows))
