from pathlib import Path
import math,json
import cv2
import numpy as np
from PIL import Image
from scipy.spatial import Delaunay
from scipy.interpolate import PchipInterpolator
from prepare import HERE,DEST,W,H
cv2.setNumThreads(3)
PX,PY=46,48
CW,CH=792,590
root=np.array([359.,482.])
core=np.array(Image.open(HERE/'core.png').convert('RGBA'))
whole=np.array(Image.open(HERE/'sprite.png').convert('RGBA'))
ears=[np.array(Image.open(HERE/(n+'.png')).convert('RGBA')) for n in ('back','long')]
def smooth(x,a,b):
    z=np.clip((x-a)/(b-a),0,1);return z*z*(3-2*z)
def pm(a):
    b=a.astype(np.float32)/255.;b[:,:,:3]*=b[:,:,3:4];return b
def unpack(a):
    rgb=np.divide(a[:,:,:3],np.maximum(a[:,:,3:4],1e-7))
    result=np.uint8(np.rint(np.dstack([np.clip(rgb,0,1),a[:,:,3].clip(0,1)])*255))
    result[result[:,:,3]<=1]=0
    return Image.fromarray(result)
def over(bg,fg):return fg+bg*(1-fg[:,:,3:])
def swivel_mix(a,b,t):
    if t<=.001:return a
    if t>=.999:return b
    def distance(layer):
        inside=np.uint8(layer[:,:,3]>.42)
        return cv2.distanceTransform(inside,cv2.DIST_L2,3)-cv2.distanceTransform(1-inside,cv2.DIST_L2,3)
    newalpha=np.clip((distance(a)*(1-t)+distance(b)*t)*.75+.5,0,1)[:,:,None]
    raw=a*(1-t)+b*t
    return np.concatenate([raw[:,:,:3]/np.maximum(raw[:,:,3:4],.001)*newalpha,newalpha],axis=2)
def rigid(mat,source):
    return cv2.warpAffine(source,np.float32(mat),(CW,CH),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
def spin(v,center,angle):
    a=np.deg2rad(angle);c=np.cos(a);s=np.sin(a);d=v-center
    return center+np.stack((c*d[...,0]-s*d[...,1],s*d[...,0]+c*d[...,1]),axis=-1)
# Hock and toe, forepaw, head, spine and two independently delayed ears.
times=[0,.14,.28,.46,.64,.78,.91,1]
hop_states=np.array([
[0,0,0,0,0,0,0,0,0,0,0],[-8,0,-1,0,-7,0,-3,.105,-.035,-7,-2],
[-40,14,-62,17,-10,-16,-13,-.015,.064,-16,-10],[-81,-17,-126,-49,5,-37,-17,-.018,.097,-28,-17],
[-27,-18,-45,-42,44,-12,-11,.008,.055,-8,-11],[18,-11,26,-16,57,19,-4,.032,.011,14,6],
[7,4,10,4,10,6,1,.105,-.045,6,11],[0,0,0,0,0,0,0,0,0,0,0]],dtype=float)
hop_curve=PchipInterpolator(times,hop_states,axis=0)
def graze(p):return np.array([1.5*p,-.8*p,2*p,0,-3*p,5*p,7.7*p,.032*p,-.014*p,8*p,-10*p])
def body_points(points,v):
    hx,hy,tx,ty,fx,fy,pitch,compress,stretch,_,_=v
    x=points[:,0];y=points[:,1];base=points.astype(float).copy()
    base[:,0]+=(x-332)*stretch;base[:,1]+=(482-y)*compress
    neck=smooth(x,447,534)
    base+=(spin(base,np.array([482.,367.]),pitch)-base)*neck[:,None]
    hind=(1-smooth(x,417,452))*smooth(y,354,464)
    foot=smooth(x,222,416)*smooth(y,425,472)
    base[:,0]+=hind*(hx+(tx-hx)*foot);base[:,1]+=hind*(hy+(ty-hy)*foot)
    front=smooth(x,382,438)*(1-smooth(x,500,536))*smooth(y,385,455)
    base[:,0]+=front*fx;base[:,1]+=front*fy
    return base
grid=np.array([(x,y) for y in list(range(0,H,27))+[H-1] for x in list(range(0,W,27))+[W-1]],float)
critical=np.array([(128,346),(178,392),(296,296),(340,350),(207,463),(192,473),(254,451),(350,460),(420,478),(414,407),(441,446),(491,461),(515,400),(531,298),(558,304),(583,316),(604,362),(643,431),(620,443)])
pts=np.unique(np.vstack((grid,critical)),axis=0)
tri=Delaunay(pts).simplices
yy,xx=np.indices((CH,CW),dtype=np.float32)
pmcore=pm(core);pmwhole=pm(whole);pmears=[pm(x) for x in ears]
ear_bases=[np.array([533.,308.]),np.array([558.,305.])]
def mesh(pose):
    dest=body_points(pts,pose)+[PX,PY];tar=dest[tri]
    labels=np.zeros((CH,CW),np.int32);transforms=[np.zeros((2,3),np.float32)]
    for i,(dst,src) in enumerate(zip(tar,pts[tri])):
        m=cv2.getAffineTransform(np.float32(dst),np.float32(src));transforms.append(m)
        cv2.fillConvexPoly(labels,np.int32(np.rint(dst*16)),i+1,shift=4)
    ms=np.asarray(transforms,np.float32)[labels]
    mx=ms[:,:,0,0]*xx+ms[:,:,0,1]*yy+ms[:,:,0,2];my=ms[:,:,1,0]*xx+ms[:,:,1,1]*yy+ms[:,:,1,2]
    return cv2.remap(pmcore,mx,my,cv2.INTER_LINEAR)
def render(pose):
    if np.max(np.abs(pose))<.0001:
        out=np.zeros((CH,CW,4),np.float32);out[PY:PY+H,PX:PX+W]=pmwhole;return unpack(out)
    surface=mesh(pose);canvas=np.zeros_like(surface)
    for j,(ear,pivot) in enumerate(zip(pmears,ear_bases)):
        off=body_points(pivot[None,:],pose)[0]-pivot+[PX,PY]
        angle=pose[6]*.80+pose[10-j]
        m=cv2.getRotationMatrix2D(tuple(pivot),-angle,1.);m[:,2]+=off
        canvas=over(canvas,rigid(m,ear))
    return unpack(over(canvas,surface))
def get_parts():
    paths={'rump':[(115,362),(121,311),(142,279),(174,244),(205,225),(262,207),(313,200),(346,209),(367,230),(383,279),(388,331),(383,382),(356,419),(323,437),(287,450),(234,455),(188,449),(150,434),(127,408)],
       'tail':[(76,358),(108,361),(126,373),(138,390),(151,410),(154,429),(144,442),(124,447),(99,433),(80,411)],
       'foot':[(184,457),(196,436),(220,427),(242,432),(245,450),(285,451),(347,449),(383,449),(408,458),(426,474),(424,485),(402,488),(364,484),(329,487),(299,485),(263,485),(226,485),(189,482),(181,479)]}
    parts={}
    for k,points in paths.items():
        a=np.zeros((H,W),np.uint8);cv2.fillPoly(a,[np.int32(points)],255,lineType=cv2.LINE_AA)
        parts[k]=pmwhole*(cv2.GaussianBlur(a,(0,0),1.2)/255.)[:,:,None]
    return parts
parts=get_parts()
def turn(q):
    if q<=0:return render(np.zeros(11))
    if q>=1:
        a=np.array(render(np.zeros(11)));m=np.float32([[-1,0,2*(root[0]+PX)],[0,1,0]])
        return Image.fromarray(cv2.warpAffine(a,m,(CW,CH),flags=cv2.INTER_NEAREST))
    c=np.cos(np.pi*q);s=np.sin(np.pi*q);sign=1 if c>=0 else -1
    bodyw=abs(c)+.15*s*s;ax,ay=root;reveal=smooth(s,.58,.92)
    plane=rigid([[sign*bodyw,0,ax-sign*bodyw*ax+PX],[0,1,PY-8*s*s]],pmcore)
    light=np.zeros_like(plane)
    for j,ear in enumerate(pmears):
        pivot=ear_bases[j];tip=np.array([390.,191.] if j==0 else [522.,87.]);v=tip-pivot
        target=np.array([c*v[0]+(-31 if j==0 else 26)*s, v[1]-(24 if j==0 else 0)*s*s])
        oldperp=np.array([-v[1],v[0]])/np.linalg.norm(v)
        newperp=np.array([-target[1],target[0]])/np.linalg.norm(target)*(.86+.14*c*c)
        newroot=np.array([ax+c*(pivot[0]-ax)+(-21 if j==0 else 17)*s,pivot[1]-8*s*s])+[PX,PY]
        cw=smooth(q,.45,.55)
        def earview(parity):
            mat=np.column_stack((target,parity*newperp))@np.linalg.inv(np.column_stack((v,oldperp)))
            return rigid(np.column_stack((mat,newroot-mat@pivot)),ear)
        visible=swivel_mix(earview(1),earview(-1),cw)
        light=over(light,visible)
    plane=over(light,plane)
    rumpx=252.;center=ax+sign*bodyw*(rumpx-ax);scale_x=.92+.14*s
    def oriented(f):
        vertical=1.03+.055*s*s
        return rigid([[f*scale_x,0,center+PX-f*scale_x*rumpx],[0,vertical,PY-7-.055*s*s*214]],parts['rump'])
    cw=smooth(q,.43,.57);rump=swivel_mix(oriented(1),oriented(-1),cw)
    for flip in (-1,1):
        fx=ax+flip*39
        feet=rigid([[flip*.15,0,fx+PX-flip*.15*309],[0,.55,474+PY-.55*477]],parts['foot'])
        plane=over(plane,feet*smooth(reveal,.83,.99))
    plane=over(plane,rump*reveal);dest=ax+c*(117-ax)
    def tail(f):
        sc=.84+.16*abs(c);return rigid([[f*sc,0,dest+PX-f*sc*117],[0,sc,408+PY-sc*407]],parts['tail'])
    return unpack(over(plane,swivel_mix(tail(1),tail(-1),cw)*reveal))
def sheets(name,imgs):
    DEST.mkdir(parents=True,exist_ok=True);rects=[x.getchannel('A').getbbox() for x in imgs]
    bounds=(min(b[0] for b in rects)-2,min(b[1] for b in rects)-2,max(b[2] for b in rects)+2,max(b[3] for b in rects)+2)
    w,h=bounds[2]-bounds[0],bounds[3]-bounds[1];cols,rows=4,3;per=cols*rows
    for idx in range(0,len(imgs),per):
        batch=imgs[idx:idx+per];nr=math.ceil(len(batch)/cols)
        page=Image.new('RGBA',(cols*(w+4),nr*(h+4)))
        for j,frame in enumerate(batch):
            cut=frame.crop(bounds);page.paste(cut,((j%cols)*(w+4)+2,(j//cols)*(h+4)+2))
        page.save(DEST/(name+str(idx//per)+'.webp'),method=3,quality=94,alpha_quality=100)
    return dict(n=len(imgs),w=w,h=h,ax=359+PX-bounds[0],ay=482+PY-bounds[1],cols=cols,per=per,pages=math.ceil(len(imgs)/per))
if __name__=='__main__':
    import sys
    sets={}
    for nm,count,fn in [('hop',48,lambda p:render(hop_curve(p))),('graze',24,lambda p:render(graze(p))),('turn',45,turn)]:
        if len(sys.argv)>1 and nm not in sys.argv[1:]:continue
        seq=[fn(v) for v in np.linspace(0,1,count)];sets[nm]=sheets(nm,seq)
        thumb=Image.new('RGB',(1050,190),'#b5d756')
        for i,j in enumerate(np.rint(np.linspace(0,count-1,5)).astype(int)):
            im=seq[j].copy();im.thumbnail((208,187));thumb.paste(im,(i*210,0),im)
        thumb.save(HERE/(nm+'-sample.jpg'),quality=95)
        (HERE/(nm+'-geometry.json')).write_text(json.dumps(sets[nm]),encoding='utf8')
    print(sets)
