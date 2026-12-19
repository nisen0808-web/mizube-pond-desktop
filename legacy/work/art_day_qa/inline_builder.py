"""Build the self-contained pond for the inline preview size limit."""
from base64 import b64encode
from io import BytesIO
from pathlib import Path
import json
import re
import sys

from PIL import Image


work = Path(__file__).resolve().parent
project = work.parents[1] / 'art_day'
budget = 1_048_576
stage = '--draft' in sys.argv
output = work / ('inline-preflight.html' if stage else 'inline-day.html')


def encoded(path, bound, quality):
    with Image.open(path) as original:
        original.thumbnail(bound, Image.Resampling.LANCZOS)
        raw = BytesIO()
        original.save(raw, 'WEBP', quality=quality, method=5, alpha_quality=100)
        return 'data:image/webp;base64,' + b64encode(raw.getvalue()).decode('ascii')


def render(plate_width, quality, sprite_bound):
    raw = (project / 'index.html').read_text(encoding='utf-8-sig')
    atlas = {}
    for path in sorted((project / 'sprites').glob('*.png')):
        bound = (max(500, sprite_bound * 2), sprite_bound) if path.stem.startswith('train-') else (sprite_bound, sprite_bound)
        atlas[path.stem] = encoded(path, bound, min(94, quality+7))
    for required in ('train-blue','train-green','train-red','people-shovel-high','turtle-tucked','rabbit','squirrel','koi-red'):
        if not stage and required not in atlas:
            raise ValueError(f'Missing asset {required}')
    plate = encoded(project / 'plate.jpg', (plate_width, round(plate_width*9/32)),quality)
    preload = ('window.POND_PLATE='+json.dumps(plate)+';window.POND_HD_PLATE=window.POND_PLATE;'
        +'window.PondSpriteURLs='+json.dumps(atlas, separators=(',',':'))+';'
        +'for(const [k,v] of Object.entries(window.PondSpriteURLs)){window.PondSpriteURLs["sprites/"+k+".png"]=v;'
         +'window.PondSpriteURLs["./sprites/"+k+".png"]=v;window.PondSpriteURLs[k+".png"]=v;}'
         +'window.POND_SPRITES=window.PondSpriteURLs;')
    def module(match):
        name = match.group(1)
        src = preload if name == 'background.js' else (project / name).read_text(encoding='utf-8-sig')
        return '<script>\n'+re.sub(r'</script',r'<\\/script',src,flags=re.I)+'\n</script>'
    raw=re.sub(r'<script\s+src="([^"]+)"\s*>\s*</script>',module,raw)
    css=(project/'scene.css').read_text(encoding='utf-8-sig')
    raw=re.sub(r'<link\s+rel="stylesheet"\s+href="scene.css"\s*/?>',lambda _: '<style>'+css+'</style>',raw)
    raw=raw.replace('id="model"','id="model" disabled title="本机 AI 可在桌面完整版中连接"')
    raw=raw.replace('使用本机 Ollama','本机 AI 在桌面完整版中可用')
    buf=raw.encode('utf-8')
    print(f'{len(atlas)} sprites; plate width={plate_width}, quality={quality}, sprite bound={sprite_bound}; size={len(buf)}')
    return buf


for setting in [(1920,82,250),(1920,80,240),(1920,79,228),(1824,80,220),(1600,80,224),(1600,74,200),(1440,72,176)]:
    result=render(*setting)
    if len(result) <= budget:
        output.write_bytes(result)
        print(output)
        break
else:
    raise ValueError('Preview size exceeds native embed limit')
