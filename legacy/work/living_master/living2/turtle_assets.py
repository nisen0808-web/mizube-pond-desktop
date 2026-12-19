from pathlib import Path
from PIL import Image,ImageDraw,ImageChops,ImageFilter
import numpy as np,json
ROOT=Path(__file__).resolve().parent
D=ROOT/'turtleqa';P=ROOT/'new/turtles';P.mkdir(exist_ok=True,parents=True)
def polygon(im,pts,scale=1):
    pts=[(x*scale,y*scale) for x,y in pts]
    alpha=Image.new('L',(im.width*3,im.height*3));ImageDraw.Draw(alpha).polygon([(x*3,y*3) for x,y in pts],fill=255)
    pic=im.convert('RGBA');pic.putalpha(alpha.resize(im.size,Image.Resampling.LANCZOS));return pic
def save(name,im):
    box=im.getchannel('A').point(lambda x:0 if x<2 else 255).getbbox()
    im.crop(box).save(P/(name+'.png'),optimize=True);return list(box)
info={};shore=Image.open(D/'shore.png').convert('RGB')
pieces={
 'rshell':[(291,254),(302,248),(330,251),(357,256),(388,266),(425,286),(455,310),(477,340),(493,374),(501,393),(501,409),(493,419),(469,425),(451,418),(431,422),(404,408),(382,400),(353,390),(326,370),(305,351),(300,334),(292,316),(285,293)],
 'rhead':[(217,215),(226,205),(242,206),(252,207),(260,207),(268,214),(279,213),(294,228),(305,254),(309,282),(308,307),(299,327),(270,323),(264,305),(252,283),(241,272),(226,256),(218,236)],
 'rfront':[(298,307),(310,317),(312,337),(303,349),(285,354),(265,350),(253,347),(235,352),(225,359),(211,366),(215,355),(202,363),(207,353),(196,357),(203,347),(198,345),(209,337),(230,333),(241,327),(251,319),(273,313)],
 'rhind':[(403,386),(432,396),(448,410),(442,423),(439,432),(441,446),(442,459),(436,470),(423,477),(415,477),(417,471),(402,475),(406,469),(394,473),(395,469),(385,468),(396,463),(409,458),(407,446),(402,435),(395,419),(394,403)],
 'rtail':[(459,405),(481,405),(499,414),(503,433),(507,451),(516,479),(511,479),(500,462),(488,451),(477,433),(465,429),(453,421)]}
am=Image.new('L',shore.size)
for n,pts in pieces.items():
    im=polygon(shore,pts,.5);am=ImageChops.lighter(am,im.getchannel('A'));info[n]=save(n,im)
stone=Image.open(D/'rock-raw.png').convert('RGB').resize(shore.size,Image.Resampling.LANCZOS)
halo=am.filter(ImageFilter.MaxFilter(25));contact=Image.new('L',shore.size)
ImageDraw.Draw(contact).polygon([(119,180),(146,160),(243,203),(250,242),(211,243),(178,213)],fill=255)
halo=ImageChops.lighter(halo,contact.filter(ImageFilter.MaxFilter(19)))
stone.putalpha(ImageChops.lighter(halo,halo.filter(ImageFilter.MaxFilter(19)).filter(ImageFilter.GaussianBlur(4))));info['stone']=save('stone',stone)
water=Image.open(D/'river-context.png').convert('RGB');fresh=Image.open(D/'water-raw.png').convert('RGB')
f=np.asarray(fresh);good=np.flatnonzero(((f[:,:,2].astype(float)-f[:,:,0])>30).mean(axis=1)>.63)
fresh=fresh.crop((0,int(good[0]),fresh.width,int(good[-1]+1))).resize(water.size,Image.Resampling.LANCZOS)
yy,xx=np.mgrid[:water.height,:water.width]
e=np.sqrt(((xx-1025)/1020)**2+((yy-298)/272)**2);alpha=np.clip((1-e)/.16,0,1);alpha=alpha*alpha*(3-2*alpha)
fresh.putalpha(Image.fromarray(np.rint(alpha*255).astype('uint8')));info['pond']=save('pond',fresh)
sw=Image.open(D/'swim.png').convert('RGB')
for n,pts in {'whead':[(99,140),(102,126),(111,115),(124,111),(142,115),(159,126),(177,142),(194,157),(213,168),(231,169),(245,179),(240,202),(225,211),(206,209),(184,205),(161,204),(140,199),(123,190),(110,176),(103,161)],
 'wshell':[(218,197),(222,181),(235,173),(256,167),(288,158),(327,150),(364,148),(392,150),(425,155),(460,164),(492,175),(522,188),(559,205),(558,210),(534,216),(495,222),(459,227),(420,230),(370,231),(323,228),(276,222),(242,216),(221,208)]}.items():info[n]=save(n,polygon(sw,pts))
# Extract the painter's ochre and teal reflection from below the actual waterline.
sample=np.array(sw).astype(float);yy,xx=np.mgrid[:sw.height,:sw.width]
line=np.interp(xx,[0,90,130,200,320,420,500,560,620,730],[209,206,203,212,228,231,226,212,210,214])
warm=np.clip((sample[:,:,0]-.19*sample[:,:,1]-2)/105,0,.70)
warm*=np.clip((yy-line-3)/6,0,1)*np.clip((321-yy)/25,0,1)*np.clip((xx-55)/28,0,1)*np.clip((621-xx)/32,0,1)
colour=np.zeros_like(sample);colour[:]=[92,133,91];colour+=np.clip((sample-[33,116,132])*.55,-22,37)
ref=Image.fromarray(np.dstack([colour.clip(0,255).astype('uint8'),np.rint(warm*255).astype('uint8')]))
info['reflection']=save('reflection',ref)
for n in ['rfront','rhind']:
    a=np.array(Image.open(P/(n+'.png')).convert('RGBA'));a[:,:,:3]=np.clip(a[:,:,:3].astype(float)*[.53,.69,.62]+[0,37,46],0,255).astype('uint8');Image.fromarray(a).save(P/(n.replace('r','w',1)+'.png'),optimize=True)
box=(4860,3800,5620,4320); whole=Image.open(ROOT.parent/'native.png').crop(box).convert('RGB')
ca=np.array(whole).astype(float);green=np.clip((ca[:,:,1]-ca[:,:,0]-3)/20,0,1)*np.clip((ca[:,:,1]-ca[:,:,2]-12)/40,0,1)
green*=np.clip((5320-(np.arange(whole.width)[None,:]+box[0]))/130,0,1)
rock=Image.new('L',whole.size);poly=[(4890,4150),(5100,4055),(5190,4097),(5250,4105),(5335,4119),(5410,4145),(5467,4187),(5501,4235),(5508,4250),(5480,4278),(5410,4302),(5370,4320),(4870,4320)]
ImageDraw.Draw(rock).polygon([(x-box[0],y-box[1]) for x,y in poly],fill=255)
whole.putalpha(ImageChops.lighter(Image.fromarray(np.rint(green*255).astype('uint8')),rock.filter(ImageFilter.GaussianBlur(1.1))))
info['fore']=save('fore',whole);(D/'parts.json').write_text(json.dumps(info))
if (ROOT/'turtle_runtime.js').is_file():(ROOT/'new/turtles.js').write_text((ROOT/'turtle_runtime.js').read_text(encoding='utf-8').replace('__BOUNDS__',json.dumps(info,separators=(',',':'))),encoding='utf-8')
print(info)

