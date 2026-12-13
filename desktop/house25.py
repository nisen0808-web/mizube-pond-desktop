"""Generate the indoor actors from articulated walks, plant care and reading.

Each opening is a fixed camera. A foreground matte holds the balcony and door
in place. Pose at 60 samples/s, evaluate continuously between bracketing samples
in the renderer at display cadence. Only the atlases are needed at runtime.
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageChops
from math import cos, sin, pi, sqrt, atan2
ROOT = Path(__file__).resolve().parent
# (origin in the 1408-wide house study, width, height, atlas columns, atlas rows)
# Original stage origin of this study: x=6176, y=0, at 7680 across.
ROOMS = {
    'east': (552,426,148,120,24,24),
    'down': (466,686,180,128,24,20),
    'west': (272,440,132,116,16,17),
}
SS = 5
def smooth(t):
    t=max(0,min(1,t))
    return t*t*(3-2*t)
def ramp(t,a,b):
    return smooth((t-a)/(b-a))
def pause(t,a,b,c,d):
    return ramp(t,a,b)*(1-ramp(t,c,d))
def travel(t,a,b):
    # Accelerate and brake for the first and last sixth of the walk.
    k=.18
    z=(t-a)/(b-a)
    if z<=0:return 0,0
    if z>=1:return 1,0
    r=min(z,1-z)
    if r<k:
        q=r/k
        s=k*(q**3-.5*q**4)
        v=smooth(q)
    else:
        s=r-.5*k
        v=1
    f=s/(1-k)
    return (1-f if z>.5 else f),v
def add(p,q):return p[0]+q[0],p[1]+q[1]
def mul(p,k):return p[0]*k,p[1]*k
def mix(a,b,t):return add(mul(a,1-t),mul(b,t))
def normal(p,q):
    dx=q[0]-p[0];dy=q[1]-p[1];k=1/max(.0001,math.hypot(dx,dy))
    return -dy*k,dx*k
def joint(top,end,a,b,bend):
    # Two-bone inverse kinematics; bend is the sign of the limb's pole vector.
    d=max(.01,math.dist(top,end))
    h=(a*a-b*b+d*d)*.5/d
    return add(mix(top,end,h/d),mul(normal(top,end),bend*sqrt(max(0,a*a-h*h))))
def tint(c,f):
    if isinstance(c,str):c=tuple(int(c[i:i+2],16) for i in (1,3,5))
    return tuple(min(255,int(k*f)) for k in c[:3])

def view_mask(room):
    ox,oy,w,h,*_=ROOMS[room]
    canvas=Image.new('L',(w*SS,h*SS))
    d=ImageDraw.Draw(canvas)
    def fill(points,a=0):
        d.polygon([((x-ox)*SS,(y-oy)*SS) for x,y in points],a)
    def rect(x0,y0,x1,y1,a=0):
        fill([(x0,y0),(x0,y1),(x1,y1),(x1,y0)],a)
    if room=='down':
        # The moving sheer is composed in front. Leave reflected trees in the
        # glazed panels, and clear the wooden sliding-door crossbars entirely.
        rect(478,687,639.1,809,83)
        rect(549.9,687,639.1,809,252)
        rect(523,685,528.6,815)
        rect(545.1,685,550,815)
        rect(477,767.25,550,771)
        fill([(477,685),(493.6,685),(487,727),(484,757),(496,799),(475,810)])
        fill([(607,810),(618,797),(623,797),(626,792),(629,793),(628,785),(640,787),(645,811)])
    elif room=='east':
        rect(564,437,692,540,70)
        rect(568.8,436,639.1,540,251)
        rect(639,435,644.2,542)
        fill([(563,510.45),(696,505.65),(696,511.75),(563,516.30)])
        for i,x in enumerate((569.3,580.2,590.1,600.5,609.8,619.1,629.4,639,649.6,659.7,670.1,680.6,690.6)):
            rect(x-1.28,514-.335*i,x+1.25,542)
        fill([(555,541.1),(698,536.4),(698,546),(550,546)])
        fill([(660,429),(695,429),(695,509),(673,509),(677,492),(675,476)])
        # Preserve the ceramic pot and the lower shelf in front of a passing skirt.
        fill([(585,501),(587,497),(595,497),(598,501),(596,507),(587,507)])
        fill([(569,507.6),(610,506.2),(610,510),(570,512)])
    else:
        rect(281,447,395,550,81)
        rect(282,447,339.3,550,246)
        rect(339,446,345.3,553)
        fill([(275,522.6),(401,517.2),(401,523),(275,528.7)])
        for i,x in enumerate((291,304,318,330,340,352,364,375,386)):
            rect(x-1.28,525-.43*i,x+1.45,552)
        fill([(272,549.6),(401,544.35),(401,557),(272,557)])
        fill([(279,448),(304,448),(300,476),(292,501),(296,550),(278,550)])
    return canvas.filter(ImageFilter.GaussianBlur(.24*SS))

class Actor:
    def __init__(self,room,t):
        self.room=room
        self.ox,self.oy,w,h,*_=ROOMS[room]
        self.image=Image.new('RGBA',(w*SS,h*SS))
        self.pen=ImageDraw.Draw(self.image)
        self.woman=room!='down'
        self.sign=-1 if self.woman else 1
        self.time=t
        if room=='down':
            a,av=travel(t,.10,2.89)
            b,bv=travel(t,5.94,7.94)
            self.scale=.882
            self.ground=803
            self.x=452+135*a+91*b
            self.cycle=3*a+2*b
            self.action=pause(t,2.48,3.35,4.96,5.68)
            self.look=pause(t,.22,.98,5.02,5.86)
            self.depth=.34+.12*self.action
        elif room=='east':
            a,av=travel(t,.08,2.32)
            b,bv=travel(t,7.52,9.52)
            self.scale=.854
            self.ground=539
            self.x=724-101*a-93*b
            self.cycle=2.5*a+2.5*b
            self.path=(101,93,2.5)
            self.action=pause(t,2.52,3.71,5.03,6.25)
            self.look=pause(t,5.53,6.33,6.94,7.64)
            self.depth=.37+.19*self.look
        else:
            a,av=travel(t,.06,2.0)
            b,bv=travel(t,3.14,4.41)
            self.scale=.878
            self.ground=547
            self.x=422-101*a-66*b
            self.cycle=2.5*a+1.5*b
            self.path=(101,66,1.5)
            self.action=0
            self.look=pause(t,1.48,2.19,2.91,3.42)
            self.depth=.39+.19*self.look
        self.walk=av+bv
        self.colors()
    def colors(self):
        self.ink='#382933'
        self.skin='#eab589' if self.woman else '#dba47a'
        self.sunSkin='#ffdcaa' if self.woman else '#f5c88e'
        self.hair='#492e33' if self.woman else '#292535'
        self.hairHigh='#8f553d' if self.woman else '#55423d'
        self.shirt='#c8684f' if self.woman else '#608386'
        self.shade='#8a413a' if self.woman else '#34545f'
        self.sun='#f59b6f' if self.woman else '#96b3a3'
        self.pants='#465473' if self.woman else '#374260'
        self.trouserLight='#60678c' if self.woman else '#51617e'
    def xy(self,p):
        return ((self.x-self.ox+self.sign*p[0]*self.scale)*SS,
                (self.ground-self.oy-p[1]*self.scale)*SS)
    def oval(self,c,rx,ry,fill,stroke=None,width=.58):
        x,y=self.xy(c);a=rx*self.scale*SS;b=ry*self.scale*SS
        self.pen.ellipse((x-a,y-b,x+a,y+b),fill,stroke,max(1,round(width*self.scale*SS)))
    def poly(self,pts,c,stroke=None,width=.58):
        p=[self.xy(q) for q in pts];self.pen.polygon(p,c)
        if stroke:self.pen.line(p+[p[0]],stroke,max(1,round(width*SS*self.scale)),joint='curve')
    def line(self,pts,c,width=.6):
        self.pen.line([self.xy(q) for q in pts],c,max(1,round(width*SS*self.scale)),joint='curve')
    def tube(self,a,b,r,R,c,shadow=None,edge=None):
        n=normal(a,b)
        p=[add(a,mul(n,r)),add(b,mul(n,R)),add(b,mul(n,-R)),add(a,mul(n,-r))]
        if edge:
            self.tube(a,b,r+.60,R+.60,edge)
        self.oval(a,r,r,c);self.oval(b,R,R,c);self.poly(p,c)
        if shadow:
            self.poly([add(a,mul(n,-.46*r)),add(b,mul(n,-.37*R)),p[2],p[3]],shadow)
    def leg(self,side):
        # During ground contact, foot progression exactly cancels pelvis travel.
        # The swing leg follows a toe-first arc, then heel-strikes.
        bias=0 if side==1 else .5
        p=(self.cycle+bias)%1
        k=math.floor(self.cycle+bias)
        dist,remaining,beats=self.path
        def centre(frame):
            return (min(frame,2.5)*dist/2.5+max(0,frame-2.5)*remaining/beats)/self.scale
        def anchor(i):
            # Shorten the last two footfalls, then shift weight over the feet.
            if side==1 and i==2:return centre(2.5)-6.4
            if side==-1 and i==3:return centre(2.5)+5.6
            return centre(i-bias+.2775)
        swing=ramp(p,.555,1)
        x=anchor(k)+(anchor(k+1)-anchor(k))*swing-centre(self.cycle)
        y=5.8*sin(pi*max(0,(p-.555)/.445))**1.5
        pfoot=4.0+y+(.77 if side==-1 else 0)
        ankle=(x,pfoot)
        hip=(self.hip[0]-side*self.depth*4.7,self.hip[1])
        knee=joint(hip,ankle,22.9,22.75,1)
        light=1 if side==1 else .67
        cloth=tint(self.pants,light); shade=tint(self.pants,.68*light)
        sock=tint('#f3d5ac',light)
        toe=add(ankle,(6.1,-2.2+1.05*self.walk*sin(pi*2*p)))
        self.oval((ankle[0],.2),8,1.1,(56,31,32,99))
        self.tube(ankle,toe,2.0,1.45,sock,tint(sock,.71),self.ink)
        self.tube(hip,knee,5.7,4.5,cloth,shade,self.ink)
        self.tube(knee,add(ankle,(0,2.6)),4.5,3.7,cloth,shade,self.ink)
        self.oval(knee,4.5,4.5,cloth)
        self.line([add(hip,(3.5,0)),add(knee,(3,-.5)),add(ankle,(2.7,4))],tint(self.trouserLight,light),.85)
        self.line([add(knee,(-3,-1)),add(knee,(1,-2.1)),add(knee,(-1,-3.1))],shade,.68)
        self.line([add(ankle,(-3.2,4)),add(ankle,(3,4.8))],tint(self.trouserLight,light),.9)
    def body(self):
        a=self.hip;b=self.shoulder
        def p(t,dx):
            return add(mix(a,b,t),(dx,0))
        w=9.5+self.depth*1.6
        fill=self.shirt
        self.poly([p(-.13,-w),p(.42,-w+.7),p(.67,-w-.25),p(.90,-w+.3),p(1.03,-5.3),
                   p(1.04,3),p(.73,w-.15),p(.1,w-.66),p(-.12,w+.25),p(-.16,2)],fill,self.ink,.76)
        self.poly([p(-.11,-w+.5),p(.56,-w+1),p(.77,-w+1),p(.85,-2),
                   p(.42,-4),p(.37,-2.0),p(.2,-3.3),p(.01,1.4),p(-.095,1)],self.shade)
        self.poly([p(.93,4),p(.74,w-.75),p(.16,w-1.49),p(.29,w-2.9),
                   p(.17,w-4.2),p(.67,w-4.66)],self.sun)
        self.line([p(1.025,-4.4),p(1.03,2.7),p(.96,5.1)],self.sun,.95)
        self.line([p(.22,6.8),p(.16,3),p(.15,6.65)],self.shade,.7)
        if self.woman:
            # Indigo linen apron. The hem lags behind the hips while walking.
            wind=sin(2*pi*self.cycle+.52)*self.walk*2.2
            self.poly([p(.14,-9),p(.21,8.8),p(.06,10.1),p(-.38,12.5+wind),
                       p(-.67,16+wind),p(-.72,4+wind),p(-.70,-8+wind),p(-.62,-17+wind),
                       p(.02,-10.1)],self.pants,self.ink,.72)
            self.poly([p(.15,5.6),p(.14,8.5),p(-.63,15+wind),p(-.67,8+wind),p(-.60,9+wind)],'#8189a1')
            self.poly([p(.09,-6),p(-.65,-2.5+wind),p(-.63,-7.8+wind),p(-.54,-15+wind)],'#323a56')
            self.line([p(.2,-9),p(.21,9.2)],'#ecc59b',1.7)
            self.line([p(.15,-9.2),p(.07,-13),p(.10,-10.3),p(-.03,-11)],'#e7a76f',1.1)
            self.poly([p(.18,2),p(.83,.3),p(.85,7.5),p(.65,10),p(.2,9)],self.pants,self.ink)
            self.line([p(.79,1.6),p(.99,-3)],self.pants,2.1)
            self.line([p(.81,1.7),p(.82,7)],'#b6b5c5',.75)
        else:
            self.poly([p(.98,-1),p(.8,7.7),p(.4,9),p(-.08,9.6),p(-.11,3.9),p(.58,3.7)],'#f4dfb0')
            self.poly([p(.98,-.7),p(.87,2.8),p(.69,6.6),p(.67,3.4),p(.53,4.8),p(.86,.3)],self.shade)
            self.poly([p(1.04,-1.1),p(.92,2),p(.75,6),p(.77,2.2),p(.57,4.3),p(.87,-1.8)],self.sun)
            self.line([p(.80,3),p(.03,3.7),p(-.12,5)],self.shade,.75)
            for z in (.47,.32,.17):self.oval(p(z,2.2),.52,.52,'#d8d2b6')
    def head(self):
        cx,cy=self.hc
        c=cos(self.pitch);s=sin(self.pitch)
        yaw=1-.69*self.look
        def p(x,y):
            return cx+x*c+y*s,cy+y*c-x*s
        if self.woman:
            # A loosely tied chignon follows the head rather than the shoulders.
            self.oval(p(-7,4.9),4.2,4.1,self.hair,self.ink,.7)
            self.line([p(-10.6,4),p(-10,6),p(-8.4,7.4),p(-7.4,7.2)],self.hairHigh,.8)
            self.line([p(-8,4),p(-8,2),p(-6.8,.4)],'#da986e',.9)
        self.oval(self.hc,7.61,8.61,self.hair,self.ink,.75)
        chin=3.3*yaw
        self.poly([p(-4,-1),p(-4,4.5),p(4.8,4.4),p(6.3,2.6),p(6.6,-.9),
                 p(7.5,-2.7),p(6.25,-3.1),p(5.5,-6.2),p(chin,-7.7),p(-3.4,-5.5)],
                 self.skin,self.ink,.52)
        self.poly([p(.9,4.1),p(4.8,3.9),p(6.1,2.2),p(6.2,-1),
                p(7.2,-2.4),p(5.8,-2.9),p(5.1,-5.4),p(chin,-6.8),p(2,-5.4)],self.sunSkin)
        hair=self.hair
        self.poly([p(-7,2),p(-3.4,6),p(3,6.5),p(6.9,4.1),p(7.45,1),p(4,3.3),
                   p(4.7,1.4),p(1,3.5),p(-.8*yaw,1),p(-3.3+2*yaw,.3),
                   p(-3.7+1.3*yaw,-4.8),p(-5.3,-6.6),p(-6.5,-3.4)],hair)
        if not self.woman:
            self.poly([p(-6.2,0),p(-8,5.5),p(-6,4.9),p(-5.2,8.3),p(-2.9,7.6),
                       p(-.7,9.7),p(.6,8.7),p(2,9.2),p(5,7.1),p(8.3,5.2),p(6.8,4.6),p(7.9,2.3),p(5,4.1)],hair)
        self.line([p(-6.3,2.9),p(-4,6.1),p(-2,7.0),p(.6,7.5),p(3.65,6.5)],self.hairHigh,1)
        self.line([p(3.75,6.27),p(5.2,5.6)],'#b57c55',.68)
        self.line([p(-.2,6.1),p(2,5.7),p(4,4.5)],self.hairHigh,.68)
        ear=p(-5.5+4.3*yaw,-1.2)
        self.oval(ear,1.4,1.9,self.skin,'#90534a',.53)
        self.oval(ear,.59,.76,'#b66b54')
        if self.woman:self.oval(p(-5.25+4.3*yaw,-3.2),.66,.65,'#fff3a9')
        eye=4.8*yaw-1
        for center in (eye,4.6*yaw+4):
            if center>6: continue
            self.line([p(center-1.0,.97),p(center+.1,1.24),p(center+1,.9)],'#6a3933',.67)
            self.line([p(center-1.05,-.59),p(center,-.43),p(center+.94,-.47)],'#482d35',.60)
            if abs(self.time-3.2)>.071 and abs(self.time-6.44)>.071:
                self.oval(p(center+.21*yaw,-1.04),.69,.94,self.ink)
                self.oval(p(center+.38*yaw,-.67),.29,.27,'#ffebca')
        self.line([p(chin+1.4,-4.7),p(chin+2.54,-4.23)],'#974841',.53)
        self.line([p(yaw*4.53,-2.63),p(yaw*4.20,-2.88)],'#ba7860',.62)
    def arm(self,side):
        w=self.walk; q=2*pi*self.cycle
        fore=side==1
        sh=add(self.shoulder,(-side*5.6*self.depth,-1.38))
        follow=-side*cos(q-.26)
        theta=follow*.45*w-.13
        elbow=add(sh,(14.9*sin(theta),-14.9*cos(theta)))
        hand=add(elbow,(13.8*sin(theta+.41),-13.8*cos(theta+.41)))
        if fore:
            t=self.time
            if self.woman:
                care=self.action
                wrist=(28.2+1.82*sin(5.5*t),59.7+1*sin(t*6.45))
                hand=mix(hand,wrist,care)
            elbow=joint(sh,hand,15.7,15.2,-1)
        illum=1 if fore else .665
        skin=tint(self.skin,illum)
        sleeve=tint(self.shirt,illum)
        light=tint(self.sun,illum)
        shade=tint(self.shade,illum)
        self.tube(sh,elbow,4.43,3.12,sleeve,shade,self.ink)
        self.tube(elbow,hand,2.65,1.68,skin,tint(skin,.79),self.ink)
        end=mix(elbow,hand,.17)
        self.tube(mix(sh,elbow,.36),elbow,4.45,3.37,sleeve,shade)
        self.tube(elbow,end,3.53,3.59,light,shade,self.ink)
        self.line([add(sh,(1.2,3.5)),add(sh,(2.9,2)),add(mix(sh,elbow,.73),(3,1))],light,1.1)
        self.line([add(elbow,(-2,-2)),add(elbow,(-1,-1)),add(elbow,(1,-1))],shade,.7)
        self.oval(hand,2.3,2.24,skin,self.ink,.49)
        self.line([add(hand,(0,1.4)),add(hand,(2,2)),add(hand,(2.7,1.7))],tint(self.sunSkin,illum),1.4)
        if self.woman and fore and self.action>0:
            self.line([hand,add(hand,(4.1*self.action,-1.6*self.action))],self.sunSkin,1.1)
    def paint(self):
        t=self.time; q=2*pi*self.cycle; w=self.walk
        care=self.action if self.woman else 0
        breath=sin(1.89*t+.21)
        self.hip=(-1.3*care,49.34-1.46*w-1.00*w*cos(2*q)-1.53*care+.19*breath)
        lean=.026+.073*w+.246*care-.019*self.look
        self.shoulder=add(self.hip,(30.0*sin(lean)+.31*breath,30.0*cos(lean)+.37*breath))
        self.pitch=.10+.044*sin(q+.19)*w+.47*care-.25*self.look+.032*sin(3*t)
        self.hc=add(self.shoulder,(1.82+8.69*sin(lean)+1.55*care,13.8-.26*cos(2*q-.4)*w-.65*care))
        self.oval((0,.8),22,1.86,(31,25,39,76))
        self.leg(-1);self.leg(1)
        self.arm(-1)
        self.tube(self.shoulder,add(self.hc,(0,-4)),4.4,3.7,tint(self.skin,.74),None,self.ink)
        self.body()
        self.head()
        self.arm(1)
        return self.image

class Schoolboy(Actor):
    """Shorter teenage reader. Book, page and fingers share one moving frame."""
    def colors(self):
        self.ink='#30263a'
        self.skin='#f4b888'
        self.sunSkin='#ffe0ac'
        self.hair='#282237'
        self.hairHigh='#674850'
        self.shirt='#fff1cd'
        self.shade='#beaa9f'
        self.blue='#2367a8'
        self.light='#69c3e0'
        self.dark='#1e406f'
        self.pants='#293751'

    def ankle(self,side):
        # Six steps onto the mat, then four out. Each support foot stays
        # planted in world coordinates until the other one takes the load.
        def progress(u):
            return (45*min(u,3)+45.5*max(0,u-3))/self.scale
        offset=0 if side==1 else .5
        u=self.cycle+offset
        k=math.floor(u)
        def foot(i):
            if i in (0,3,5):return progress(i)+side*6.2
            return progress(i-offset+.268)
        s=max(0,(u-k-.54)/.46)
        return (foot(k)+(foot(k+1)-foot(k))*smooth(s)-progress(self.cycle),
                4.2+(.78 if side<0 else 0)+5.9*sin(s*pi)**1.7)

    def leg(self,side):
        ankle=self.ankle(side)
        hip=add(self.hip,(-side*1.15,0))
        knee=joint(hip,ankle,23.55,23.45,1)
        light=1 if side==1 else .71
        skin=tint(self.skin,light)
        sock=tint('#fff3d8',light)
        rise=ankle[1]-4.2-(.78 if side<0 else 0)
        toe=add(ankle,(6.7,-2.1-.17*rise))
        self.oval((ankle[0]+2,.1),7.5,.75,(43,22,42,int(114/(1+.36*rise))))
        self.tube(knee,ankle,3.27,1.8,skin,tint(skin,.76),self.ink)
        cuff=mix(ankle,knee,.39)
        self.tube(cuff,ankle,2.56,2.18,sock,tint(sock,.80),self.ink)
        self.tube(ankle,toe,2.15,1.66,sock,tint(sock,.8),self.ink)
        for d in (1.1,3.1):
            self.line([add(cuff,(-2.15,-d)),add(cuff,(2.45,-d+.24))],tint(self.blue,light),.96)
        # Stitched hem ends just above the knee. No full-length adult trousers.
        hem=mix(hip,knee,.87)
        n=normal(hip,hem)
        def pt(t,u):return add(mix(hip,hem,t),mul(n,u))
        self.poly([pt(-.15,-5.8),pt(.38,-5.5),pt(1,-5.9),pt(1.02,1.8),pt(.98,5.75),
                   pt(.45,5.4),pt(-.17,6.2)],tint(self.pants,light),self.ink,.78)
        self.poly([pt(.1,-4.7),pt(.58,-1.2),pt(.39,-1.4),pt(.97,-.4),pt(.97,-5.2)],
                  tint('#1b233e',light))
        self.line([pt(.06,3.1),pt(.55,3.8),pt(.94,4.32)],tint('#6284aa',light),1.15)
        self.line([pt(.90,-5.4),pt(.92,2.1),pt(.88,5.3)],tint('#849cb6',light),.65)

    def body(self):
        def p(t,u):return add(mix(self.hip,self.shoulder,t),(u,0))
        self.poly([p(-.13,-8.3),p(.28,-7.65),p(.63,-8.2),p(.94,-7.3),p(1.06,-3.4),
                   p(1,5.1),p(.74,7.86),p(.43,7.2),p(-.1,8.3),p(-.17,.4)],self.shirt,self.ink,.81)
        self.poly([p(1,-5.7),p(.49,-.8),p(.55,-2.1),p(.04,-1),p(.12,-3.9),
                   p(-.1,-1.4),p(-.09,-7.9),p(.34,-7.1)],self.shade)
        self.poly([p(.86,3.1),p(.71,7.2),p(.26,6.7),p(.13,3.3),p(.2,4.3)],'#fffce8')
        self.poly([p(.75,-7.7),p(.56,-4.3),p(-.12,-4.6),p(-.1,-7.5),p(.21,-7.3)],self.blue)
        self.line([p(.65,-4),p(.39,-3.5),p(-.11,-3.7)],self.light,.96)
        self.line([p(1.02,-4),p(.93,.1),p(.93,3.2),p(.98,4.7)],self.dark,2.18)
        self.line([p(.74,4),p(.72,6),p(.64,5.1),p(.64,4.3)],self.blue,1.2)
        self.line([p(-.067,-4),p(-.096,.5),p(-.04,7.7)],self.shade,.79)

    def head(self):
        c,s=cos(self.pitch),sin(self.pitch)
        def p(x,y):return add(self.hc,(x*c+y*s,y*c-x*s))
        self.oval(self.hc,8.48,9.06,self.hair,self.ink,.61)
        self.poly([p(-4.5,3),p(2.7,6.62),p(6.7,3.5),p(7,-1),p(7.92,-2.7),
                   p(6.95,-3.34),p(6.61,-5.71),p(4.1,-7.35),p(2.23,-7.15),
                   p(-2.7,-5.58),p(-4.15,-1.9)],self.skin,self.ink,.62)
        self.poly([p(1.8,4.6),p(6.4,2.7),p(6.62,-1.2),p(7.4,-2.6),p(6.6,-2.8),
                   p(5.84,-5.63),p(4.17,-6.8),p(2.16,-5.19),p(2.82,-3.77)],self.sunSkin)
        self.poly([p(-7.4,-3),p(-9.1,1.8),p(-7.46,1.55),p(-8.82,5.83),p(-5.93,4.38),
                   p(-4.9,8.35),p(-2.76,7.93),p(.83,10.17),p(.25,8.67),p(5.2,8.46),
                   p(4.15,7.47),p(8.61,4.55),p(7.39,4.1),p(8.56,.84),p(5.23,2.8),
                   p(5.17,1.7),p(2.1,3.85),p(2.4,1.01),p(.69,2.12),p(.31,-2.32),
                   p(-2.39,-2.61),p(-4.17,-5.95),p(-5.3,-4.6),p(-5.37,-6.67)],self.hair)
        self.line([p(-7.59,3.1),p(-4,6.58),p(-1.07,7.55),p(2,7.18)],self.hairHigh,1.48)
        self.line([p(2.54,7.08),p(5.26,5.87),p(7.23,4.29)],'#a66d52',.87)
        self.line([p(-2.54,5.8),p(-.31,5.52),p(2.52,4.54)],'#84575a',.81)
        self.oval(p(-1.47,-1.51),1.54,1.79,self.skin,'#8f5243',.53)
        self.oval(p(-1.41,-1.48),.7,.75,'#ce8057')
        self.line([p(2.74,1.09),p(4.11,1.38),p(5.64,1.1)],'#784343',.69)
        blink=min(ramp(abs(self.time-z),.017,.116) for z in (1.93,4.59,5.62))
        eye=4.56+.21*self.look-.61*self.turn
        self.line([p(3.07,-.47),p(4.51,-.34),p(5.74,-.53)],self.ink,.74)
        if blink>.03:
            self.oval(p(eye,-.4-.69*blink),1.0,blink*1.39,self.ink)
            self.oval(p(eye+.31,-.4-.30*blink),.36,blink*.38,'#fff9e0')
        self.line([p(3.34,-3.02),p(4.72,-2.82)],'#f5a06f',.87)
        self.line([p(4.21,-4.79),p(5.12,-5.01),p(6.13,-4.65)],'#904939',.64)

    def page(self,x,depth=0,z=0):
        # The book is presented at a three-quarter angle to the sliding doors.
        return add(self.spine,(x-3.1*depth,abs(x)*.285+x*.118+depth*5.6+z))

    def leaf(self,radius,depth):
        a=pi*self.turn
        x=radius*cos(a)
        return self.page(x,depth,sin(a)*(radius*.94+1.16*sin(pi*radius/11.5)))

    def book(self):
        p=self.page
        for sign in (-1,1):
            e=sign*12
            self.poly([p(0,0,-4.7),p(e,0,-4.7),p(e,1,-4.7),p(e,1,.68),p(0,1,.1)],
                      '#175794',self.ink,.74)
            self.poly([p(0,0,-4.45),p(e,0,-4.45),p(e,0,-1.1),p(0,0,-1.3)],
                      '#2279cf',self.ink,.68)
            self.line([p(.9*e,0,-3.91),p(.28*e,0,-3.91)],'#75c9ee',.84)
            self.poly([p(0),p(.96*e),p(.96*e,0,-1.72),p(0,0,-1.79)],'#f7d791',self.ink,.55)
            self.poly([p(0),p(.96*e),p(.96*e,1),p(0,1)],
                      '#fff7cf' if sign>0 else '#ffedb6',self.ink,.59)
            for d in (.30,.52,.74):
                self.line([p(.16*e,d),p(.76*e,d)],'#b4987e',.5)
        self.line([p(0),p(0,1)],'#9b755c',.9)
        if 0<self.turn<1:
            # The part nearest the spine stays hinged as the outer corner rises.
            for i in range(6):
                l,r=11.5*i/6,11.5*(i+1)/6
                self.poly([self.leaf(l,0),self.leaf(l,1),self.leaf(r,1),self.leaf(r,0)],
                          '#fffde3' if self.turn<.5 else '#ffe4aa')
            for d in (0,1):
                self.line([self.leaf(i*11.5/6,d) for i in range(7)],'#987559',.63)
            self.line([self.leaf(11.5,0),self.leaf(11.5,1)],'#fffdf2',1)

    def arm(self,side):
        near=side==1
        f=1 if near else .72
        sh=add(self.shoulder,(-side*2.07,-1.86))
        if near:
            # Follow one point on the page from its right side to its left.
            finger=mix(self.page(-8,0,-2.6),self.leaf(7.85,.04),self.reach)
            hand=add(finger,(-2.49,-1.35-1.05*self.reach))
        else:
            hand=self.page(2,0,-5.15)
        elbow=joint(sh,hand,15.05,14.8,-1)
        skin=tint(self.skin,f)
        self.tube(sh,elbow,3.24,2.50,skin,tint(skin,.74),self.ink)
        self.tube(elbow,hand,2.42,1.63,skin,tint(skin,.75),self.ink)
        self.line([add(elbow,(.52,1.43)),add(hand,(0,1.17))],tint(self.sunSkin,f),1.17)
        sleeve=mix(sh,elbow,.61)
        n=normal(sh,elbow)
        self.tube(sh,sleeve,4.13,3.7,tint(self.blue,f),tint(self.dark,f),self.ink)
        self.line([add(sh,(1.17,3.25)),add(sh,(3.11,2.42)),add(sleeve,mul(n,2.41))],tint(self.light,f),1.2)
        for d in (.51,.61):
            a=mix(sh,elbow,d)
            self.line([add(a,mul(n,-3.42)),add(a,mul(n,3.46))],tint(self.shirt,f),.85)
        self.oval(hand,2.4,2.26,skin,self.ink,.63)
        if near:
            self.tube(add(hand,(.41,.5)),finger,1.06,.76,self.sunSkin,None,'#965a4a')
            self.line([add(hand,(-.82,-.76)),add(hand,(1.63,-.24))],'#bd7156',.57)

    def paint(self):
        t=self.time
        q=2*pi*self.cycle
        self.turn=ramp(t,3.48,4.32)
        self.reach=pause(t,3.03,3.46,4.39,4.78)
        breath=sin(1.93*t+.47)
        # Straighten on stopping, limiting the rise to what both planted
        # shins can reach without a hard knee lock on the last long stride.
        height=50.48-self.walk*(2.74+1.31*cos(2*q))-.07*self.action
        for side in (1,-1):
            x,y=self.ankle(side)
            limit=y+sqrt(46.90**2-(x+side*1.15-.16*breath)**2)
            height=.5*(height+limit-math.hypot(limit-height,.22))
        self.hip=(.16*breath,height)
        lean=.026+.052*self.walk+.051*self.look+.044*self.action+.009*breath
        self.shoulder=add(self.hip,(28.6*sin(lean),28.6*cos(lean)+.27*breath))
        self.pitch=.022+.45*self.look+.103*self.action+.028*sin(3.1*t)+.025*self.walk*sin(q)
        self.hc=add(self.shoulder,(1.17+1.91*self.look+.51*self.action,13.92-.87*self.look+.17*breath))
        self.spine=add(self.shoulder,(17.26+.18*self.walk*cos(q),-18.82+3.6*self.look+
                                       2.15*self.action+.37*self.walk*sin(2*q+.63)+.22*breath))
        self.oval((0,.87),19,1.79,(31,25,39,72))
        self.leg(-1); self.leg(1)
        self.arm(-1)
        self.tube(self.shoulder,add(self.hc,(0,-4)),3.87,3.08,tint(self.skin,.8),None,self.ink)
        self.body()
        self.head()
        self.book()
        self.arm(1)
        return self.image

def render(room,t,m):
    actor=(Schoolboy if room=='down' else Actor)(room,t)
    a=actor.paint()
    a.putalpha(ImageChops.multiply(m,a.getchannel('A')))
    w,h=ROOMS[room][2:4]
    return a.resize((w,h),Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(.39))

def bake(room):
    ox,oy,w,h,cols,rows=ROOMS[room]
    atlas=Image.new('RGBA',(w*cols,h*rows))
    mask=view_mask(room)
    for i in range(cols*rows):
        im=render(room,i/60,mask)
        atlas.paste(im,((i%cols)*w,(i//cols)*h))
    dest=ROOT/'assets'/('house25'+room+'.png')
    atlas.save(dest,compress_level=5)
    print(dest.name,atlas.size,dest.stat().st_size,flush=True)

if __name__=='__main__':
    import sys
    for key in (sys.argv[1:] or ('east','down')):
        bake(key)

