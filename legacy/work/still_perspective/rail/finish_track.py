from pathlib import Path
import json
import numpy as np
import cv2
from PIL import Image,ImageDraw
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d,median_filter

D=Path(__file__).resolve().parent
I=Image.open(D.parent/'current.png').convert('RGB')
L,T,R,B=12075,1500,15360,1876
orig=np.array(I.crop((L,T,R,B))); H,W=orig.shape[:2]
iy,ix=np.mgrid[:H,:W]; x=ix+L;y=iy+T; xx=x[0]
def fade(v):
    a=np.clip(v,0,1); return a*a*(3-2*a)
def sample(im,u,v):
    return cv2.remap(im,np.broadcast_to(u,(H,W)).astype('float32'),np.broadcast_to(v,(H,W)).astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)
def blend(a,b,t):
    return a.astype('float32')+(b.astype('float32')-a)*t[...,None]
def curve(points):
    u,v=np.array(points).T;return PchipInterpolator(u,v)(np.clip(xx,u[0],u[-1]))
def poly(points):
    m=np.zeros((H,W),np.uint8); cv2.fillPoly(m,[np.array([(a-L,b-T) for a,b in points],np.int32)],255,cv2.LINE_AA);return cv2.GaussianBlur(m.astype('float32')/255,(0,0),.48)

far=1675.25+.00125*(xx-10200); near=far+19-.000035*(xx-12100)
xi=xx-12100
oldcap=curve([(12080,1690),(12368,1691),(12550,1686),(12880,1688),(13175,1688),(13264,1691),(13350,1696),(13570,1694),(13690,1706),(13828,1692),(14010,1688),(14330,1686),(14665,1689),(14844,1688),(14990,1701),(15360,1718)])
crest=near+37.6+3*np.sin(xi*.011)+2*np.sin(xi*.026)+.8*np.sin(xi*.081)
crest-=11*(1-fade((xx-12345)/245)); crest+=5*fade((xx-14700)/450)
bottom=curve([(12100,1774),(12364,1796),(12590,1820),(12950,1846),(13500,1860),(14030,1864),(14465,1841),(14710,1822),(15030,1814),(15360,1838)])
# The near face is a retaining embankment, set below the ballast. Re-use the
# painted rock course and the original grasses at the foot, with both seams tied
# to the projected crest. Upper garden, fence and house are entirely behind it.
warped=sample(orig,ix,iy-(crest-oldcap)*fade((bottom-y)/np.maximum(12,bottom-crest)))
garden_lift=curve([(12075,0),(12100,3),(12270,29),(12400,33),(12800,31),(13120,29),(13330,23),(13600,23),(13800,29),(14400,31),(14900,33),(15359,36)])
garden_source=orig.copy()
# Fill the THEN occluded background before lifting the garden. Otherwise the
# warning panel's sloping cap would be duplicated above its actual silhouette.
# Neighbouring fence pickets have the matching spacing and foliage.
clone=sample(orig,ix+104,iy)
erase=fade((x-12279)/13)*fade((12373-x)/9)*fade((y-1627)/6)*fade((1714-y)/12)
garden_source=np.uint8(np.clip(blend(garden_source,clone,erase),0,255))
garden=sample(garden_source,ix,iy+garden_lift*fade((y-1522)/132))

gen=np.array(Image.open(D/'rail-materials.png').convert('RGB'))
# The generated material is downsampled at about .43 horizontally and .29
# vertically. Pre-filter the pigment so its grain matches the actual painting.
gen=cv2.GaussianBlur(gen,(0,0),1.12,1.55)
# Map both actual painted crowns onto the projected near-horizontal lines. The
# sides of the sleepers have a small positive rake on the right of a wide lens.
dist=y-far; tg=dist*19/(near-far)
gy=np.interp(tg,[-29,-17,-10,-4,0,19,32,44,59,83,102,157], [19,42,72,98,115,181,238,293,359,462,540,710]);
# Subpixel local warp is common to both rails so the gauge remains constant.
# Away from the crowns the ballast slope and stones have a non-repeating contour.
stone_variation=(2.6*np.sin(.008*x)+2.7*np.sin(.023*x+.6)+1.3*np.sin(.051*x+.14*y))*fade((tg-32)/23)
gy=gy+stone_variation
# Source pigment tiles join halfway between sleeper centres. Choose enough
# different sections and reverse two of them before re-projecting sleeper rake.
split=[12069,12875,13573,14215,14942,15450]; grains=[181,302,152,624,193]; dirs=[1,-1,1,-1,1]; mats=[]; ws=[]
for i in range(len(grains)):
    a,b=split[i:i+2]; lead=grains[i]; dir=dirs[i]; phase=x-a
    start=lead if dir==1 else 2137-lead*.40
    uprime=start+dir*phase/0.432
    # Compensate the reference illustration's small fan around its centre, then
    # reintroduce the projection appropriate for this single stretch of line.
    tplane=np.clip((gy-115)/66,-.65,1.9)
    swing=5.1+.0009*(xx-12100)
    u=1086+(uprime-1086)*(1+.032*tplane)-dir*swing*tplane/.432
    # Subtle longitudinal variation only below rails makes every slope unique.
    u+=9*np.sin(.013*x+.017*gy)*fade((gy-230)/90)
    mat=sample(gen,np.clip(u,3,2168),gy).astype('float32');mats.append(mat)
    left=np.ones_like(x) if i==0 else fade((x-a+8)/16)
    right=np.ones_like(x) if i==len(grains)-1 else 1-fade((x-b+8)/16)
    ws.append(left*right)
material=sum(m*w[...,None] for m,w in zip(mats,ws))/np.maximum(.001,np.sum(ws,axis=0)[...,None]);
# The bordering shrubs and the pole cast short, broken shadows through the warm
# setting. Sunlit ballast stays slightly cooler than the meadow behind it.
shade=(.012+.074*np.exp(-((xx-13960)/315)**2)+.072*np.exp(-((xx-15055)/225)**2)
       +.027*(1+np.sin(xx*.0104))*.5+.012*np.sin(xx*.026))
shade=np.broadcast_to(shade,(H,W)).copy(); offset=(y-far)*.35
shade+=.07*np.exp(-((x-14649-offset)/58)**2)*fade((y-far+13)/19)
material=material*(1-shade[...,None]);material=material*np.array([.978,.962,.962])+np.array([5,4,6]);
material=cv2.GaussianBlur(material.astype('float32'),(3,3),.48)
# An uneven grass-and-drain edge separates the fenced lawn from the far gravel
# shoulder. The subdued contact shadow is localized behind the ballast.
back=far-15.1+1.8*np.sin(.018*x)+.9*np.sin(.064*x)+.65*np.sin(.122*x)
backshade=np.exp(-((y-(back-1.3))/2.5)**2)*.16
yard=garden.astype('float32')*(1-backshade[...,None]);
# Thin glimpses of packed, muted stone between weeds and back rail visually
# separate the fence/garden level from the track without a uniform lime-green stripe.
gravel=sample(gen,74+np.mod((xx-12100)*2.253,1950),273+(y-far+7)*3.2).astype('float32')
gravel=gravel*np.array([.86,.87,.84])+np.array([6,6,4]);
rearlip=fade((y-(far-9+.9*np.sin(x*.028)))/4.8)*fade(((far-2)-y)/2.5)
material=blend(material,gravel,rearlip*.77)
out=blend(yard,material,fade((y-back+2)/4.5))
# The front lip overlaps the old stones. On its face a narrow broken natural
# contact shadow preserves the reading of a horizontal bed over a vertical face.
rough=2.2*np.sin(x*.083)+1.2*np.sin(x*.146+y*.07)+1.3*np.sin(x*.051+y*.15)
face_edge=crest+rough
face=warped.astype('float32')*(1-.064*np.exp(-((y-face_edge-1.8)/3.4)**2)[...,None]);
out=blend(out,face,fade((y-face_edge+2.7)/6.2))

# At the far right the near bank becomes grassy instead of a stone retaining
# face. Meadow and bottom-page flowers meet in an organic edge BELOW the rails.
bank_shift=fade((x-14770)/830)*.80
meadow_edge=crest+11+12*np.sin(.011*x)+6*np.sin(.029*x)
low_meadow=fade((y-crest+13)/14)*(1-fade((y-meadow_edge)/20))*bank_shift
out=blend(out,material,low_meadow*.24)
# Toward frame edge the near face and grass are an independent plant bed. The
# tall buttercups seen BEHIND the railway no longer resume just below its ballast.
# Borrow a native strip of rock-and-grass just left of the foreground pole.
don_x=13934+(xx-14765)*.917+5*np.sin(xi*.014)
don_y=1704+(y-crest)*1.98+2.4*np.sin(x*.022)
donor_bank=np.array(I.crop((L,T,R,2050)))
native_verge=sample(donor_bank,don_x-L,don_y-T)
tail=crest+87+11*np.sin(x*.012)+5*np.sin(x*.036)
boundary=14839+8*np.sin((y-crest)*.033)+.26*(y-crest)
new_verge=fade((x-boundary)/24)*fade((y-crest+2.8)/5.3)*(1-fade((y-tail)/17))
out=blend(out,native_verge,new_verge)
# Small irregular, separately painted grass tufts grow out of the near lip. They
# visually key the gravel, native stone cap and nearer uphill grass together.
tufts=sample(gen,125+np.mod((xx-11970)*2.044,1930),392+(y-crest)*3.5+6*np.sin(x*.009)).astype('float32')
tuft_leaf=fade((tufts[:,:,1]-tufts[:,:,2]-21)/38)*fade((tufts[:,:,1]-tufts[:,:,0]+11)/26)
centres=[(12435,65,.61),(12768,78,.56),(13045,48,.62),(13336,90,.53),(13649,49,.75),(13837,58,.56),(14277,87,.68),(14462,39,.73),(14758,45,.51),(15083,115,.74),(15305,54,.62)]
tuft_weight=np.maximum.reduce([amp*np.exp(-((xx-u)/wid)**2) for u,wid,amp in centres]);
tuft_ink=tufts*np.array([.85,.86,.82])+np.array([8,8,6]);
out=blend(out,tuft_ink,tuft_weight*tuft_leaf*fade((y-crest+13)/6)*fade((crest+11-y)/8))

# Restore the genuinely foreground signal cabinets and roadside concrete pole.
# The detector only follows the two pre-located vertical boundaries of the mast.
protect=poly([(12117,1500),(12298,1500),(12301,1517),(12300,1644),(12271,1764),(12266,1777),(12109,1771),(12108,1717),(12115,1712)])
protect=np.maximum(protect,poly([(12271,1650),(12277,1637),(12288,1635),(12358,1635),(12364,1646),(12364,1771),(12361,1789),(12348,1797),(12272,1788),(12268,1764)]))
# The apparatus hides the seam as the existing track passes behind its left side.
enter=fade((x-12112)/15); protect=np.maximum(protect,1-enter)
dx=np.linalg.norm(np.diff(orig.astype('float32'),axis=1),axis=2)
def pole_side(x0,x1):
    a=np.argmax(cv2.GaussianBlur(dx,(3,7),1)[...,x0-L:x1-L],axis=1)+x0
    return gaussian_filter1d(median_filter(a.astype('float32'),size=9),2).reshape((-1,1))
lp=pole_side(14580,14590)+.35;rp=pole_side(14679,14690)+.8
pole=fade((x-lp+.25)/1.55)*(1-fade((x-rp-.2)/1.5)); protect=np.maximum(protect,pole)
# Where the low wall front around the cabinets meets the road, leave the curving
# verge visible. The strata rise smoothly into the long uninterrupted section.
apron=(1-fade((x-12365)/119))*fade((y-near-29)/57);protect=np.maximum(protect,apron)
out=blend(out,orig,protect)

final=np.rint(np.clip(out,0,255)).astype('uint8'); delta=np.max(abs(final.astype('int16')-orig.astype('int16')),axis=2);mask=Image.fromarray(np.uint8(delta>0)*255)
Image.fromarray(final).save(D/'corridor.png',compress_level=6);mask.save(D/'corridor-mask.png');
(D/'manifest.json').write_text(json.dumps([{'image':'corridor.png','mask':'corridor-mask.png','box':[L,T,R,B]}]),encoding='utf8')

def qa(name,bounds,k,before=False):
    prev=I.crop(bounds); v=prev.copy(); v.paste(Image.fromarray(final),(L-bounds[0],T-bounds[1]),mask)
    if before:
        q=Image.new('RGB',(v.width,v.height*2+7),'#f4f0eb');q.paste(prev);q.paste(v,(0,v.height+7));v=q
    v.resize((round(v.width*k),round(v.height*k)),Image.Resampling.LANCZOS).save(D/name,quality=94)
qa('full-before-after.jpg',(11300,1450,15360,1890),.38,True)
qa('corridor-left.jpg',(11820,1490,13310,1835),.83)
qa('corridor-right.jpg',(14000,1500,15360,1855),.85)
qa('corridor-house.jpg',(13000,1475,14200,1860),.9)
qa('corridor-end.jpg',(14950,1600,15360,1780),1)
print('patch', final.shape,'changed',np.sum(delta>0))
