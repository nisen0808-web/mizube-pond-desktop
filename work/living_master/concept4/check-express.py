"""Check the browser output against the two approved stills and make review crops."""
from pathlib import Path
import json
from PIL import Image, ImageChops, ImageStat

HERE = Path(__file__).resolve().parent
SCALE = Image.Resampling.LANCZOS

def half_rect(x,y,w,h):
    return (x//2,y//2,(x+w+1)//2,(y+h+1)//2)

def crop_width(image,x,y,w,h,width):
    part=image.crop(half_rect(x,y,w,h))
    return part.resize((width,round(width*h/w)),SCALE)

def check():
    result=[]
    layout=json.loads((HERE/'rendered-placements.json').read_text())
    trains=json.loads((HERE/'assets/express-placement.json').read_text())
    old=json.loads((HERE.parent/'concept3/trains/placement.json').read_text())['instances']
    for run,prev in zip(layout,old):
        key=run['key'];p=HERE/f'shot-express-{key}.png'
        with Image.open(p) as image,Image.open(HERE.parent/'concept3'/f'shot-{key}.png') as previous:
            assert image.size==(7680,2160) and image.mode=='RGB'
            d=ImageChops.difference(previous,image)
            for box in [run['train'],run['water'],prev['world_top_left']+prev['image_size'],prev['reflection_world_top_left']+prev['reflection_image_size']]:
                l,t,r,b=half_rect(*box);d.paste((0,0,0),(l-2,t-2,r+2,b+2))
            error=ImageStat.Stat(d).mean
            # Original ground, trees, structures and animal rendering should be identical.
            assert max(error)<0.015,(key,error)
            x,y,w,h=run['train'];wx,wy,ww,wh=run['water'];right=run['direction']=='right'
            nose=x+w-8 if right else x+8
            rows=[]
            _,roof,_,wheel=trains[key]['bounds']
            rows.append(crop_width(image,x-115,y+roof-100,w+230,wheel-roof+210,1600))
            # The cab and the level crossing are shown together at a legible scale.
            cab_left=nose-1230 if right else nose-160
            cab=crop_width(image,cab_left,y+roof-145,1390,540,800)
            crossing=crop_width(image,10800,1240,1390,540,800)
            pair=Image.new('RGB',(1600,cab.height));pair.paste(cab,(0,0));pair.paste(crossing,(800,0));rows.append(pair)
            rows.append(crop_width(image,wx-140,wy-50,ww+280,wh+145,1600))
            review=Image.new('RGB',(1600,sum(r.height for r in rows)+8),'white')
            top=0
            for row in rows:review.paste(row,(0,top));top+=row.height+4
            review.save(HERE/f'review-express-{key}.jpg',quality=94,subsampling=0)
            result.append(dict(key=key,rgb_size=list(image.size),source_unchanged_error=error,sha_path=str(p)))
    print(json.dumps(result,indent=2))

if __name__=='__main__':check()
