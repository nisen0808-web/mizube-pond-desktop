"""Bake small articulated motion cycles from six alpha-cutout animal studies."""
from pathlib import Path
from PIL import Image, ImageOps
from math import sin, cos, exp, pi
import base64, io

here=Path(__file__).resolve().parent
source=Image.open(here/'sheet.png').convert('RGBA')
tile_w,tile_h,frames=248,180,16
animals=['fish','silver','gold','shrimp','turtle','rabbit','squirrel','grasshopper']
cells={'fish':(0,0,512,512),'silver':(0,0,512,512),'gold':(0,0,512,512),
       'shrimp':(512,0,1024,512),'turtle':(1024,0,1536,512),
       'rabbit':(0,512,501,1024),'squirrel':(510,512,1024,1024),'grasshopper':(1024,512,1536,1024)}

def grade(im, species):
    alpha=im.getchannel('A').point(lambda x: 0 if x<10 else min(255,round((x-9)*255/244)))
    rgb=im.convert('RGB')
    if species in ('silver','gold'):
        luminance=ImageOps.grayscale(rgb)
        if species=='silver':
            rgb=ImageOps.colorize(luminance,'#263e38','#b3c3a1',mid='#557a6d',midpoint=128)
        else:
            rgb=ImageOps.colorize(luminance,'#573b1a','#f6d994',mid='#bd7c34',midpoint=115)
    out=rgb.convert('RGBA');out.putalpha(alpha)
    box=alpha.point(lambda x:255 if x>13 else 0).getbbox()
    return out.crop(box)

def bell(x, center, radius):
    return exp(-((x-center)/radius)**2)

def offset(kind,x,y,a):
    # Offsets in units of full animal width. Each field preserves the rigid torso.
    if kind in ('fish','silver','gold'):
        caudal=max(0.,min(1.,(.70-x)/.70))
        w=.074*caudal**1.45*sin(a+1.30*x)
        fin=bell(x,.67,.12)*(bell(y,.08,.21)+bell(y,.91,.19))
        return (.012*fin*cos(a+.3)+.01*caudal*(1-cos(a)),w+.014*fin*sin(a)*(-1 if y<.5 else 1))
    if kind=='shrimp':
        antenna=max(0.,min(1.,(x-.68)/.32))
        legs=max(0.,min(1.,(y-.49)/.46))*bell(x,.56,.25)
        tail=max(0.,min(1.,(.31-x)/.31))
        return (.022*legs*sin(a*2+x*15)+.007*tail*cos(a),.045*antenna**1.5*sin(a+3*y)+.032*tail**2*sin(a-.6)+.011*legs*cos(2*a+12*x))
    if kind=='turtle':
        # Sweep opposite diagonal feet on alternating half strokes.
        dx=dy=0
        for px,py,s in ((.17,.11,1),(.18,.9,-1),(.77,.10,-1),(.77,.89,1)):
            weight=bell(x,px,.13)*bell(y,py,.14)
            dx+=s*.060*weight*sin(a)
            dy+=(1 if py>.5 else -1)*.017*weight*cos(a)
        neck=max(0.,min(1.,(x-.80)/.20))
        return dx+.012*neck*cos(a),dy+.010*neck*sin(a)
    if kind=='rabbit':
        ears=bell(x,.59,.14)*bell(y,.10,.28)+.4*bell(x,.66,.14)*bell(y,.27,.25)
        hind=bell(x,.36,.15)*bell(y,.96,.13)
        fore=bell(x,.74,.16)*bell(y,.9,.16)
        return .021*ears*sin(a)+.031*(hind-fore)*sin(a),.011*ears*cos(a)-.021*(hind+fore)*cos(a)
    if kind=='squirrel':
        tail=max(0.,min(1.,(.45-x)/.42))*min(1.,max(0.,(.74-y)/.35))
        hind=bell(x,.48,.14)*bell(y,.94,.17); fore=bell(x,.83,.12)*bell(y,.84,.20)
        return .025*tail*cos(a)+.043*(hind-fore)*sin(a),.060*tail*sin(a)+.021*(hind+fore)*cos(a)
    antenna=max(0.,min(1.,(x-.77)/.23))
    rear=bell(x,.24,.19)*(bell(y,.15,.24)+bell(y,.92,.17))
    return .022*rear*cos(a),.026*antenna*sin(a+2*y)+.016*rear*sin(a)

atlas=Image.new('RGBA',(tile_w*frames,tile_h*len(animals)))
for row,animal in enumerate(animals):
    cut=grade(source.crop(cells[animal]),animal)
    cut.thumbnail((218,153),Image.Resampling.LANCZOS)
    w,h=cut.size; left=(tile_w-w)/2; top=(tile_h-h)/2
    source_tile=Image.new('RGBA',(tile_w,tile_h));source_tile.alpha_composite(cut,(round(left),round(top)))
    # Premultiplied interpolation avoids fringe pixels around legs and whiskers.
    premul=source_tile.convert('RGBa')
    for f in range(frames):
        phase=2*pi*f/frames
        def source_point(out_x,out_y):
            norm_x=(out_x-left)/w; norm_y=(out_y-top)/h
            dx,dy=offset(animal,norm_x,norm_y,phase)
            return (out_x-dx*w, out_y-dy*w)
        mesh=[]
        for ty in range(0,tile_h,9):
            for tx in range(0,tile_w,10):
                right=min(tx+10,tile_w);bottom=min(ty+9,tile_h)
                points=(source_point(tx,ty),source_point(tx,bottom),source_point(right,bottom),source_point(right,ty))
                mesh.append(((tx,ty,right,bottom),tuple(v for p in points for v in p)))
        posed=premul.transform((tile_w,tile_h),Image.Transform.MESH,mesh,Image.Resampling.BICUBIC).convert('RGBA')
        atlas.alpha_composite(posed,(f*tile_w,row*tile_h))
    print(animal,w,h)
buf=io.BytesIO();atlas.save(buf,format='WEBP',quality=79,method=5,alpha_quality=90)
out=Path('pond/src/assets');out.mkdir(parents=True,exist_ok=True)
uri='data:image/webp;base64,'+base64.b64encode(buf.getvalue()).decode('ascii')
(out/'fauna-art.js').write_text("/* Animated photographic studies, sixteen poses per animal. */\nwindow.PondFaunaArt='"+uri+"';\n",encoding='ascii')
preview=atlas.crop((0,0,tile_w,atlas.height));canvas=Image.new('RGBA',(tile_w*4,tile_h*2),'#426657')
for i in range(8):canvas.alpha_composite(preview.crop((0,i*tile_h,tile_w,(i+1)*tile_h)),((i%4)*tile_w,(i//4)*tile_h))
canvas.convert('RGB').save(here/'atlas-preview.jpg',quality=88)
print("Atlas encoded bytes",len(buf.getvalue()))
