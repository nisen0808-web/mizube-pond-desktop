"""Register the sunning turtle to the original near-shore stone and isolate its shadow."""
import json
from pathlib import Path
from statistics import median

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageOps


HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
BOX = (5090, 3680, 6170, 4310)
original = Image.open(ROOT / 'outputs' / 'Mizube_Daylight_Fine_15360x4320.png').crop(BOX).convert('RGB')
painting = Image.open(HERE / 'turtle_gen.png').convert('RGB')
# Vertices trace the turtle and a little of its contact and cast shadows in the
# native painted plate. Preserve the waterline and all original grass and reeds.
penumbra = [(662,296),(705,288),(739,299),(766,315),(782,317),(830,302),
            (888,307),(943,330),(979,360),(1008,395),(1024,426),(1043,454),
            (1090,494),(1105,518),(1089,539),(1066,538),(1016,515),
            (987,515),(962,533),(921,531),(871,528),(860,505),
            (834,487),(783,478),(736,481),(702,473),(700,453),
            (710,426),(726,410),(691,407),(687,388),(697,377),
            (686,362),(666,338),(660,316)]
mask = Image.new('L', painting.size)
ImageDraw.Draw(mask).polygon(penumbra, fill=255)
mask = mask.filter(ImageFilter.GaussianBlur(8)).resize(original.size, Image.Resampling.LANCZOS)
painting = painting.resize(original.size, Image.Resampling.LANCZOS)
# Original stone and the rail of exposed water behind it provide registration
# landmarks immediately around, but never on, the new subject.
landmarks = [(350,164),(406,141),(500,150),(529,162),(564,168),
             (292,282),(309,296),(335,274),(353,249),(386,242),
             (430,328),(454,351),(515,380),(578,397),(668,403),(744,371),
             (728,356),(772,366),(794,396),(824,393),(752,369)]
lo = original.convert('L').filter(ImageFilter.GaussianBlur(3))
lg = painting.convert('L').filter(ImageFilter.GaussianBlur(3))
def error(dx,dy):
    errors = []
    for x,y in landmarks:
        gx,gy=x+dx,y+dy
        base = [lo.getpixel((x+i,y+j)) for i,j in [(-9,0),(9,0),(0,5),(0,-5)]]
        new = [lg.getpixel((gx+i,gy+j)) for i,j in [(-9,0),(9,0),(0,5),(0,-5)]]
        errors.append(sum(abs((a-b)-(c-d)) for a,b,c,d in
                          ((base[0],base[1],new[0],new[1]),(base[2],base[3],new[2],new[3]))))
    return sum(sorted(errors)[:16])
dx,dy = min(((i,j) for i in range(-7,8) for j in range(-7,8)), key=lambda p: error(*p))
painting = ImageChops.offset(painting,-dx,-dy)
mask = ImageChops.offset(mask,-dx,-dy)
bounds = mask.point(lambda v: 255 if v>1 else 0).getbbox()
bounds = (bounds[0]-5,bounds[1]-5,bounds[2]+5,bounds[3]+5)
patch = painting.crop(bounds)
alpha = mask.crop(bounds)
patch.save(HERE/'turtle_stone_patch.png',compress_level=4)
alpha.save(HERE/'turtle_stone_mask.png',compress_level=4)
record = dict(image='work/still_x4/turtle_stone_patch.png',
              mask='work/still_x4/turtle_stone_mask.png',
              box=[BOX[0]+bounds[0],BOX[1]+bounds[1],BOX[0]+bounds[2],BOX[1]+bounds[3]])
(HERE/'turtle.json').write_text(json.dumps([record],indent=2)+'\n',encoding='utf-8')
Image.composite(painting,original,mask).resize((790,461),Image.Resampling.LANCZOS).save(HERE/'turtle_final_review.jpg',quality=95)
print(record,'plate-to-source offset',dx,dy)
