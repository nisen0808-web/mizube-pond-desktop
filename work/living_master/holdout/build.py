"""Physical forward occlusion in the native painted railway and its pond reflection."""
from pathlib import Path
import json
import cv2
import numpy as np
from PIL import Image
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d,median_filter

D=Path(__file__).resolve().parent; S=D.parent/'native.png'; Image.MAX_IMAGE_PIXELS=None
img=Image.open(S).convert('RGB');cv2.setNumThreads(3);cv2.setRNGSeed(231)
def clamp(t): return np.clip(t,0.,1.)
def ease(t):
    t=clamp(t);return t*t*(3-2*t)
def mat(image,init,inner=6,outer=9):
    fg=np.uint8(init>.46);ki=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*inner+1,)*2);ko=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*outer+1,)*2)
    labels=np.zeros(fg.shape,'uint8');labels[cv2.dilate(fg,ko)>0]=2;labels[fg>0]=3;labels[cv2.erode(fg,ki)>0]=1
    cv2.grabCut(np.ascontiguousarray(image),labels,None,np.zeros((1,65),np.float64),np.zeros((1,65),np.float64),3,cv2.GC_INIT_WITH_MASK)
    hard=np.float32((labels==1)|(labels==3));q=cv2.ximgproc.guidedFilter(image,hard,3,65);return clamp(.48*cv2.GaussianBlur(hard,(3,3),.64)+.52*q)
def geometry(shape,polys=[],paths=[],ellipses=[]):
    a=np.zeros(shape,np.uint8)
    for p in polys: cv2.fillPoly(a,[np.int32(p)],255,cv2.LINE_AA)
    for ps,w in paths:cv2.polylines(a,[np.int32(ps)],False,255,w,cv2.LINE_AA)
    for c,axis in ellipses:cv2.ellipse(a,c,axis,0,0,360,255,-1,cv2.LINE_AA)
    return a.astype('float32')/255
def along(yy,points):
    ys,xs=np.asarray(points).T;return PchipInterpolator(ys,xs)(np.clip(yy,ys[0],ys[-1]))
def follow_edge(I,box,marks,kind,wiggle=42):
    x0,y0,x1,y1=box;image=np.asarray(I.crop(box)).astype('float32'); rows=np.arange(y0,y1); approx=along(rows,marks)-x0; col=np.arange(x1-x0); field=np.linalg.norm(image[:,3:]-image[:,:-3],axis=2); field=np.pad(field,((0,0),(1,2)),mode='edge')
    chroma=np.maximum(image[:,:,1]-image[:,:,0],image[:,:,2]-image[:,:,0]); jump=np.roll(chroma,5,1)-np.roll(chroma,-5,1)
    val=field+.62*np.clip(jump*kind,-70,70)-.38*abs(col[None,:]-approx[:,None]);val[np.abs(col[None,:]-approx[:,None])>wiggle]=-1e5
    # Maximum edge continuity with possible 4px/row slopes on the overhanging trunk.
    score=val[0].copy();choices=np.zeros((len(rows),len(col)),np.int8);offs=np.arange(-5,6)
    for j in range(1,len(rows)):
        prev=np.array([np.roll(score,o)-abs(o)*2.5 for o in offs]);idx=np.argmax(prev,axis=0);choices[j]=offs[idx];score=val[j]+np.max(prev,axis=0);score[:5]=-1e6;score[-5:]=-1e6
    out=np.zeros(len(rows),np.int32);out[-1]=np.argmax(score)
    for j in range(len(rows)-1,0,-1):out[j-1]=out[j]-choices[j,out[j]]
    return x0+gaussian_filter1d(out.astype('float32'),.8)

Y0,Y1=1110,1740; WATER0,WATER1=2140,2810
T=np.zeros((Y1-Y0,15360),'float32'); V=np.zeros((WATER1-WATER0,15360),'float32')
def fill(A,origin,box,m):
    l,t,r,b=box;x0=max(0,l);y0=max(origin,t);x1=min(15360,r);y1=min(origin+len(A),b)
    if x0>=x1 or y0>=y1:return
    A[y0-origin:y1-origin,x0:x1]=np.maximum(A[y0-origin:y1-origin,x0:x1],m[y0-t:y1-t,x0-l:x1-l])
def part(box):
    a=np.asarray(img.crop(box)); y,x=np.mgrid[box[1]:box[3],box[0]:box[2]];return a,x,y

# Big foreground trunk and hanging sprays. The drawing's paint and contours, not
# a guessed ellipse, determine the subpixel bark boundary at every height.
yv=np.arange(Y0,Y1);cx=np.arange(3150)[None,:]
la=follow_edge(img,(740,Y0,1120,Y1),[(1110,1052),(1200,1024),(1300,985),(1410,940),(1500,900),(1600,852),(1740,800)],1,64)
ra=follow_edge(img,(1990,Y0,2510,Y1),[(1110,2398),(1200,2329),(1300,2251),(1410,2189),(1500,2147),(1600,2119),(1740,2070)],-1,66)
T[:,:3150]=ease((cx-la[:,None]+1.25)/2.5)*ease((ra[:,None]-cx+1.25)/2.5)
box=(0,Y0,940,Y1); a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1)
# White and tawny blades are well separated from the green rice plots in hue.
cream=ease((r-g+13)/26)*np.maximum(ease((b-66)/45),ease((r-g-8)/22))*ease((r-103)/30)
cream=np.maximum(cream,ease((r-g+24)/15)*ease((b-119)/32)*ease((r-138)/25));cream=np.maximum(cream,ease((r-g-4)/24)*ease((r-b-27)/40)*ease((r-82)/28));fill(T,Y0,box,cream)
# Dark foreground leaves have little blue in their color. Restrict the possible
# area to their actual silhouette envelope to exclude sunlit distant tree crowns.
for box,pts in [((2200,1060,3122,1426),[(0,0),(922,0),(922,84),(865,125),(908,162),(884,238),(647,249),(706,315),(612,340),(545,320),(475,205),(360,296),(312,281),(238,187),(161,209),(100,163),(39,145),(0,125)]),((4530,1080,5140,1252),[(0,0),(610,0),(610,52),(464,89),(382,168),(294,106),(239,143),(171,85),(98,147),(35,126),(0,78)])]:
    a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1); envelope=geometry(x.shape,[pts]);
    chrom=ease((g-b-17)/32)*ease((r-b+8)/34); shadow=ease((157-g)/27)*ease((g-b-12)/25); black=ease((80-g)/24)*ease((70-b)/30)
    m=np.maximum(chrom*np.maximum(ease((178-g)/30),ease((200-r)/50)),np.maximum(shadow,black))*envelope
    m=cv2.ximgproc.guidedFilter(a,m.astype('float32'),2,75);fill(T,Y0,box,m)

# Before the painted ballast emerges, the steel is hidden below the field-bank
# grass. Trace its native irregular crest and mask the wheel bottoms there.
box=(0,1580,6170,1740);a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1)
base=np.interp(x[0],[0,1100,2350,3700,4800,5450,5830,6170],[1634,1645,1644,1645,1644,1641,1654,1682]);
score=np.maximum(0,r-np.roll(r,5,axis=0))*.39+np.maximum(0,g-np.roll(g,5,axis=0))*.55+np.maximum(0,g-b-40)*.08-.61*abs(y-base[None,:]);score[abs(y-base[None,:])>9]=-9e4
crest=gaussian_filter1d(np.argmax(score,axis=0).astype('float32')+box[1],1.4); grass=ease((y-crest+1.4)/4.2)*(1-ease((x-5920)/182));fill(T,Y0,box,grass)

# The dense hedge in front of the embankment; other trees above/behind it must
# remain BEHIND each car. Initial points are in a labelled diagnostic viewport.
box=(5410,1375,6170,1740);a,x,y=part(box)
pview=[(282,400),(290,363),(354,364),(412,369),(475,339),(487,322),(507,321),(511,299),(494,269),(511,260),(507,245),(524,247),(507,219),(511,209),(535,217),(549,226),(563,209),(553,187),(578,191),(594,203),(613,202),(604,168),(607,157),(625,168),(611,138),(626,128),(640,138),(641,119),(655,111),(664,119),(666,132),(678,126),(679,145),(673,160),(704,150),(716,166),(709,185),(740,169),(757,181),(748,202),(779,198),(788,211),(770,225),(796,231),(785,248),(807,258),(815,244),(838,251),(850,244),(862,247),(859,259),(886,255),(898,267),(883,279),(908,286),(892,301),(922,302),(918,324),(952,327),(938,345),(965,357),(976,379),(1028,396)]
pts=[(u+5065-box[0],v+1306-box[1]) for u,v in pview];pts+=[(box[2]-box[0],400),(-10,400)]
nearhedge=mat(a,geometry(x.shape,[pts]),10,15);fill(T,Y0,box,nearhedge)

# Exact crossing structures. Color/edge matting trims circles, rounded corners,
# door hinges and bolts to the static artwork but leaves matrix interiors clear.
def shape_object(box,polys=[],paths=[],ell=[],a_trim=4,b_trim=5,mode='train'):
    a,x,y=part(box);m=geometry(x.shape,polys,paths,ell); h=mat(a,m,a_trim,b_trim);fill(T if mode=='train' else V,Y0 if mode=='train' else WATER0,box,h)
box=(10848,Y0,10928,Y1);a,x,y=part(box)
edge1=follow_edge(img,box,[(Y0,10863),(1320,10861),(1510,10859),(Y1,10857)],1,10);edge2=follow_edge(img,box,[(Y0,10912),(1320,10909),(1510,10908),(Y1,10904)],-1,10)
fill(T,Y0,box,ease((x-edge1[:,None]+1)/2)*ease((edge2[:,None]-x+1)/2))
# Signal and crossbuck in the screenshot's native pixel grid.
box=(11085,1076,11529,1715)
pol=[[(277,0),(293,0),(301,639),(275,639)],[(170,96),(193,123),(342,0),(299,0)],[(208,0),(249,0),(393,88),(372,118)],[(166,219),(168,207),(185,194),(211,189),(237,195),(253,211),(253,220)],[(323,219),(324,208),(341,195),(368,189),(397,194),(413,207),(417,219)],[(168,325),(169,310),(185,295),(208,290),(234,293),(251,305),(258,321)],[(323,324),(326,309),(344,296),(367,289),(392,291),(411,303),(417,322)]]
pth=[([(205,175),(277,181),(371,175)],10), ([(206,281),(275,282),(370,276)],5), ([(208,242),(208,293)],6), ([(367,242),(363,293)],7), ([(184,178),(194,166),(208,163),(218,156)],7), ([(342,163),(360,159),(374,170)],8), ([(238,333),(272,323)],4), ([(298,321),(328,322)],4)]
el=[((209,230),(39,39)),((367,228),(40,39)),((209,335),(41,38)),((367,332),(40,38)),((212,156),(6,6)),((358,153),(6,6))]
shape_object(box,pol,pth,el,4,6)
# Lower post, sloping board, U-guard and cabinet feet at the roadway.
box=(10920,1450,11490,1739)
pth=[([(201,282),(202,100),(204,89),(214,79),(225,74),(306,74),(321,80),(328,91),(332,108),(335,278)],15), ([(282,64),(278,192),(275,278)],3), ([(200,184),(317,185)],3)]
pol=[[(389,210),(405,210),(405,189),(438,190),(442,286),(384,287)],[(466,187),(470,177),(550,177),(557,187),(557,288),(464,288)]]
shape_object(box,pol,pth,[],4,6)
# Main lowered arm and cabinets, in front of the right-of-way. Do not mask the
# iron fencing or house plants behind the tracks higher up the hill.
box=(11436,1469,12384,1739)
pol=[[(41,165),(335,166),(545,166),(685,168),(692,174),(598,177),(363,178),(260,177),(43,176)],[(467,35),(475,30),(570,31),(578,34),(577,119),(575,228),(585,237),(582,264),(464,262),(462,235),(470,230)],[(677,31),(682,29),(759,22),(852,26),(860,32),(862,141),(846,212),(812,258),(677,265),(671,255)],[(827,187),(840,167),(920,166),(931,171),(932,265),(831,265)],[(590,148),(597,141),(609,139),(619,146),(625,265),(596,265)],[(394,147),(401,140),(413,143),(418,168),(422,244),(400,237)],[(297,151),(307,150),(312,155),(315,215),(297,213)],[(205,174),(225,173),(232,202),(217,201)]]
pth=[([(464,59),(416,59),(402,65),(401,144)],3)];el=[((404,63),(10,9))]
shape_object(box,pol,pth,el,4,7)
# The intake pipe beside the smaller right-hand cabinet is only 3px wide. A
# separate thin-structure trim keeps its elbow connected to the cabinet.
q=(11828,1517,11925,1615); a,x,y=part(q)
pg=geometry(x.shape,paths=[([(14,14),(15,73)],3), ([(15,12),(23,9),(83,10)],4)],ellipses=[((15,14),(6,6))]);fill(T,Y0,q,mat(a,pg,1,3))
# Lateral pole in front of the house. Use both painted silhouette edges. Other
# garden flowers and trees in this section grow on the far side of the railway.
box=(14565,Y0,14706,Y1);a,x,y=part(box)
lp=along(np.arange(Y0,Y1),[(Y0,14586),(1250,14586),(1320,14586),(1400,14585),(1550,14584),(1650,14585),(Y1,14586)]);rp=along(np.arange(Y0,Y1),[(Y0,14681),(1200,14681),(1320,14682),(1500,14682),(1640,14683),(1680,14685),(Y1,14685)])
fill(T,Y0,box,ease((x-lp[:,None]+1.2)/2.5)*ease((rp[:,None]-x+1.2)/2.5))

# Water to the right of the foreground tree. Isolate the warm grass blades and
# irises on the near shore so reflections disappear through the right gaps.
box=(0,WATER0,3300,WATER1);a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1)
edge=follow_edge(img,(1765,WATER0,2010,WATER1),[(2140,1955),(2240,1935),(2340,1910),(2440,1885),(2540,1870),(2640,1852),(2740,1834),(2810,1826)],-1,55)
solid=ease((edge[:,None]-x+1.5)/3);warm=np.maximum(ease((r-g+7)/18)*ease((r-130)/44),ease((r-b-7)/28)*ease((g-b-21)/40))
purple=ease((r-g+22)/38)*ease((b-g+2)/36)*ease((r-44)/40)
purple=np.maximum(purple,ease((r-g+64)/35)*ease((b-g-5)/22)*ease((r-23)/23)*ease((y-2490)/40));warm=np.maximum(warm,ease((r-g+24)/15)*ease((b-119)/32)*ease((r-138)/25));
extent=np.interp(y[:,0],[2140,2260,2360,2460,2560,2660,2760,2810],[2240,2520,2690,2860,2875,2910,2930,2980]); fg=np.maximum(warm,purple)*ease((extent[:,None]-x)/26)
fill(V,WATER0,box,np.maximum(solid,fg))
# Reflection of the foreground embankment hedge: ripple-shaped canopy fractions
# in front of the train, strongest where the actual shrub is dense.
box=(5370,2180,6250,2765);a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1)
body=ease((g-b-2)/46)*ease((g-r+14)/28); strength=.36*np.exp(-((x-5800)/280)**2)*np.exp(-((y-2430)/240)**2);fill(V,WATER0,box,body*strength)
# The rippled reflected pole and signal lamps are already precisely painted.
# Retain their actual waved edges by color selection within narrow local ROIs.
def reflection_object(box,style):
    a,x,y=part(box);r,g,b=a.astype('float32').transpose(2,0,1)
    if style=='metal':m=clamp((r-(g+b)*.5+40)/35)*ease((r-68)/64)
    elif style=='white':m=ease((r-b+39)/30)*ease((r-83)/65)
    elif style=='red':m=ease((r-g+9)/18)*ease((r-b+17)/24)
    else:m=ease((r-b-14)/52)*ease((r-g+29)/33)
    outer=ease((x-box[0])/7)*ease((box[2]-x)/7)*ease((y-box[1])/9)*ease((box[3]-y)/9)
    fill(V,WATER0,box,m*outer*.96)
reflection_object((10849,2145,10935,2810),'metal');reflection_object((14553,2145,14703,2810),'metal')
reflection_object((11341,2160,11398,2810),'yellow');reflection_object((11257,2490,11331,2752),'red');reflection_object((11419,2490,11495,2752),'red')
reflection_object((11891,2150,12013,2450),'white');reflection_object((12112,2150,12311,2510),'white');reflection_object((12261,2140,12367,2380),'yellow')
# The pole's deep blue reflected half is painted in the same hue as the water.
# Use the actual left ripple and a traced right outline to retain the full shaft.
box=(14552,2217,14703,2760);a,x,y=part(box);rows=y[:,0];r,g,b=a.astype('float32').transpose(2,0,1)
plane=along(rows,[(2217,14588),(2350,14586),(2500,14584),(2650,14585),(2760,14584)]); w=np.arange(box[0],box[2]);
strength=np.clip((r-np.roll(r,4,1))+1.1*(r-np.roll(r,7,1)),-240,240)-np.abs(w[None,:]-plane[:,None])*.32;strength[np.abs(w[None,:]-plane[:,None])>11]=-1e4
le=gaussian_filter1d((np.argmax(strength,axis=1)+box[0]).astype('float32'),.62);ri=along(rows,[(2217,14669),(2240,14679),(2280,14683),(2430,14682),(2590,14682),(2760,14682)]);
q=ease((x-le[:,None]+1)/3)*ease((ri[:,None]-x+1)/3)*ease((y-2217)/33)*.95;fill(V,WATER0,box,q)
# Dark lamp-pole bands between the gold sections need the same weight; otherwise
# they would alternate with inappropriate windows whenever the painted train moves.
box=(11347,2320,11390,2697);a,x,y=part(box);rows=y[:,0];r,g,b=a.astype('float32').transpose(2,0,1)
profile=ease((x-11356+1.5*np.sin(y*.122))/4)*ease((11382+.8*np.sin(y*.17)-x)/4)
dark=ease((b-g+50)/35)*ease((64-b+r*.18)/26); fill(V,WATER0,box,profile*dark*.91*ease((y-2320)/10))

# Corresponding rectangles are disjoint. All mask files are native resolution, in
# L mode with white meaning foreground coverage, and trimmed to meaningful alpha.
records=[]
for name,A,origin,columns in [('train',T,Y0,[(0,2350),(2350,4410),(4410,6250),(10830,11065),(11065,12405),(14545,14720)]),('trainReflection',V,WATER0,[(0,1610),(1610,3070),(5350,6260),(10830,10950),(11250,11510),(11880,12390),(14540,14724)])]:
    for i,(l,r) in enumerate(columns):
        v=np.rint(np.clip(A[:,l:r],0,1)*255).astype('uint8');v[v<3]=0
        p=Image.fromarray(v);b=p.getbbox()
        if b is None: continue
        namef=f'{name}-{i+1}.png';p.crop(b).save(D/namef); records.append({'target':name,'box':[l+b[0],origin+b[1],l+b[2],origin+b[3]],'mask':namef})
(D/'manifest.json').write_text(json.dumps(records,indent=2),encoding='utf8'); print('mattes',len(records))
for lbl,A,top in [('train',T,Y0),('water',V,WATER0)]:
    a=np.array(img.crop((0,top,15360,top+len(A)))); tint=np.zeros_like(a)+[244,55,134];f=a*(1-.62*A[...,None])+tint*.62*A[...,None];im=Image.fromarray(np.uint8(f));
    for j,(u,v) in enumerate([(0,3150),(4500,6200),(10800,12400),(14500,15030)]):
        p=im.crop((u,0,v,len(A)));p.thumbnail((1250,360),Image.Resampling.LANCZOS);p.save(D/f'qc-{lbl}{j}.jpg',quality=93)
