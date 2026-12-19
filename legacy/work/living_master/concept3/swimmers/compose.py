"""Aligned, fixed-camera inspection of native illustration pixels in two swimming poses."""
from pathlib import Path
import json
import cv2
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
D=Path(__file__).resolve().parent
MASTER=D.parents[1]
SRC=MASTER/'native.png'
TUR=MASTER/'living2/new/turtles'
QA=MASTER/'fishqa'
FG=MASTER/'pkg/fish'
SIZE=(850,470)
FISH=(8225,3610,9075,4080);TURTLE=(11525,3440,12375,3910)
cv2.setNumThreads(2)
def save(im,n): im.save(D/(n+'.png'),compress_level=7)
def f2u(a):return np.clip(np.rint(a),0,255).astype('uint8')
def rgba(a):return Image.fromarray(f2u(a),'RGBA')
def smooth(v):
    z=np.clip(v,0,1);return z*z*(3-2*z)
def remap(a,x,y):
    floatpaint=a.astype('float32');floatpaint[:,:,:3]*=floatpaint[:,:,3:4]/255
    dst=cv2.remap(floatpaint,x.astype('float32'),y.astype('float32'),cv2.INTER_CUBIC)
    dst[:,:,:3]*=255/np.maximum(1.,dst[:,:,3:4]);return f2u(dst)
def native(path):return Image.open(path).convert('RGBA')
def composite_at(target,im,at):target.alpha_composite(im,(round(at[0]),round(at[1])))
def fish_pair(scene):
    world=json.loads((QA/'measurements.json').read_text())[0]
    box=world['sprite'];w,h=box[2]-box[0],box[3]-box[1]
    pose=np.copy(np.asarray(native(FG/'koi-0.png').crop((0,0,w,h))))
    water=native(FG/'water-0.png')
    # Only caudal fin and the narrow peduncle are permitted to change.
    xx,yy=np.meshgrid(np.arange(w),np.arange(h));axis=np.float32([1,-.322]);axis/=np.linalg.norm(axis)
    normal=np.float32([-axis[1],axis[0]])
    ox,oy=8750-box[0],3791-box[1]
    u=(xx-ox)*axis[0]+(yy-oy)*axis[1]
    wx=np.arange(water.width)[None,:]+world['clear'][0];wy=np.arange(water.height)[:,None]+world['clear'][1]
    guard=smooth(((wx-8750)*axis[0]+(wy-3791)*axis[1]+6)/16)
    water.putalpha(Image.fromarray(f2u(np.asarray(water.getchannel('A'))*guard)))
    base=scene.crop(FISH).convert('RGBA');composite_at(base,water,(world['clear'][0]-FISH[0],world['clear'][1]-FISH[1]))
    # A smooth hinge acts at the peduncle. Displacement is identically zero anterior to it.
    images=[]
    for angle in [-.285,.245]:
        sx,sy=xx.copy().astype(float),yy.copy().astype(float)
        for _ in range(6):
            us=(sx-ox)*axis[0]+(sy-oy)*axis[1];vs=(sx-ox)*normal[0]+(sy-oy)*normal[1]
            wa=smooth((us+2)/48)*angle
            tu=np.cos(wa)*us-np.sin(wa)*vs;tv=np.sin(wa)*us+np.cos(wa)*vs
            dx=(tu-us)*axis[0]+(tv-vs)*normal[0];dy=(tu-us)*axis[1]+(tv-vs)*normal[1]
            sx=xx-dx;sy=yy-dy
        out=base.copy();sw=rgba(remap(pose,sx,sy))
        composite_at(out,sw,(box[0]-FISH[0],box[1]-FISH[1]))
        img=out.convert('RGB')
        # Restore exact master pixels upstream of the hinge, even along translucent antialiased fins.
        py,px=np.mgrid[:SIZE[1],:SIZE[0]];f=smooth(((px+FISH[0]-8750)*axis[0]+(py+FISH[1]-3791)*axis[1]+1)/4)
        images.append(Image.composite(img,scene.crop(FISH),Image.fromarray(f2u(f*255))))
    return images
def limb(src,source_root,source_tip,dest_root,dest_tip,thickness,near,frame,water):
    a=np.array(src).copy();h,w=a.shape[:2];r=np.array(source_root);d=np.array(source_tip)-r
    end=np.array(dest_tip)-np.array(dest_root);e=d/np.linalg.norm(d);g=end/np.linalg.norm(end)
    n=np.array([-e[1],e[0]]);m=np.array([-g[1],g[0]])
    # Preserve the source limb's proportions and asymmetrical digits. The joint-to-toe length
    # determines extension; thickness is independent to avoid inflatable-looking strokes.
    A=np.column_stack([g*np.linalg.norm(end)/np.linalg.norm(d),m*thickness]) @ np.stack([e,n])
    t=np.array(dest_root)-A@r
    py,px=np.mgrid[:SIZE[1],:SIZE[0]];coords=np.stack([px-t[0],py-t[1]],axis=0).reshape(2,-1)
    sx,sy=(np.linalg.inv(A)@coords).reshape(2,SIZE[1],SIZE[0])
    painted=remap(a,sx,sy)
    alpha=painted[:,:,3]/255
    colour=painted[:,:,:3].astype(float)
    # Blue skylight and preserved surface glints show that the paddles stay submerged.
    density= .67 if near else .49
    transmitted=colour*np.array([.63,.72,.74])+water.astype(float)*.20+np.array([0,14,19])
    light=np.maximum(0,np.asarray(water)[:,:,1].astype(float)-155)/90
    opacity=alpha*density*(1-.44*np.clip(light,0,1))
    return rgba(np.dstack([transmitted,opacity*255]))
def turtle_pair(scene):
    base=scene.crop(TURTLE).convert('RGBA')
    water=np.array(base.convert('RGB'))
    front=native(TUR/'rfront.png');back=native(TUR/'rhind.png')
    offset=np.array([11600-TURTLE[0],3470-TURTLE[1]])
    # Original carapace and head, exactly over the shoulder insertions in both phases.
    parts=json.loads((MASTER/'living2/turtleqa/parts.json').read_text())
    bodies=[(native(TUR/(n+'.png')),np.array(parts[n][:2])+offset) for n in ['whead','wshell']]
    # Relative to the original water-turtle plate. Far limbs peer just beyond the hull on the far side.
    pairs=[
      [[(241,201),(158,211)],[(494,201),(542,180)],[(254,211),(161,249)],[(489,216),(554,246)]],
      [[(241,198),(185,225)],[(494,201),(571,195)],[(254,211),(211,273)],[(489,216),(524,264)]]]
    # Continue the gently shaded underside through the top few centimetres of water.
    # Pigment comes from the lower shell pixels and filters through the real water below.
    py,px=np.mgrid[:SIZE[1],:SIZE[0]];sx=px-offset[0];sy=py-offset[1]
    u=(sx-387)/180;roundness=np.clip(1-u*u,0,1)
    line=204+24*roundness
    depth=26*np.sqrt(roundness)
    z=(sy-line)/np.maximum(depth,1.)
    samples=np.clip((line-7-4*np.clip(z,0,1)).astype(int)+offset[1],0,SIZE[1]-1)
    sub=water[samples,px].astype(float)*[.53,.66,.64]+water*.25+[1,10,17]
    coverage=.47*smooth((z+.09)/.11)*(1-smooth((z-.58)/.43))*smooth(roundness/.2)
    immersed=rgba(np.dstack([sub,coverage*255]))
    out=[]
    for ip,ps in enumerate(pairs):
        im=base.copy()
        im=Image.alpha_composite(im,immersed)
        for k,(r,t) in enumerate(ps):
            near=k>=2;hind=k%2==1;art=back if hind else front
            if hind:a,b=(14,8),(8,42)
            else:a,b=(53,12),(6,26)
            p=limb(art,a,b,offset+np.array(r),offset+np.array(t),.88 if not near else 1.12,near,ip,water)
            im=Image.alpha_composite(im,p)
        # Actual body and head occlude the submerged shoulder ends naturally.
        for art,at in bodies:composite_at(im,art,at)
        # Preserve the actual painted meniscus over the paddles.
        py,px=np.mgrid[:SIZE[1],:SIZE[0]]
        sx=px-offset[0];sy=py-offset[1]
        lumin=np.mean(water,axis=2)
        glint=np.clip((water[:,:,1].astype(float)-142)/90,0,1)*np.clip((water[:,:,2].astype(float)-170)/65,0,1)
        band=np.exp(-((sy-218)/68)**2)*smooth((sx-80)/98)*smooth((650-sx)/97)
        im=Image.composite(base,im,Image.fromarray(f2u(255*np.clip(glint*band*.65,0,.7))))
        out.append(im.convert('RGB'))
    return out
if __name__=='__main__':
    source=Image.open(SRC).convert('RGB');fa,fb=fish_pair(source);ta,tb=turtle_pair(source)
    for im,n in zip([fa,fb,ta,tb],['koi-a','koi-b','turtle-a','turtle-b']):save(im,n)
    gap=12;sheet=Image.new('RGB',(SIZE[0]*2+gap,SIZE[1]*2+gap),(228,237,232))
    for i,im in enumerate([fa,fb,ta,tb]):sheet.paste(im,((i%2)*(SIZE[0]+gap),(i//2)*(SIZE[1]+gap)))
    save(sheet,'comparison');sheet.thumbnail((1230,780));sheet.save(D/'inspect.jpg',quality=95)
    print(json.dumps({'koi':FISH,'turtle':TURTLE,'panel_wh':SIZE}))

