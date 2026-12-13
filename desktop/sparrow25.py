"""Generate perch25.png. Independent articulated orthographic sparrow rig.
All shapes are rendered with per-sample depth. Distances in native 7680 px.
Python 3.11+, NumPy and Pillow. No source art or runtime dependencies.
"""
import math
import os
import sys
from pathlib import Path
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
BASE=Path(__file__).parent
W,H=184,184
PX,PY=92,165
C,R=16,18
P=math.pi
def v(*x): return np.array(x,dtype=np.float32)
def unit(x): return x/max(np.linalg.norm(x),1.e-10)
def mix(a,b,t): return a+(b-a)*t
def smooth(t):
    a=np.clip(t,0,1); return a*a*(3-2*a)
def ease(t,l=0,h=1):
    t=min(1,max(0,(t-l)/(h-l)))
    return t*t*(3-2*t)
def sin(a): return math.sin(a)
def cos(a): return math.cos(a)
def ry(a): return v((cos(a),0,-sin(a)),(0,1,0),(sin(a),0,cos(a)))
def rx(a): return v((1,0,0),(0,cos(a),-sin(a)),(0,sin(a),cos(a)))
def rz(a): return v((cos(a),-sin(a),0),(sin(a),cos(a),0),(0,0,1))
def blend(a,b,k):
    return np.array(a,np.float32)+(np.asarray(b,np.float32)-a)*np.asarray(k)[...,None]
def shade(c,s):return np.array(c,np.float32)*np.asarray(s)[...,None]
def feather(x,y,z):
    # A continuous fine feather field in each part's object space.
    p=x*.8+z*.48+y*.28
    a=p*(12+1.3*y)-3.2*y*y+.9*np.sin(9*p+2*y)
    b=x*29-z*18+y*5+3*y*y
    return (np.sin(a)*.52+np.sin(b)*.31+np.sin(b*2.46+np.cos(a*2))*.25+
            np.sin(1.7*a+.63*b)*.22)
class Painter:
    def __init__(self,ss,yaw):
        self.ss=ss
        self.r=np.zeros((H*ss,W*ss,4),np.uint8)
        self.z=np.full((H*ss,W*ss),-1000,np.float32)
        self.cam=rx(-.066)
        self.light=unit(v(.52*cos(yaw),-.79,.40+.1*sin(yaw)))
    def tile(self,left,top,right,bottom):
        s=self.ss
        xs=max(0,int((left+PX)*s)-1); xe=min(W*s,int((right+PX)*s)+2)
        ys=max(0,int((top+PY)*s)-1); ye=min(H*s,int((bottom+PY)*s)+2)
        sl=np.s_[ys:ye,xs:xe]
        x=(np.arange(xs,xe,dtype=np.float32)+.5)/s-PX
        y=(np.arange(ys,ye,dtype=np.float32)[:,None]+.5)/s-PY
        return x,y,self.z[sl],self.r[sl]
    def orb(self,center,rot,scale,col,edge=(69,42,23),grain=0,ink=.30,gloss=.13):
        # Intersect orthographic rays with oriented quadric, retain nearest hit.
        c=self.cam@center
        m=self.cam@rot*np.asarray(scale,dtype=np.float32)
        ex,ey,_=np.sqrt((m*m).sum(axis=1))
        x,y,Z,R=self.tile(c[0]-ex,c[1]-ey,c[0]+ex,c[1]+ey)
        x=x-c[0]; y=y-c[1]
        inv=np.linalg.inv(m)
        q=inv.T@inv
        b=q[0,2]*x+q[1,2]*y
        d=b*b-q[2,2]*(q[0,0]*x*x+2*q[0,1]*x*y+q[1,1]*y*y-1)
        z=(np.sqrt(np.maximum(0,d))-b)/q[2,2]
        ix=(d>=0)&(z+c[2]>Z)
        if not ix.any():return
        Z[ix]=z[ix]+c[2]
        xy=np.array([np.broadcast_to(x,d.shape)[ix],np.broadcast_to(y,d.shape)[ix],z[ix]])
        nx,ny,nz=q@xy
        invn=1/np.sqrt(nx*nx+ny*ny+nz*nz)
        nx*=invn; ny*=invn; nz*=invn
        light=np.clip(nx*self.light[0]+ny*self.light[1]+nz*self.light[2],-1,1)
        u,h,w=inv@xy
        if callable(col): rgb=col(u,h,w,light,nz)
        else:
            noise=feather(u,h,w)*grain if grain else 0
            rgb=shade(col,.89+light*.22+noise)
            rgb+=np.maximum(0,light[:,None])**4*v(90,66,40)*gloss
        e=smooth((ink-nz)/max(.03,.67*ink))
        rgb=blend(rgb,edge,e*.85)
        R[ix]=np.column_stack((np.clip(rgb,0,255),np.full_like(z[ix],255)))
    def pod(self,x,y,half,depth,color,edge=(43,25,17),grain=0,ink=.30,gloss=.11,guide=None):
        delta=y-x
        axis=unit(delta)
        g=v(0,0,1) if guide is None else guide
        if abs(axis@g)>.995:g=v(0,1,0)
        side=unit(np.cross(g,axis))
        other=np.cross(axis,side)
        self.orb((x+y)*.5,np.column_stack((axis,side,other)),(.5*np.linalg.norm(delta),half,depth),color,edge,grain,ink,gloss)
    def tri(self,abc,col):
        a,b,c=[self.cam@i for i in abc]
        x,y,Z,R=self.tile(*np.minimum(np.minimum(a,b),c)[:2],*np.maximum(np.maximum(a,b),c)[:2])
        d,e=b-a,c-a
        det=d[0]*e[1]-d[1]*e[0]
        if abs(det)<1e-8:return
        u=((x-a[0])*e[1]-(y-a[1])*e[0])/det
        t=((y-a[1])*d[0]-(x-a[0])*d[1])/det
        z=a[2]+u*d[2]+t*e[2]
        m=(u>=0)&(t>=0)&(u+t<=1)&(z>Z)
        Z[m]=z[m]; R[m]=[*col,255]
    def image(self):
        im=Image.fromarray(self.r)
        return im.resize((W,H),Image.Resampling.LANCZOS) if self.ss>1 else im

def chest(u,h,w,light,nz):
    grain=feather(u+.53*h+.32*h*h,.6*h+.25*u,np.abs(w)+.25*u)
    highlight=smooth((light+.24)*.95)
    c=blend(v(143,140,137),v(248,232,215),highlight)
    c+=shade(v(20,16,13),grain*(.63+.50*np.cos(h*3)))
    c+=shade(v(12,11,7),smooth((u-.04)*1.9))
    cape=smooth((-u-.12)*2.9)*smooth((.04-h)*3.32)
    c=blend(c,v(130,77,42),cape*.94)
    c-=shade(v(36,27,16),smooth((-.075-h)*3.85))
    c+=shade(v(85,65,44),smooth((.5-nz)*3)*smooth((u+.05)*1.74))
    return c
def cap(x,h,w,light,nz):
    noise=feather(x,h,np.abs(w))
    cheek=blend(v(183,169,148),v(252,242,222),smooth((light+.78)*.77))
    mask=.03-.18*x+.096*np.sin(4*x)
    top=-.35+.04*np.cos(5*x)+.13*x
    brow=smooth((mask-h)*20)
    bib=smooth((x-.867)*17+.92*h)*smooth(6*(h+.35))
    dark=blend(v(30,22,22),v(65,41,28),smooth(1-x))
    c=blend(cheek,dark,np.maximum(brow,bib))
    crown=blend(v(97,47,19),v(211,111,32),smooth((light+.84)*.66))
    crown+=shade(v(29,21,13),np.maximum(0,light)**6)
    c=blend(c,crown,smooth(22*(top-h)))
    c+=shade(v(16,13,8),noise)
    c+=shade(v(78,52,23),smooth((.515-nz)*4)*smooth((x+.1)*2))
    # Eye sockets are laid directly on the cranium to avoid a protruding silhouette.
    u=.806*x-.592*np.abs(w)
    g=h+.190
    r=np.sqrt(u*u+g*g)
    c=blend(c,v(254,235,202),1-smooth((r-.265)*24))
    c=blend(c,v(95,64,43),1-smooth((r-.17)*25))
    c=blend(c,v(28,15,13),1-smooth((r-.139)*29))
    c=blend(c,v(250,244,215),1-smooth((np.sqrt((u-.056)**2+(g+.061)**2)-.036)*26))
    return c

def pose(turn=0,look=0,flap=0,ss=3):
    # The neck initiates the turn, then the body pivots and the tail follows.
    yaw=P*ease(turn,.065,.935)
    face=P*(.5*ease(turn,0,.456)+.5*ease(turn,.502,.91))
    tail=P*ease(turn,.148,1)
    b=ry(yaw)
    p=Painter(ss,yaw)
    spring=sin(P*turn)**2
    center=v(-5*cos(yaw),-50-2.4*spring,0)
    # Legs pivot independently and step, maintaining purchase on the perch.
    for k in (-1,1):
        t=turn-(.14 if k==1 else 0)
        first=ease(t,.04,.42)
        second=ease(t,.50,.86)
        rise=sin(P*first)+sin(P*second)
        step=.5*P*(first+second)
        foot=ry(step)
        footpos=v(-5*cos(step)-12*k,-5.8*rise,11*k*cos(step))
        knee=center+v(-7*k,24,k*11*cos(yaw))
        ankle=footpos+foot@v(-3,-8,k*1)
        p.pod(knee,ankle+v(0,1,0),2.22,2.1,(116,62,29),ink=.64)
        p.pod(ankle-v(0,2,0),footpos+foot@v(2,1,0),1.91,1.86,(180,110,48),ink=.57)
        for j in (-1,0,1):
            tip=footpos+foot@v(12-abs(j)*2,-.1,j*4)
            p.pod(footpos+foot@v(-1,-.5,0),tip,1.51,1.25,(229,165,92),ink=.48)
            p.pod(tip-foot@v(3,0,0),tip+foot@v(2,.7,0),.81,.75,(77,48,30))
        p.pod(footpos,footpos+foot@v(-7,.53,0),1.13,1.14,(136,74,37))
    # Rectrices and upper/under tail coverts.
    root=center+b@v(-26,2,0)
    for i in range(-3,4):
        tr=ry(tail)
        p.pod(root+b@v(2,i*.36,i*2),root+tr@v(-37+abs(i)*1.5,14+.6*abs(i)-spring*9,i*4.0),
              3.9,3.53,(93+5*abs(i),57+4*abs(i),31+2*abs(i)),edge=(40,23,16),grain=.084,guide=tr@v(0,0,1),ink=.48)
    p.orb(center,b@rz(-.4),(40.8,35,32),chest,edge=(78,55,43),ink=.24)
    # Each wing has primary, secondary and covert feather layers with independent folding.
    for k in (-1,1):
        root=center+b@v(0,-19,21*k)
        m=b@ry(-flap*.73*k)@rz(1.79*flap+.18*sin(P*turn))
        guide=m@v(0,0,k)
        def at(u,y,z):return root+m@v(u,y,z*k)
        for i in range(7):
            j=i/6
            tip=at(-51+13*j-13*flap-6*sin(P*j),23+14*j+8*flap*j+flap*(j-.5)*25,-9+13*j)
            base=at(-9+12*j,1+9*j,2+6*j)
            p.pod(base,tip,4.5,3,(50+40*j,26+22*j,18+7*j),grain=.09,ink=.6,guide=guide)
            p.pod(base+guide*1.3,tip+guide*2.17,1.7,1.7,(201-94*j,121-57*j,57-34*j),grain=.12,ink=.29,guide=guide)
        for i in range(6):
            j=i/5
            base=at(-1+5*j,2+4*j,1+4*j)
            tip=at(-35+13*j,12+18*j,6+4*j)
            p.pod(base,tip,4.5,4.3,(153,77,28),grain=.083,ink=.43,guide=guide)
            p.pod(mix(base,tip,.56)+guide*3,tip+guide*1.8,3,2,(47,33,24),grain=.11,ink=.25,guide=guide)
            p.pod(mix(base,tip,.64)+guide*4,mix(base,tip,.77)+guide*4.1,1.01,1,(178,112,54),ink=.19,guide=guide)
        p.pod(at(13,3,1),at(-26,14,10),12.1,9,(168,84,32),grain=.13,ink=.41,guide=guide)
    # The shoulder mantle hides the base of the head. Freely tracking neck.
    neck=center+b@v(13,-23,0)
    hm=ry(face)@rz(.41*look-.066*spring)
    head=neck+ry(face)@v(5+3.2*look,-11+5*look,0)
    p.orb(neck,b@rz(-.45),(25.5,20,24),chest,ink=.18,edge=(93,71,49))
    p.orb(head,hm,(23.8,22.2,22.8),cap,ink=.31,edge=(47,26,12))
    def H(u,h,z):return head+hm@v(u,h,z)
    up=H(19,-1.8,0); chin=H(19,14,0)
    tip=H(32.8,7,0); tip2=H(31,8.4,0)
    for k in (-1,1):
        root=H(19.2,5.7,8.2*k)
        pt2=H(18.4,7.4,8*k)
        p.tri([root,up,tip],(250,202,104))
        p.tri([pt2,chin,tip2],(182,103,33))
        p.tri([root,pt2,tip],(62,36,22))
        p.tri([tip,pt2,tip2],(65,36,16))
        p.pod(root,tip,.72,.73,(74,43,16),ink=.08)
        p.pod(chin,tip2,.53,.5,(80,50,16),ink=.06)
    p.pod(up,tip,.95,.96,(255,243,192),ink=.08)
    return p.image()

def render(i):
    if i<192: return pose(turn=i/191)
    if i<224:return pose(look=(i-192)/31)
    return pose(flap=(i-224)/63)
def test():
    im=Image.new('RGB',(W*6,H*3),'#789572')
    for i,j in enumerate([0,16,34,51,68,83,96,115,132,153,173,191,200,223,235,252,270,287]):
        m=render(j)
        im.paste(m,(W*(i%6),H*(i//6)),m)
    im.resize((W*6*2,H*3*2),Image.Resampling.BICUBIC).save(BASE/'qa/sparrow25turns.png')
if __name__=='__main__':
    if '--test' in sys.argv: test()
    else:
        atlas=Image.new('RGBA',(C*W,R*H))
        with ProcessPoolExecutor(max_workers=6) as pool:
            for i,im in enumerate(pool.map(render,range(C*R),chunksize=4)):
                if i==0:side=im
                if i==191: im=side.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                box=im.getbbox()
                if min(box[0],box[1],W-box[2],H-box[3])<2: print('edge',i,box)
                atlas.paste(im,(W*(i%C),H*(i//C)))
        atlas.save(BASE/'assets/perch25.png')
