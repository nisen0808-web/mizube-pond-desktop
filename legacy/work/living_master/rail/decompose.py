"""Decompose only the approved native panorama, using its neighboring forest & water."""
import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter1d,median_filter,binary_fill_holes

D=Path(__file__).resolve().parent
BOXES={"train":(6725,1110,9744,1703),"trainReflection":(6810,2198,9704,2740)}
def read(name):return np.array(Image.open(D/name).convert('RGB'))
def smooth(z):
    z=np.clip(z,0,1);return z*z*(3-2*z)
def rgb(z):return np.rint(np.clip(z,0,255)).astype('uint8')
def interp(x,pts):return np.interp(x,*np.asarray(pts).T)
def cvblur(im,s):return cv2.GaussianBlur(im,(0,0),s,borderType=cv2.BORDER_REPLICATE)
def grid(box):
    l,t,r,b=box
    y,x=np.mgrid[t:b,l:r];return x.astype('float32'),y.astype('float32')
def sample(im,x,y,left,top):
    return cv2.remap(im,(x-left).astype('float32'),(y-top).astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT101)
def boxcrop(im,box,left,top):
    l,t,r,b=box;return im[t-top:b-top,l-left:r-left].copy()
def near(v,a,b):
    return smooth((v-a)/(b-a))
def large_part(mask):
    n,labels,s,_=cv2.connectedComponentsWithStats(mask.astype('uint8'),8)
    return (labels==(1+np.argmax(s[1:,cv2.CC_STAT_AREA]))).astype('uint8')

def train_shape(orig,xx,yy):
    """A trimap seeded from solid central paint, native roof, bogies and actual contact rail."""
    xp=xx[0]
    top=interp(xp,[(6795,1352),(6825,1338),(6848,1325),(6875,1314),(6900,1308),
        (6940,1306),(6954,1281),(6970,1282),(6979,1304),(7200,1295),
        (7208,1275),(7227,1257),(7435,1253),(7468,1258),(7471,1284),
        (7492,1277),(7520,1284),(7567,1284),(7574,1260),(7592,1247),
        (7788,1242),(7847,1246),(7855,1269),(7863,1249),(7950,1247),(7958,1268),
        (8075,1268),(8099,1274),(8110,1268),(8163,1265),(8166,1254),
        (8184,1252),(8187,1264),(8205,1258),(8214,1264),(8337,1260),(8344,1246),
        (8357,1245),(8370,1256),(8456,1256),(8466,1232),(8489,1219),
        (8674,1213),(8754,1221),(8777,1230),(8783,1244),(8805,1234),(8822,1243),
        (8872,1243),(8876,1217),(8900,1204),(9090,1198),(9164,1206),(9168,1233),
        (9355,1230),(9359,1215),(9384,1211),(9402,1227),(9475,1228),(9484,1202),
        (9514,1197),(9530,1227),(9563,1235),(9594,1244),(9618,1257),(9634,1273),
        (9643,1310),(9652,1410),(9665,1510)])
    # Train bottom immediately above the real horizontal rail. The actual garden
    # pores and gaps below the equipment are released by their native green colour.
    bottom=interp(xp,[(6810,1589),(6830,1594),(6852,1647),(6888,1653),
        (6920,1642),(6932,1657),(6965,1677),(7011,1678),(7050,1660),(7105,1661),
        (7134,1679),(7185,1679),(7216,1667),(7262,1675),(7300,1669),
        (7327,1678),(7352,1666),(7390,1656),(7600,1653),(7662,1658),
        (7676,1676),(7718,1680),(7750,1660),(7812,1663),(7850,1679),
        (7902,1680),(7920,1667),(7955,1678),(7981,1664),(8019,1678),
        (8045,1673),(8060,1653),(8125,1660),(8170,1678),(8210,1681),
        (8250,1661),(8345,1663),(8385,1682),(8435,1681),(8490,1668),
        (8555,1670),(8614,1657),(8990,1659),(9012,1665),(9050,1680),
        (9100,1682),(9124,1668),(9240,1665),(9263,1681),(9300,1683),
        (9340,1670),(9390,1668),(9465,1679),(9499,1677),(9518,1653),
        (9560,1647),(9618,1645),(9644,1620),(9652,1590),(9668,1550)])
    left=interp(yy[:,0],[(1168,6860),(1285,6860),(1314,6858),(1334,6833),
        (1380,6833),(1450,6832),(1480,6825),(1510,6824),(1576,6827),(1591,6842),
        (1618,6855),(1647,6853),(1660,6910),(1689,6940)])[:,None]
    right=interp(yy[:,0],[(1168,9555),(1230,9555),(1250,9605),(1280,9634),(1320,9637),
        (1384,9638),(1397,9651),(1417,9643),(1446,9644),(1507,9641),(1548,9650),
        (1561,9649),(1583,9640),(1611,9636),(1622,9629),(1646,9610),(1655,9550),
        (1689,9490)])[:,None]
    contours=np.minimum.reduce([yy-top[None,:],bottom[None,:]-yy,xx-left,right-xx])
    trim=np.full(yy.shape,cv2.GC_PR_BGD,'uint8')
    trim[contours>=0]=cv2.GC_PR_FGD;trim[contours>=21]=cv2.GC_FGD
    trim[contours < -29]=cv2.GC_BGD;trim[yy>1682+np.clip((xx-6850)*.00125,0,4)]=cv2.GC_BGD
    rr,gg,bb=orig.astype('float32').transpose(2,0,1)
    vegetation=((gg-rr>18)&(gg-bb>10))|((gg-rr>3)&(gg-bb>65)&(gg>128))
    trim[(yy>1615)&vegetation]=cv2.GC_BGD
    # Local classifiers can confidently recognize green/blue-green treetops and bright flowers.
    trim[(yy<top+6)&vegetation]=cv2.GC_BGD
    model=np.zeros((1,65),'float64');cv2.grabCut(cv2.cvtColor(orig,cv2.COLOR_RGB2BGR),trim,None,model,model.copy(),5,cv2.GC_INIT_WITH_MASK)
    hard=large_part((trim==1)|(trim==3))
    # Any tiny dark rail artifacts beneath the approved wheel edges are disconnected.
    closed=cv2.morphologyEx(hard,cv2.MORPH_CLOSE,np.ones((3,3),'uint8'))
    holes=binary_fill_holes(closed).astype('uint8')-closed
    n,labels,stats,_=cv2.connectedComponentsWithStats(holes,8)
    for k in range(1,n):
        if stats[k,cv2.CC_STAT_AREA]<22:hard[labels==k]=1
    return cvblur(hard.astype('float32'),.72)

def crossfade_seam(a,b,col,w=86):
    """Join source-derived donors on a low-contrast path through the foliage/ripples."""
    h,width=a.shape[:2];span=98
    lo=max(2,col-span); hi=min(width-2,col+span)
    aa=cvblur(a.astype('float32'),2)[:,lo:hi];bb=cvblur(b.astype('float32'),2)[:,lo:hi]
    dif=np.sqrt(np.mean((aa-bb)**2,axis=2))
    cost=dif[0]+.0006*(np.arange(hi-lo)-(col-lo))**2
    parents=np.empty(dif.shape,'int16')
    idx=np.arange(hi-lo)
    for i in range(1,h):
        prev=np.vstack((np.r_[cost[0]+4,cost[:-1]]+.35,cost,np.r_[cost[1:],cost[-1]+4]+.35))
        pick=prev.argmin(axis=0);parents[i]=np.clip(idx+pick-1,0,hi-lo-1)
        cost=prev[pick,idx]+dif[i]+.0005*(idx-(col-lo))**2
    seam=np.empty(h,'float32'); j=np.argmin(cost)
    for i in range(h-1,-1,-1):seam[i]=j+lo;j=parents[i,j] if i else j
    seam=gaussian_filter1d(seam,6)[:,None]
    weight=smooth((np.arange(width)[None,:]-seam+w*.5)/w).astype('float32')[...,None]
    return a*(1-weight)+b*weight

def make_forest(back,x,y):
    x0=x[0,0]
    # Three specimens from the same existing bank, at the same vertical elevation.
    # Stretch only by small amounts. The manually chosen source intervals contain
    # unoccluded trees, no signal poles, no train and no sky in the lower half.
    sources=[(6840,6240,.82),(7530,9700,.92),(8498,6755,-.79),(9000,9715,.96)]
    cuts=[int(7485-x0),int(8520-x0),int(9020-x0)]
    stacked=None
    for i,(a,l,scale) in enumerate(sources):
        u=l+(x-a)*scale
        if i==0:u=np.clip(u,6000,6799)
        elif i==2:u=np.clip(u,6080,6795)
        else:u=np.clip(u,9665,10830)
        v=y+(u-x)*.0012
        # Loose crowns have slightly different height; the rail and grass stay level.
        v=v+(np.sin((x-a)*.004+i)*9+np.sin((x-a)*.011)*4)*smooth((1659-y)/98)
        # Use the verge immediately beyond the donor rails only; none of its steel
        # should become a second track in the original strip directly below the wheels.
        grade=1677.0+.00166*(x-6800); lastgrass=1670.0 if i!=1 and i!=3 else 1669.5
        grassv=np.minimum(lastgrass+1,lastgrass+y-grade)
        v=v+(grassv-v)*smooth((y-1635)/26)
        mat=sample(back,u,v,1800,1100).astype('float32')
        stacked=mat if stacked is None else crossfade_seam(stacked,mat,cuts[i-1],75)
    return stacked

def make_water(back,x,y):
    # Actual rippled water immediately alongside the train. Match depth/band
    # height using a gentle y offset and stitch below the subtle far-bank reflections.
    x0=x[0,0]
    sources=[(6860,6060,.88),(7710,9700,.81),(8610,6670,-.83),(9100,9760,.86)]
    cuts=[int(7660-x0),int(8595-x0),int(9120-x0)]
    out=None
    for i,(a,l,k) in enumerate(sources):
        u=l+(x-a)*k
        if i in (0,2):u=np.clip(u,5220,6829)
        else:u=np.clip(u,9660,10815)
        v=y+3*np.sin((x-a)*.003+i)+2*np.sin((x-a)*.009)+.002*(u-x)
        mat=sample(back,u,v,3000,2150).astype('float32')
        out=mat if out is None else crossfade_seam(out,mat,cuts[i-1],108)
    return out

def harmonize(original,candidate,invalid,span):
    # Match native ambient colour at the lip of the removal. Work in low
    # frequencies, keeping the authentic donor branches, leaves and ripples sharp.
    known=1.-invalid.astype('float32')
    gap=(original.astype('float32')-candidate)*known[...,None]
    extrap=np.zeros_like(candidate); weight=np.zeros_like(known)
    for s in (8,22,52,102):
        mass=cvblur(known,s)
        d=cvblur(gap,s)/np.maximum(mass[...,None],.0015)
        take=(1-weight)*smooth((mass-.018)/.20)*(.86 if s<100 else .6)
        extrap+=np.clip(d,-75,75)*take[...,None]; weight+=take
    dist=cv2.distanceTransform((known<.1).astype('uint8'),cv2.DIST_L2,5)
    return np.clip(candidate+extrap*np.exp(-dist/span)[...,None],0,255)

def water_matte(orig,xx,yy,clean):
    x=xx[0]
    t=interp(x,[(6848,2328),(6883,2316),(6950,2293),(7180,2282),(7580,2292),
        (7988,2296),(8160,2298),(8410,2305),(8720,2305),(9130,2316),(9470,2318),
        (9605,2320),(9638,2340),(9670,2385)])[None,:]
    bottom=interp(x,[(6848,2540),(6880,2586),(6960,2611),(7130,2605),(7280,2636),
        (7475,2639),(7780,2643),(7990,2628),(8160,2634),(8450,2685),
        (8560,2658),(8880,2662),(9260,2680),(9420,2695),(9520,2660),
        (9590,2650),(9634,2602),(9670,2555)])[None,:]
    side=interp(yy[:,0],[(2230,6916),(2280,6900),(2317,6888),(2340,6882),
        (2400,6881),(2480,6882),(2550,6888),(2590,6886),(2625,6912),(2700,7090)])[:,None]
    right=interp(yy[:,0],[(2230,9490),(2280,9605),(2330,9633),(2360,9640),
        (2420,9640),(2520,9638),(2570,9639),(2602,9628),(2640,9607),(2720,9505)])[:,None]
    # Surface divides remain horizontal. Vary the lateral silhouette from row to row at
    # a few pixels, following the actual rippled reflection rather than an opaque rect.
    swim=2.6*np.sin(yy*.204)+2.4*np.sin(yy*.091+.4)+1.4*np.sin(yy*.46)
    lateral=smooth((xx-side+swim+8)/14)*smooth((right-xx+swim+9)/15)
    top=smooth((yy-t+5)/30)
    bottom_weight=smooth((bottom-yy+14)/36)
    raw=orig.astype('float32'); r,g,b=raw.transpose(2,0,1)
    # Creamy reflected trim remains visible beyond the soft geometric bottom envelope.
    pale=smooth((r-g+48)/39)*smooth((r-79)/75)*smooth((g-95)/42)
    tail=smooth((bottom-yy+38)/32)*smooth((yy-bottom+40)/32)*pale
    geom=lateral*top*np.maximum(bottom_weight,tail)
    # More blue-green pond is transmitted in windows and dark regions; the ivory
    # band must retain its contrast and hence its inferred stronger optical weight.
    need=np.max(np.maximum((raw-clean)/np.maximum(2,255-clean),(clean-raw)/np.maximum(2,clean)),axis=2)
    dense=smooth((yy-t-30)/40)*smooth((bottom-yy-14)/40)
    # The opaque carriage occludes the house/forest in the reflected ray too:
    # it must not become transparent bodywork when translated across a bright
    # house. The water tint and all native ripples are already present in raw.
    # Use the thinner optical mix primarily on the broken silhouette and roof.
    cab=1-.15*smooth((xx-9270)/300)
    in_body=(.49+.39*cab+.050*pale)*dense
    alpha=geom*np.maximum(in_body,np.clip(.12+.88*np.maximum(need,.26+.20*dense),.12,.96))
    return geom,alpha

def process(name):
    box=BOXES[name];water=name=='trainReflection'; origin=(3000,2150) if water else (1800,1100)
    back=read('water-working.png' if water else 'track-working.png')
    orig=boxcrop(back,box,*origin);x,y=grid(box)
    if not water:
        alpha=train_shape(orig,x,y)
        hard=(alpha>.09).astype('uint8')
        # The verge was already in the train's shadow. Reconstruct it as one strip
        # under the parked train and match the untouched steel at its lower edge.
        grade=1677.0+.00166*(x-6800)
        lower=(smooth((x-6798)/53)*(1-smooth((x-9605)/65))*
               smooth((y-1594)/37)*(1-smooth((y-grade-2)/5)))
        region=np.maximum(hard,lower>.15).astype('uint8')
        dist=cv2.distanceTransform(1-region,cv2.DIST_L2,5)
        expanded=(1-smooth((dist-3)/57))*(1-smooth((y-grade-2)/5))
        cm=np.maximum(alpha,expanded)
        valid=cv2.dilate(region,np.ones((15,15),'uint8'))
        candidate=make_forest(back,x,y)
        clean=harmonize(orig,candidate,valid,39)
    else:
        candidate=make_water(back,x,y)
        guess,_=water_matte(orig,x,y,candidate)
        # Keep reflected body pigment out of the border-matching estimates,
        # including its thin broken terminal glints below the reflected roof.
        solid=(guess>.06).astype('uint8')
        solid=cv2.morphologyEx(solid,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(61,23)))
        dist=cv2.distanceTransform(1-solid,cv2.DIST_L2,5)
        invalid=(dist<22).astype('uint8')
        clean=harmonize(orig,candidate,invalid,84)
        approx,alpha=water_matte(orig,x,y,clean)
        # Per-pixel transmission matches underlying water intensity, with no bright box.
        # Remove only the portion for which a genuine train contribution was identified.
        cm=np.maximum(approx,1-smooth((dist-3)/42))
    # Separate opaque subject paint from its previous background, allowing original
    # fine outlines and ripples to retain their brightness when moved to other colours.
    raw=orig.astype('float32');plate=raw+(clean-raw)*cm[...,None]
    # Preserve antialiased fringe hues where the necessary opacity is greater
    # than a geometric/Gaussian estimate. Hold the geometric footprint stable.
    needed=np.maximum((raw-plate)/np.maximum(1,255-plate),(plate-raw)/np.maximum(1,plate)).max(axis=2)
    alpha=np.maximum(alpha,np.minimum(needed,np.minimum(1,alpha*2.4)))
    a=alpha[...,None]; fg=np.clip(plate+(raw-plate)/np.maximum(.035,a),0,255)
    sprite=np.dstack((rgb(fg),rgb(255*alpha)))
    for fn,arr in [('sprite',sprite),('clean',rgb(clean)),('clean-mask',rgb(cm*255))]:
        Image.fromarray(arr).save(D/f'{name}-{fn}.png',compress_level=5)
    residual=abs((fg*a+plate*(1-a))-raw); print(name,box,'diff',np.percentile(residual,[50,90,99,99.99]),'bounds',Image.fromarray(rgb(255*alpha)).getbbox(),flush=True)
    wider=(box[0]-250,max(origin[1],box[1]-68),box[2]+225,min(origin[1]+back.shape[0],box[3]+36))
    wide=Image.fromarray(boxcrop(back,wider,*origin));wide.paste(Image.fromarray(rgb(plate)),(250,box[1]-wider[1]))
    wide.thumbnail((1640,420));wide.save(D/f'{name}-cleared.jpg',quality=95)
    test=Image.new('RGB',(box[2]-box[0],box[3]-box[1]),(92,102,121) if not water else (46,135,155))
    test.paste(Image.fromarray(sprite),mask=Image.fromarray(sprite[:,:,3]));test.thumbnail((1540,360));test.save(D/f'{name}-test.jpg',quality=94)
    return dict(id=name,box=box,sprite=name+'-sprite.png',clean=name+'-clean.png',cleanMask=name+'-clean-mask.png')

if __name__=='__main__':
    entries=[process(s) for s in ('train','trainReflection')]
    (D/'manifest.json').write_text(json.dumps({'subjects':entries},indent=2),encoding='utf-8')
