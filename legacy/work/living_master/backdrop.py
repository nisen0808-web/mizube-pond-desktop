from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import json
from PIL import Image

Image.MAX_IMAGE_PIXELS=None
here=Path(__file__).resolve().parent
dest=here/'pkg'/'scene'
dest.mkdir(exist_ok=True,parents=True)
source=here.parents[1]/'outputs'/'Mizube_Daylight_Livery_23040x6480.png'
levels=[]
with Image.open(source) as master:
    master.load()
    for width in (3840,7680,23040):
        height=width*9//32
        im=master if width==master.width else master.resize((width,height),Image.Resampling.LANCZOS)
        tw,th=1920,(1620 if width>7680 else 1080)
        tiles=[]
        for row,y in enumerate(range(0,height,th)):
            for col,x in enumerate(range(0,width,tw)):
                w,h=min(tw,width-x),min(th,height-y)
                name=f'{width}_{row}_{col}.png'
                tiles.append({'file':'scene/'+name,'x':x,'y':y,'w':w,'h':h})
        def save_tile(tile):
            x,y,w,h=[tile[k] for k in ('x','y','w','h')]
            im.crop((x,y,x+w,y+h)).save(here/'pkg'/tile['file'],compress_level=6)
        with ThreadPoolExecutor(5) as pool:
            list(pool.map(save_tile,tiles))
        levels.append(dict(width=width,height=height,tiles=tiles))
        print(width,len(tiles),flush=True)
        if im is not master:
            im.close()
(here/'pkg'/'backdrop.js').write_text('window.PondBackdrop='+json.dumps(levels,separators=(',',':'))+';\n',encoding='utf8')
