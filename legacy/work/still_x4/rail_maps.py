from PIL import Image,ImageDraw
s=Image.open('outputs/Mizube_Daylight_Fine_15360x4320.png'); out='work/still_x4/'
def tile(name,x0,y0,w,h,k=1):
 f=s.crop((x0,y0,x0+w,y0+h)).resize((int(w*k),int(h*k))); c=Image.new('RGB',(f.width+45,f.height+25),'#111');c.paste(f,(45,25)); d=ImageDraw.Draw(c)
 for x in range(((x0+9)//10)*10,x0+w,10):
  a=45+(x-x0)*k; d.line((a,25-(7 if x%100==0 else 3),a,25),fill='white');
  if x%100==0:d.text((a-16,2),str(x),fill='white')
 for y in range(((y0+4)//5)*5,y0+h,5):
  a=25+(y-y0)*k; d.line((45-(7 if y%20==0 else 3),a,45,a),fill='white');
  if y%20==0:d.text((3,a-7),str(y),fill='white')
 c.save(out+name+'.jpg',quality=96)
tile('rail-map-a',10000,1580,950,200);tile('rail-map-b',10900,1580,900,220);tile('rail-map-c',11750,1580,800,220);tile('rail-map-d',9500,1600,600,160);tile('rail-map-e',5500,1580,1600,220,.75)
