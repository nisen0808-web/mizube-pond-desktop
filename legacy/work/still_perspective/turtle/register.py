import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageOps


here = Path(__file__).resolve().parent
root = here.parents[2]
base = Image.open(root / 'outputs' / 'Mizube_Daylight_Fine_15360x4320.png').convert('RGB')
crop_box = (4940, 3695, 6170, 4310)
old = base.crop(crop_box)
new = Image.open(here / 'b.png').convert('RGB')
assert new.size == (1774, 887)
sil = [(267,544),(317,483),(378,440),(469,407),(541,387),
       (612,393),(683,420),(735,465),(810,498),(871,525),
       (912,548),(943,576),(952,607),(934,632),(896,650),
       (871,681),(865,722),(849,752),(817,785),(785,804),
       (736,817),(681,828),(615,841),(555,825),(534,796),
       (555,770),(560,728),(534,692),(491,673),(442,666),
       (397,659),(346,644),(294,614),(273,583)]
# Feather across the existing moss, stone surfaces and water surrounding the
# complete painted vignette. The animal, shoreline, toes and occlusions are opaque.
soft = Image.new('L',new.size)
ImageDraw.Draw(soft).polygon(sil,fill=255)
soft = soft.filter(ImageFilter.GaussianBlur(15)).resize(old.size,Image.Resampling.LANCZOS)
new = new.resize(old.size,Image.Resampling.LANCZOS)
b = soft.point(lambda p: 255 if p>1 else 0).getbbox()
b = (b[0]-4,b[1]-4,b[2]+4,b[3]+4)
im = new.crop(b)
mask = soft.crop(b)
im.save(here/'shore.png')
mask.save(here/'matte.png')
globalbox = [crop_box[0]+b[0],crop_box[1]+b[1],crop_box[0]+b[2],crop_box[1]+b[3]]
record = {'image':'work/still_perspective/turtle/shore.png',
          'mask':'work/still_perspective/turtle/matte.png','box':globalbox}
(here/'manifest.json').write_text(json.dumps([record],indent=2)+'\n',encoding='utf8')
base.paste(im,globalbox,mask)
base.crop(crop_box).resize((900,450),Image.Resampling.LANCZOS).save(here/'review_near.jpg',quality=94)
base.crop((4250,3180,6520,4320)).resize((950,477),Image.Resampling.LANCZOS).save(here/'review_scene.jpg',quality=94)
base.resize((2000,562),Image.Resampling.LANCZOS).crop((470,350,950,562)).save(here/'review_at_desktop.jpg',quality=93)
print(globalbox,im.size)
