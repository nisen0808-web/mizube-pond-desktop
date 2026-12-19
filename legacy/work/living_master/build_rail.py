from pathlib import Path
from PIL import Image
import json
import shutil

Image.MAX_IMAGE_PIXELS = None
root = Path(__file__).resolve().parent
dest = root / 'pkg' / 'rail'
dest.mkdir(exist_ok=True)
parts = json.loads((root/'rail'/'manifest.json').read_text(encoding='utf-8-sig'))['subjects']
holds = json.loads((root/'holdout'/'manifest.json').read_text(encoding='utf-8-sig'))

def masked_crop(rgb, mask_name, out):
    mask = Image.open(mask_name).convert('L')
    assert mask.size == rgb.size
    rgb.putalpha(mask)
    # Transparent pixels are irrelevant. Clearing their RGB keeps the package small.
    result = Image.new('RGBA', rgb.size)
    result.paste(rgb, mask=mask.point(lambda a: 255 if a else 0))
    result.save(dest/out, compress_level=5)

with Image.open(root/'native.png') as original:
    original.load()
    for part in parts:
        prefix = part['id']
        shutil.copyfile(root/'rail'/part['sprite'],dest/part['sprite'])
        masked_crop(Image.open(root/'rail'/part['clean']).convert('RGB'),
                    root/'rail'/part['cleanMask'], prefix+'-clear.png')
        part['clear'] = 'rail/'+prefix+'-clear.png'
        part['sprite'] = 'rail/'+part['sprite']
        part['occlusion'] = []
        del part['clean'], part['cleanMask']
        for entry in holds:
            if entry['target'] != prefix: continue
            name = 'foreground-'+entry['mask']
            masked_crop(original.crop(entry['box']),root/'holdout'/entry['mask'],name)
            part['occlusion'].append({'box':entry['box'],'file':'rail/'+name})
(root/'pkg'/'rail-data.js').write_text('window.PondRailLayers='+json.dumps(parts,separators=(',',':'))+';\n',encoding='utf8')
