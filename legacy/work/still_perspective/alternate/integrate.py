from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFilter, ImageChops
D=Path('work/still_perspective/alternate')
raw=Image.open(D/'paint.png').convert('RGB')
orig=Image.open(D/'native-base.png').convert('RGB')
# Matte encloses limbs, claws, canopy shadow and ripples with a few source-art pixels of feather.
pts=[(545,330),(578,329),(627,347),(657,382),(665,398),(683,380),(711,391),(740,414),(758,436),(789,479),(812,516),(819,532),(853,540),(880,551),(890,570),(877,592),(859,609),(835,620),(865,657),(858,668),(830,661),(805,643),(764,644),(745,671),(716,681),(700,679),(677,665),(671,651),(677,629),(644,632),(606,613),(599,590),(612,566),(590,544),(550,531),(537,517),(535,493),(539,471),(572,454),(596,449),(588,432),(557,415),(539,396),(545,382),(554,369)]
mat=Image.new('L',raw.size); ImageDraw.Draw(mat).polygon(pts,fill=255); mat=mat.filter(ImageFilter.MaxFilter(11)).filter(ImageFilter.GaussianBlur(10))
ratio=1.4
ww,hh=orig.size
ox=-6+278*(1-ratio)
oy=11+203*(1-ratio)
sz=round(ww*ratio),round(hh*ratio)
image=Image.new('RGB',orig.size);image.paste(raw.resize(sz,Image.Resampling.LANCZOS),(round(ox),round(oy)))
mask=Image.new('L',orig.size);mask.paste(mat.resize(sz,Image.Resampling.LANCZOS),(round(ox),round(oy)))
# A common bounding box with absolute origin, image and independent grayscale alpha.
bbox=mask.getbbox(); image=image.crop(bbox);mask=mask.crop(bbox)
image.save(D/'image.png'); mask.save(D/'mask.png')
x=5560+bbox[0]; y=3870+bbox[1]
patch={'image':(D/'image.png').as_posix(),'mask':(D/'mask.png').as_posix(),'box':[x,y,x+image.width,y+image.height]}
(D/'manifest.json').write_text(json.dumps([patch],indent=2))
orig.paste(image,bbox[:2],mask);orig.save(D/'preview-native.png')
src=Image.open('outputs/Mizube_Daylight_Fine_15360x4320.png')
context_box=[4940,3660,6210,4310]; ctx=src.crop(context_box);ctx.paste(image,(x-context_box[0],y-context_box[1]),mask);ctx.resize((995,509),Image.Resampling.LANCZOS).save(D/'integrated.jpg',quality=96)
print(patch)

