from PIL import Image, ImageDraw
from pathlib import Path
p=Path('work/still_perspective/rail'); path=p.parent/'current.png'; img=Image.open(path if path.is_file() else 'outputs/Mizube_Daylight_Fine_15360x4320.png');
for i,(x0,x1) in enumerate([(11200,15360),(11750,12900),(12900,14200),(14100,15360),(5900,6800),(9600,10450)]):
 y0,y1=1340,2050; ratio= min(1,1400/(x1-x0));a=img.crop((x0,y0,x1,y1));w,h=int(a.width*ratio),int(a.height*ratio);b=Image.new('RGB',(w+38,h+20),'#111');b.paste(a.resize((w,h),Image.Resampling.LANCZOS),(38,20));d=ImageDraw.Draw(b)
 for x in range((x0//100)*100,x1,100):
  if x<x0:continue
  u=38+(x-x0)*ratio;d.line((u,10,u,20),fill='white');
  if ratio>=.5 or x%300==0:d.text((u-14,0),str(x),fill='white')
 for y in range(1400,2050,50):
  v=20+(y-y0)*ratio;d.text((0,v-6),str(y),fill='white');d.line((33,v,38,v),fill='white')
 b.save(p/('base%d.jpg'%i),quality=93)
