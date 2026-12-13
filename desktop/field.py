"""Build the paddy worker animation sheets from articulated profiles.
Run with Python + Pillow for artwork changes. The installed app uses only PNGs.
Coordinates are in hundredths of standing height, measured up from the soil.
"""
import math as m
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw, ImageFilter, ImageChops

OUT = Path(__file__).resolve().parent / 'assets'
CELL, N, HEIGHT, SOIL = 64, 16, 40, 53
# Draw at high resolution in local coordinates, then sample at plate density.
S = 4
SIZE = CELL * 100 * S // HEIGHT
PEOPLE = [
    # profile, shirt shadow/mid/sun, trousers, tenugui cloth
    ( 1, '#324d72', '#426e9e', '#8cbfdb', '#243c55', '#f5f1dc'),
    (-1, '#627b9a', '#c0d7db', '#fff9dd', '#2b4567', '#b04e3c'),
    (-1, '#714357', '#b76557', '#f2a779', '#254966', '#e4e6da'),
]

def add(p, dx, dy):
    return p[0]+dx, p[1]+dy

def mix(a,b,t):
    return a+(b-a)*t

def interp(a,b,t):
    return mix(a[0],b[0],t), mix(a[1],b[1],t)

def ramp(t, a, b):
    x = min(1., max(0., (t-a)/(b-a)))
    return x*x*(3.-2.*x)

def joint(a,b,upper,lower,side):
    """Two-link inverse kinematics. The lower arm folds away from the head."""
    dx,dy = b[0]-a[0], b[1]-a[1]
    d = max(1e-6,m.hypot(dx,dy))
    along = max(0., min(upper,(upper**2 - lower**2 + d*d)/(2*d)))
    across = side*m.sqrt(max(0.,upper**2-along**2))
    return add(a, (along*dx+across*dy)/d, (along*dy-across*dx)/d)

class Profile:
    def __init__(self,person):
        self.person = person
        self.sign,self.ink,self.mid,self.sun,self.pants,self.scarf = PEOPLE[person]
        # Keep the rice blades fixed in world space as the legs part and close.
        self.crop = self.stubble()

    def xy(self,p):
        return (round((80 + (p[0] - 12)*self.sign)*S), round((SOIL/HEIGHT*100+p[1])*S))

    def stubble(self):
        r = Random(3750+self.person)
        w = SIZE
        im = Image.new('L',(w,w),255)
        d = ImageDraw.Draw(im)
        d.rectangle([0,self.xy((0,-16))[1],w,w],0)
        for i in range(-80,100):
            tip = (i+r.uniform(-3,4), -r.uniform(16.,23.))
            d.polygon([self.xy((i-1.4,-15)), self.xy(tip), self.xy((i+1,-15))],0)
        return im.filter(ImageFilter.GaussianBlur(S*.68))

    def poly(self,pts,c):
        self.g.polygon([self.xy(p) for p in pts],c)

    def oval(self,p,rx,ry,c,tilt=0):
        co,si = m.cos(tilt),m.sin(tilt)
        self.poly([add(p,rx*m.cos(u)*co-ry*m.sin(u)*si, rx*m.cos(u)*si+ry*m.sin(u)*co)
                   for u in (i*m.pi/12 for i in range(24))], c)

    def segment(self,a,b,ra,rb,c):
        dx,dy = b[0]-a[0], b[1]-a[1]
        d = max(.001,m.hypot(dx,dy))
        nx,ny = dy/d,-dx/d
        self.poly([add(a,ra*nx,ra*ny),add(b,rb*nx,rb*ny),add(b,-rb*nx,-rb*ny),add(a,-ra*nx,-ra*ny)],c)
        self.oval(a,ra,ra,c)
        self.oval(b,rb,rb,c)

    def leg(self,hip,foot,near):
        k = joint(hip,foot,26.,26.,1)
        shade = self.pants if near else '#223345'
        self.segment(hip,k,6.0,4.25,shade)
        self.segment(k,foot,4.4,2.9,shade)
        if near:
            a = add(hip,-2.6,-1)
            b = add(k,-2.6,-1)
            self.segment(a,b,2.3,1,'#406183')
            self.segment(b,add(foot,-1,0),1.4,.9,'#354f6a')

    def arm(self,shoulder,wrist,near):
        e = joint(shoulder,wrist,17.1,16.3,-1)
        c = self.mid if near else self.ink
        self.segment(shoulder,e,4.9,3.6,self.ink)
        self.segment(add(shoulder,.45,-.55),add(e,.5,-.8),4.0,3.2,c)
        self.segment(e,wrist,3.55,2.1,'#324961' if near else '#26374b')
        self.segment(e,interp(e,wrist,.32),3.7,3.2,c)
        self.oval(add(wrist,.5,1.15),2.4,3.3,'#95715d' if near else '#63555a',-.34)
        if near:
            self.segment(add(shoulder,1,-2.),add(e,1.7,-1.8),2.2,.92,self.sun)
            self.segment(add(e,1.8,-1.),add(interp(e,wrist,.3),1.7,-.4),1.25,.8,self.sun)

    def seedlings(self,p,t):
        # A few spare seedlings for filling gaps, carried in the far hand.
        for n in range(-3,4):
            tip = add(p,2.1*n+1.2*m.sin(m.tau*4*t+n),-11-2.8*m.cos(n))
            self.poly([add(p,-1,2), add(p,n-.8,-7), tip, add(p,n+.6,-6), add(p,1,2)],
                      ('#556822','#89a832','#b6d746')[n%3])
        self.segment(add(p,0,1),add(p,0,5),1.3,2.,'#ab9250')

    def head(self,p,theta):
        co,si = m.cos(theta),m.sin(theta)
        def h(x,y): return add(p,x*co-y*si,x*si+y*co)
        self.oval(p,6.05,6.9,'#493e47',theta)
        self.poly([h(x,y) for x,y in [(1,-4),(6,-3),(7,2),(5.8,5),(2,6),(-1,4),(-2,0)]],'#bd8158')
        self.poly([h(x,y) for x,y in [(-7,-4),(-2,-3),(-1,4),(-3,9),(-9,10),(-7,5)]],self.scarf)
        self.oval(h(0,-3),13.9,3.,'#715238',theta)
        self.oval(h(0,-4.2),14.25,3.1,'#efbc64',theta)
        self.poly([h(x,y) for x,y in [(-14,-4),(-8,-6),(-6.5,-10),(-4,-11.3),(4,-11.3),
                                       (6.6,-10),(7.5,-6),(14,-4),(8,-3),(-7,-3)]],'#f7c363')
        light = self.sign
        self.poly([h(x*light,y) for x,y in [(-10,-5),(-7,-6.5),(-6,-10),(-3,-11.5),(3,-11.5),(5,-10),(-1,-9),(-3,-6)]],'#fff6bd')
        self.segment(h(-6,-6.6),h(6,-6.6),.75,.75,'#b77745')
        self.segment(h(-13,-4),h(9,-4),.65,.59,'#ffe590')

    def frame(self,t):
        w = SIZE
        im = Image.new('RGBA',(w,w))
        self.g = ImageDraw.Draw(im)
        # Each cycle has two different hand reaches and two transfers of weight.
        # Feet are pinned except while their individual swing phase is active.
        def step(a,b):
            go = ramp(t,a,a+.074)
            back = ramp(t,b,b+.076)
            return 22.*(go-back), -5.4*m.sin(m.pi*(go+back))
        f,fy = step(.333,.894)
        r,ry = step(.419,.806)
        front = ( f+9, fy)
        back  = ( r-9, ry)
        x = 22.*(ramp(t,.348,.468) - ramp(t,.818,.966))
        x += 1.55*m.sin(m.tau*(2*t+.48))
        a = ramp(t,.022,.153) - ramp(t,.257,.374)
        b = ramp(t,.478,.591) - ramp(t,.692,.834)
        pick = ramp(t,.163,.207) - ramp(t,.214,.273)
        tend = ramp(t,.594,.64) - ramp(t,.659,.726)
        low = a+b
        effort = pick+tend
        lean = (12.+self.person*1.3+4.4*m.cos(2*m.tau*t)+a*64.+b*55.+5.*effort)
        alpha = m.radians(lean)
        hip = (x-5.8*low, -47.9+4.8*low+1.35*effort)
        # Lower the pelvis at full stride rather than stretching the support leg.
        for foot,dx in ((front,2.2),(back,-2.3)):
            limit = foot[1]-m.sqrt(51.75**2-(foot[0]-hip[0]-dx)**2)
            hip = (hip[0],max(hip[1],limit))
        # Local spine axes, from pelvis towards nape and towards chest.
        sn,cs = m.sin(alpha), m.cos(alpha)
        def spine(u,v): return add(hip, sn*u+cs*v, -cs*u+sn*v)
        s = spine(28,0)
        head = add(spine(36.9,-1.4),1.6+low,-2.4-2.2*low)
        hand_a = add(s, 12+5*b-7*tend, 21.+3.*low+1.7*effort)
        hand_b = add(s, 8.-2.*low+4.*pick-7.*tend, 25.+2.2*low+2.*effort)
        if self.person==1:
            hand_a = add(hand_a, 2.5,-3.*(1-low))
        self.leg(add(hip,2.2,0),front,False)
        self.leg(add(hip,-2.3,0),back,True)
        if self.person==1:
            self.seedlings(hand_a,t)
        self.arm(spine(27,2.8),hand_a,False)
        self.oval(hip,8.5,6.8,self.pants,alpha)
        def jacket(coords,c): self.poly([spine(u,v) for u,v in coords],c)
        jacket([(-3,-9),(1,-10),(8,-8),(17,-10.6),(27,-9),(32,-6),(33,3),(27,8),
                (17,8),(8,6),(3,7),(-3,9)],self.ink)
        jacket([(-1,-8),(5,-7),(4,-9),(13,-8),(19,-10),(27,-8.7),(31,-5.9),(32,2),
                (24,4),(19,3),(13,6),(6,4),(2,6)],self.mid)
        jacket([(3,-8),(15,-10.2),(24,-10),(30,-7),(32,-4),(16,-7.1),(12,-6)],self.sun)
        jacket([(5,-6),(8,2),(5,6),(7,2)],self.ink)
        self.segment(spine(29,0),head,4.5,4.7,'#845955')
        jacket([(26,-8),(31,-7),(34,-6),(34,2),(31,6),(28,5),(30,1)],self.scarf)
        self.arm(spine(26,-2.2),hand_b,True)
        self.head(head, .115+.44*low+.035*m.sin(m.tau*5*t))
        im.putalpha(ImageChops.multiply(im.getchannel('A'),self.crop))
        # Filter in premultiplied space so the edges don't grow dark fringes.
        im = im.convert('RGBa').resize((CELL,CELL),Image.Resampling.LANCZOS)
        return im.filter(ImageFilter.GaussianBlur(.53+self.person*.045)).convert('RGBA')

def build():
    for i in range(len(PEOPLE)):
        worker = Profile(i)
        sheet = Image.new('RGBA',(CELL*N,CELL*N))
        for frame in range(N*N):
            sheet.paste(worker.frame(frame/(N*N)),(frame%N*CELL,frame//N*CELL))
        sheet.save(OUT/f'field{i}.png',compress_level=8)

if __name__ == '__main__':
    build()
