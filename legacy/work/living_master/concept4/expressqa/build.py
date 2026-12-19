from pathlib import Path
import cv2
import numpy as np
from PIL import Image,ImageDraw
import json

D=Path(__file__).resolve().parent
OUT=D.parent/'assets'
MASTER=D.parents[1]
sheet=np.array(Image.open(OUT/'stock.png').convert('RGBA'))
old=np.array(Image.open(MASTER/'rail'/'train-sprite.png').convert('RGB'))
cv2.setNumThreads(2)

def smooth(t):
    t=np.clip(t,0,1)
    return t*t*(3-2*t)

# Bounds cut back only half of the source bellows. Two cars then share one
# flexible diaphragm, and the metal shells either side retain their actual ends.
rows={
    'be':dict(x=(93,2108),cut=[(707,965),(1235,1463)],band=(62,110),windows=(340,1560),
              roof=28,skirt=182,wheel=195,target=(52,207),kind='blue',head=True),
    'bm':dict(x=(94,2081),cut=[(707,965),(1235,1463)],band=(274,320),windows=(340,1855),
              roof=239,skirt=390,wheel=403,target=(52,207),kind='blue',head=False),
    're':dict(x=(43,2079),cut=[(721,974),(1201,1463)],band=(467,507),windows=(620,1854),
              roof=438,skirt=570,wheel=582,target=(75,208),kind='red',head=True),
    'rm':dict(x=(94,2080),cut=[(710,977),(1217,1479)],band=(630,668),windows=(340,1858),
              roof=612,skirt=713,wheel=725,target=(75,208),kind='red',head=False),
}
seats=[(398,300,483,346),(507,300,585,345),(620,299,701,344),
       (731,294,812,337),(843,292,924,336),(1667,277,1750,321),(1787,277,1872,321)]
def glass(r,variant):
    src=sheet.copy()
    top,bot=r['band'];left,right=r['windows']
    part=src[top:bot,left:right].astype('f')
    rr,gg,bb,aa=np.moveaxis(part,2,0)
    ink=(gg>rr+9)&(rr<125)&(gg<150)&(aa>130)
    n,labs,stats,_=cv2.connectedComponentsWithStats(ink.astype('uint8'))
    boxes=[]
    for idx in range(1,n):
        x,y,w,h,area=stats[idx]
        if not (32<w<85 and 18<=h<55 and area>600):continue
        inner=(labs[y:y+h,x:x+w]==idx).astype('uint8')
        dist=cv2.distanceTransform(inner,cv2.DIST_L2,5)
        interior=smooth((dist-.6)/3.7)
        x+=left;y+=top
        k=len(boxes);boxes.append((x,w))
        a,b,c,d=seats[(k*2+variant)%len(seats)]
        don=cv2.resize(old[b:d,a:c],(w,h),interpolation=cv2.INTER_AREA).astype('f')
        lum=.23*don[:,:,0]+.58*don[:,:,1]+.19*don[:,:,2]
        lum-=np.mean(lum)
        base=src[y:y+h,x:x+w,:3].astype('f')
        seat_color=(don-np.mean(don,axis=(0,1)))*np.float32([.56,.43,.34])+lum[:,:,None]*.10
        # Seats show through the lower portion of the smoked window. The source
        # glass texture and broad reflection on the upper portion stay in place.
        v=np.linspace(0,1,h)[:,None]
        amount=.16+.62*smooth((v-.24)/.65)
        target=base+seat_color*amount[:,:,None]*(.86+.13*np.sin(1.3*k+.7*variant))
        target+=np.float32([3.,8.,9.])*(.25+.75*v[:,:,None])
        new=base+(target-base)*interior[:,:,None]
        src[y:y+h,x:x+w,:3]=np.rint(np.clip(new,0,255)).astype('uint8')
    return src,boxes

def sample(src,x,y):
    a=src.astype('f');a[:,:,:3]*=a[:,:,3:4]/255
    result=cv2.remap(a,x.astype('f'),y.astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)
    alpha=result[:,:,3:4].clip(0,255)
    color=(result[:,:,:3]*255/np.maximum(alpha,.01)).clip(0,255)
    return np.dstack((color,alpha)).round().astype('uint8')

def railcar(key,variant=0,active=True):
    r=rows[key];src,windows=glass(r,variant)
    if r['head']:
        if key=='be':cx,cy,rx,ry=2001.5,112.,20.,9.
        else:cx,cy,rx,ry=250.4,510.2,19.,8.
        # Use the actual source bulb and reflector, never a floating marker.
        ys,xs=np.mgrid[:src.shape[0],:src.shape[1]]
        d=((xs-cx)/rx)**2+((ys-cy)/ry)**2
        window=1.-smooth((d-.18)/1.10)
        c=src[:,:,:3].astype('f')
        lum=.27*c[:,:,0]+.53*c[:,:,1]+.20*c[:,:,2]
        lamp=smooth((lum-77)/96)*window
        if active:
            target=np.dstack((.89*lum+38,.89*lum+29,.88*lum+15))
        else:
            target=np.dstack((.61*lum+80,.12*lum+17,.12*lum+14))
        src[:,:,:3]=np.rint(np.clip(c+(target-c)*lamp[:,:,None],0,255)).astype('uint8')
    lo,hi=r['x'];ref=np.arange(lo,hi,dtype='f')
    keep=np.ones(len(ref),bool)
    for a,b in r['cut']:keep&=(ref<a)|(ref>=b)
    scale=np.ones(len(ref),'f')
    for (start,width),(next_start,_) in zip(windows,windows[1:]):
        a=start+width+4;b=next_start-4
        # Compact only the surplus unpainted interval, and protect cab and bogie footprints.
        if a<455 or b>1700 or a>=b:continue
        scale-=.44*smooth((ref-a)/7)*smooth((b-ref)/7)
    ref=ref[keep];scale=scale[keep]
    cumulative=np.cumsum(scale)-scale[0]
    x=np.interp(np.arange(int(np.floor(cumulative[-1]))+1),cumulative,ref).astype('f')
    y=np.arange(238,dtype='f')
    targetRoof,targetSkirt=r['target']
    sy=np.where(y>targetSkirt,r['skirt']+(y-targetSkirt)*(r['wheel']-r['skirt'])/(220-targetSkirt),
            r['roof']+(y-targetRoof)*(r['skirt']-r['roof'])/(targetSkirt-targetRoof))
    sy=np.where(y<targetRoof,r['roof']+(y-targetRoof),sy)
    X,Y=np.meshgrid(x,sy)
    actual=sample(src,X,Y)
    # Confine each row to its own silhouette; never take ink from adjacent samples.
    lower={'be':204,'bm':411,'re':588,'rm':729}[key]
    upper={'be':0,'bm':214,'re':409,'rm':590}[key]
    actual[:,:,3]*=((Y<lower)&(Y>upper)).astype('uint8')
    if key=='rm':
        # This sheet ends at the wheels of the fourth drawing. Transplant two
        # complete, same-livery bogies and their wheel arches from the end car.
        yy=np.repeat(y[:,None],len(x),axis=1)
        for a,b,ta,tb,sa,sb in [(204,447,267,390,350,464),(1737,1998,1799,1924,1807,1926)]:
            donorX=sa+(X-ta)*(sb-sa)/(tb-ta)
            donorY=582+yy-220
            donor=sample(sheet,donorX,donorY)
            matte=smooth((X-a)/11)*smooth((b-X)/11)*smooth((yy-173)/12)
            matte*=1.-smooth((yy-221)/3)
            actual=(actual*(1-matte[:,:,None])+donor*matte[:,:,None]).round().astype('uint8')
    # Clear soft fringe or the next row below the wheel tread.
    ground=1.-smooth((y-220.5)/1.3)
    actual[:,:,3]=(actual[:,:,3]*ground[:,None]).round().astype('uint8')
    return Image.fromarray(actual)

def projected(im,family):
    a=np.array(im)
    y,x=np.mgrid[:a.shape[0],:a.shape[1]].astype('f')
    w=im.width
    xx=np.arange(w)
    # Resolve the two sampled vehicles onto the track's near-elevation view.
    # Below the painted wheel-arch line, inverse sampling is exactly a translation:
    # all twelve pairs of wheels keep their native circular tread and height.
    face,arch,lift=(383.,520.,98.) if family=='blue' else (405.,526.,122.)
    base=np.array([0.,face-10.,face+2.,arch-50.,arch-14.,arch+2.,594.])
    weight=np.array([1.,1.,.985,.43,.07,0.,0.])
    edge=np.minimum(xx-8,w-8-xx)
    taper=.65+.35*smooth((edge-12)/315)
    sy=np.empty_like(y)
    for i in range(w):
        projected_y=base-lift*taper[i]*weight
        sy[:,i]=np.interp(y[:,i]-.00125*(i-8),projected_y,base)
    out=sample(a,x,sy)
    # Suppress isolated near-transparent pixels left by source matte resampling.
    coverage=out[:,:,3]
    distance=cv2.distanceTransform(np.uint8(coverage<60),cv2.DIST_L2,5)
    out[:,:,3]=(coverage*(1-smooth((distance-1.2)/1.7))).round().astype('uint8')
    return Image.fromarray(out)

def assemble(family,target=9150):
    key=family[0]
    front=railcar(key+'e',0,True)
    tail=railcar(key+'e',0,False).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    middle=[railcar(key+'m',n+1) for n in range(4)]
    # Change the orientation of two unlettered intermediate coaches; their molded
    # door and roof details then alternate in the arrangement of a coupled set.
    middle[1]=middle[1].transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    middle[3]=middle[3].transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    units=[tail,*middle,front] if key=='b' else [front,*middle,tail]
    k=(target-16)/sum(u.width for u in units)
    units=[u.resize((round(k*u.width),round(k*u.height)),Image.Resampling.LANCZOS) for u in units]
    w=16+sum(u.width for u in units)
    im=Image.new('RGBA',(w,594))
    baseY=round(568-220*k)
    joins=[];left=8
    for i,u in enumerate(units):
        if i:
            joins.append(left)
            dock=ImageDraw.Draw(im)
            a=round(568-17*k);m=round(k*15)
            dock.rounded_rectangle((left-m,a,left+m,a+round(4*k)),radius=2,fill=(62,68,69,255))
            dock.line((left-m,a,left+m,a),fill=(117,121,116,255),width=1)
        im.alpha_composite(u,(left,baseY));left+=u.width
    im=projected(im,family)
    im.save(OUT/('express-'+family+'.png'),compress_level=4)
    bg=Image.new('RGBA',im.size,(125,142,142,255));bg.alpha_composite(im)
    bb=im.getchannel('A').getbbox()
    proof=bg.crop((0,bb[1]-12,w,bb[3]+9));proof.thumbnail((2210,300),Image.Resampling.LANCZOS)
    proof.convert('RGB').save(D/(family+'-whole.jpg'),quality=97)
    # Joints and both ends are proofed at a larger scale on a coloured background.
    contact=Image.new('RGB',(1250,600),(106,125,126))
    for j,c in enumerate([200,joins[0],joins[1],joins[2],joins[3],joins[4],w-200]):
        crop=bg.crop((max(0,c-200),bb[1]-6,min(w,c+200),bb[3]+5))
        crop.thumbnail((300,250),Image.Resampling.LANCZOS)
        contact.paste(crop.convert('RGB'),((j%4)*312,(j//4)*300))
    contact.save(D/(family+'-details.jpg'),quality=95)
    print(family,'width',w,'scale',k,'bounds',bb,'joins',joins,'unit_widths',[u.width for u in units],flush=True)
    return {'image':'express-'+family+'.png','size':list(im.size),'bounds':list(bb),
        'wheel_local':[8,568],'slope':.00125,'joints':joins,'car_widths':[u.width for u in units]}

if __name__=='__main__':
    records={k:assemble(k) for k in ['blue','red']}
    for color,(x,y) in {'blue':(3926,1106),'red':(4872,1108)}.items():
        records[color].update(world_top_left=[x,y],world_contact=[x+8,y+568],
            world_joints=[x+j for j in records[color]['joints']],
            reflection='express-'+color+'-water.png',reflection_top_left=[x-36,3291-y])
    (OUT/'express-placement.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
