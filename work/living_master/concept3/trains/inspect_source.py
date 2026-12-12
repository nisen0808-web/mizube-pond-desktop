from pathlib import Path
from PIL import Image,ImageDraw
p=Path(__file__).resolve().parent
rail=p.parents[1]/'rail'
im=Image.open(rail/'train-sprite.png').convert('RGBA')
print(im.size,im.getchannel('A').getbbox())
w,h=im.size
back=Image.new('RGBA',im.size,(110,121,127,255));back.alpha_composite(im)
v=back.convert('RGB').resize((w//2,h//2),Image.Resampling.LANCZOS)
c=Image.new('RGB',(v.width+38,v.height+32),'#253039');c.paste(v,(38,32));d=ImageDraw.Draw(c)
for x in range(0,w,100):
 q=38+x/2;d.text((q,0),str(x),fill='white');d.line((q,18,q,32),fill='white')
for y in range(0,h,50):
 q=32+y/2;d.text((0,q-5),str(y),fill='white');d.line((26,q,38,q),fill='white')
c.save(p/'guide.jpg',quality=95)
b=Image.open(p.parents[3]/'work/daylight_details/train/source.png') if False else Image.open(p.parents[2]/'daylight_details/train/source.png')
print(b.size)
b.resize((1100,252),Image.Resampling.LANCZOS).save(p/'before.jpg',quality=94)
