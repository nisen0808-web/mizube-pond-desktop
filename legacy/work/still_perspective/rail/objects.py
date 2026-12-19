from PIL import Image,ImageDraw
from pathlib import Path
D=Path('work/still_perspective/rail'); img=Image.open(D.parent/'current.png');
for i,box in enumerate([(11950,1510,12500,1845),(14430,1550,14745,1850),(14800,1560,15360,1845),(12800,1550,13700,1830)]):
 a=img.crop(box); w,h=a.size;f=1.35;v=Image.new('RGB',(round(w*f)+41,round(h*f)+25),'#111');v.paste(a.resize((round(w*f),round(h*f))),(41,25));d=ImageDraw.Draw(v)
 for x in range((box[0]//20)*20,box[2],20):
  u=(x-box[0])*f+41;d.line((u,18,u,25),fill='white');
  if u>=41 and x%40==0:d.text((u-14,1),str(x),fill='white')
 for y in range((box[1]//10)*10,box[3],10):
  vy=(y-box[1])*f+25;d.line((34,vy,41,vy),fill='white');
  if y%20==0:d.text((1,vy-7),str(y),fill='white')
 v.save(D/('obj%d.jpg'%i),quality=96)
