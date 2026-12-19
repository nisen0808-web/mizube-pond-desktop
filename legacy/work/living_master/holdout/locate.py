from PIL import Image,ImageDraw
from pathlib import Path
D=Path('work/living_master/holdout'); source=D.parent/'native.png'; a=Image.open(source if source.is_file() else 'outputs/Mizube_Railside_15360x4320.png');
def draw(name,box,k):
 x0,y0,x1,y1=box; im=a.crop(box); im.thumbnail((round(im.width*k),round(im.height*k)),Image.Resampling.LANCZOS); b=Image.new('RGB',(im.width+45,im.height+24),'#10171A');b.paste(im,(45,24));d=ImageDraw.Draw(b)
 for x in range(((x0+49)//50)*50,x1,50):
  xx=45+(x-x0)*k;d.line((xx,24,xx,15 if x%200==0 else 20),fill='white');
  if x%200==0 or (k>.55 and x%100==0):d.text((xx-11,0),str(x),fill='white')
 for y in range(((y0+49)//50)*50,y1,50):
  yy=24+(y-y0)*k;d.line((45,yy,36,yy),fill='white');
  if y%100==0:d.text((0,yy-6),str(y),fill='white')
 b.save(D/(name+'.jpg'),quality=94)
for i,(u,v) in enumerate([(0,2800),(2550,5450),(5200,7800),(9350,11900),(11700,14300),(14100,15360)]):draw('route'+str(i),(u,1050,v,1760),min(.63,1400/(v-u)))
for i,(u,v) in enumerate([(0,4000),(3900,7800),(7700,11500),(11400,15360)]):draw('water'+str(i),(u,1950,v,3030),min(.5,1320/(v-u)))
