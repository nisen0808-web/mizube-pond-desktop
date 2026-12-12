"""Render the painting's broken, coloured train reflections at native scene scale."""
from pathlib import Path
import argparse
import json
import numpy as np
import cv2
from PIL import Image
from scipy.ndimage import gaussian_filter1d, median_filter

QA = Path(__file__).resolve().parent
ROOT = QA.parent
MASTER = ROOT.parent
ASSETS = ROOT / 'assets'
RAIL = MASTER / 'living2' / 'stage' / 'rail'
WATERLINE = 1933.5
MIRROR = 576
PAD = 36
HEIGHT = 600
cv2.setNumThreads(3)

def smooth(a):
    a = np.clip(a, 0, 1)
    return a * a * (3 - 2 * a)

class Water:
    def __init__(self, width, seed):
        self.width = width
        self.seed = seed
        self.fields = {}
        native = Image.open(MASTER / 'native.png')
        rgb = np.asarray(native.crop((9460,2820,13340,3560)).convert('RGB'),dtype=np.float32)
        # Reject the tree trunks and house reflections. Only small horizontal
        # brushstrokes from the water itself are carried through the train.
        light = rgb[:,:,0]*.2126 + rgb[:,:,1]*.7152 + rgb[:,:,2]*.0722
        horizontal = cv2.GaussianBlur(light, (0,0), sigmaX=3.7, sigmaY=.78)
        diffuse = cv2.GaussianBlur(horizontal, (0,0), sigmaX=2.1, sigmaY=5.3)
        self.paint = np.clip(horizontal-diffuse, -20, 22)

    def field(self, x, y, dx, dy, key):
        k=(dx,dy,key)
        if k not in self.fields:
            rng=np.random.default_rng(self.seed + 3167*key)
            shape=(int(HEIGHT/dy)+26,int(self.width/dx)+26)
            self.fields[k]=rng.uniform(-1,1,shape).astype('f')
        u=np.broadcast_to(x/dx+9.17, y.shape).astype('f')
        v=(y/dy+8.73).astype('f')
        return cv2.remap(self.fields[k],u,v,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT_101)

    def sample(self, image, x, y, upper, roof):
        def field(sx, sy, seed, yp=y):
            return self.field(x,yp,sx,sy,seed)
        # The indicated gradients are fixed to the lake, not repeated for each
        # carriage. Different wavelengths interfere in short, irregular trains.
        swell=field(360,41,1)
        sloped=y+6.4*swell+3.0*field(165,33,2)
        chop=field(143,11.4,3,sloped)
        ripple=field(79,5.2,4,sloped+1.9*chop)
        ripple2=field(32,3.25,5,sloped+2.4*ripple)
        comb=field(212,19,6,sloped+5*chop)
        envelope=smooth((field(238,33,7)+.76)/1.52)
        ridge=np.exp(-((comb+.32*chop-.07)/.125)**2)*(.19+.81*envelope)
        crest=np.exp(-((chop+.25*ripple2+.10)/.175)**2)*(.18+.82*smooth((swell+.58)/1.3))
        root=MIRROR-y
        span=max(120,568-roof)
        depth=np.clip((568-root)/span,0,1.2)
        local_top=np.interp(x[0],np.arange(len(upper)),upper,left=upper[0],right=upper[-1]).astype('f')[None,:]
        # Vertical features retain their location in the body of the reflection;
        # the roof boundary and the sloped cab dissolve into longer slivers.
        fringe=smooth((local_top+.20*span-root)/(.22*span))
        growth=.45+.77*depth+.30*envelope
        lateral=growth*(3.2*swell+2.5*chop+1.8*ripple+.63*ripple2)
        lateral+=crest*(1.6+2.4*depth)*chop+fringe*(10.*comb+24.*ridge*chop+7.*ripple)
        vertical=growth*(1.17*comb+.94*chop+.43*ripple2)+fringe*(8.8*chop+5.4*crest)
        u=x-2.0+lateral
        v=root+vertical
        def scan(u,v):
            return cv2.remap(image,u.astype('f'),v.astype('f'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
        center=scan(u,v)
        # A crest smears a painted line laterally. Most windows retain their
        # shape while segments of the pale roof alternate with reflected sky.
        reach=1.5+2.3*envelope+fringe*(22.0+23*ridge)
        wash=(scan(u-reach,v+.25*ripple)+scan(u+reach*.71,v-.32*chop))*.5
        softness=(.20+.14*crest+.34*fringe)[...,None]
        ink=center*(1.-softness)+wash*softness
        alpha=np.clip(ink[:,:,3],0,1)
        rgb=np.clip(ink[:,:,:3]/np.maximum(alpha[:,:,None],.002),0,255)
        substrate=smooth((568-span*.16-v+3.8*chop)/(.095*span+5))
        underside=smooth((v-(568-.27*span))/(.16*span))
        lum=.2126*rgb[:,:,0]+.7152*rgb[:,:,1]+.0722*rgb[:,:,2]
        dark=1.-smooth((lum-26)/115)
        # Add local water colour to the darkest axles before any partial
        # transmission, so they cannot form a black bar across the whole lake.
        scatter=.18+.18*dark+.065*underside+.035*envelope
        incident=np.empty_like(rgb)
        incident[:,:,0]=36+5.2*swell
        incident[:,:,1]=138+5.0*swell
        incident[:,:,2]=161+4.0*swell
        rgb=rgb*(1-scatter[:,:,None])+incident*scatter[:,:,None]
        px=(.66*x+46*swell+23*envelope+117).astype('f')
        py=(.91*y+3*chop+62).astype('f')
        surface=cv2.remap(self.paint,px,py,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT_101)
        # Separate broad transmission (through-water green), and short streaks
        # where the top surface catches light, as in the hand-painted backdrop.
        slip=smooth((.86*chop+.60*ripple+.17*swell+.19)/.84)
        alpha*=substrate*(.91-.052*dark-.11*crest-.055*ridge)
        alpha*=np.clip(1.-(.24*underside*dark+.85*fringe*slip+.10*fringe*ridge),.05,1.)
        alpha*=1.-.12*smooth((surface-3)/12)*(.3+.7*fringe)
        flash=(.17+.24*fringe)*np.clip(surface,-11,15)+2.6*crest
        rgb+=flash[:,:,None]*np.float32([.83,1.,.97])
        return np.dstack((rgb,255*np.clip(alpha,0,1))).clip(0,255).round().astype('uint8')

def run(file,out,seed):
    source=Image.open(file).convert('RGBA')
    source_bounds=source.getchannel('A').getbbox()
    rgba=np.asarray(source)
    valid=rgba[:,:,3]>97
    cols=valid.any(axis=0)
    upper=np.argmax(valid,axis=0)
    upper=np.interp(np.arange(len(cols)),np.flatnonzero(cols),upper[cols]).astype('f')
    upper=gaussian_filter1d(median_filter(upper,size=23),11)
    roof=float(np.percentile(upper[cols],47))
    height, width=rgba.shape[:2]
    water=Water(width+2*PAD,seed)
    alpha=rgba[:,:,3].astype('f')/255
    prem=np.empty((height,width,4),np.float32)
    prem[:,:,:3]=rgba[:,:,:3].astype('f')*alpha[:,:,None]
    prem[:,:,3]=alpha
    del rgba
    result=Image.new('RGBA',(width+2*PAD,HEIGHT))
    for l in range(0, result.width,640):
        r=min(l+640,result.width)
        y,x=np.mgrid[:HEIGHT,l-PAD:r-PAD].astype('f')
        result.paste(Image.fromarray(water.sample(prem,x,y,upper,roof)),(l,0))
    result.save(out,compress_level=5)
    stats={'file':out.name,'size':list(result.size),'alpha_bounds':result.getchannel('A').getbbox(),
           'measured_body_roof_local':round(roof,1),'waterline':WATERLINE,
           'world_left':'body_left - 36','world_top':'3291 - body_top',
           'applied_opacity':1.0,'source':file.name,'source_alpha_bounds':source_bounds}
    return result,stats

def scene(train,water,name,body_x):
    car=Image.open(train).convert('RGBA')
    body_top=round(1110+.00125*(body_x-6821))
    left=max(0,body_x-200);right=min(15360,body_x+car.width+200)
    top,bottom=1040,2810
    clip=(left,top,right,bottom)
    source=Image.open(MASTER/'native.png')
    board=source.crop(clip).convert('RGBA')
    def paste(im,x,y):
        board.alpha_composite(im,(round(x-left),round(y-top)))
    paste(Image.open(RAIL/'train-clear.png'),6725,1110)
    paste(Image.open(RAIL/'trainReflection-clear.png'),6810,2198)
    paste(car,body_x,body_top)
    paste(water,body_x-PAD,3291-body_top)
    data=json.loads((MASTER/'living2'/'stage'/'rail-data.js').read_text().strip().split('=',1)[1].rstrip(';'))
    for layer in data:
        for h in layer['occlusion']:
            a,b,c,d=h['box']
            if c>=left and a<=right:paste(Image.open(RAIL.parent/h['file']),a,b)
    board.convert('RGB').resize((1840,round(1840*board.height/board.width)),Image.Resampling.LANCZOS).save(QA/(name+'-lake.jpg'),quality=96)
    start=max(0,min(board.width-1500,(car.width//2)))
    board.crop((start,2180-top,start+1500,min(board.height,2720-top))).convert('RGB').resize((1070,385),Image.Resampling.LANCZOS).save(QA/(name+'-close.jpg'),quality=95)

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('name');p.add_argument('--test',action='store_true')
    p.add_argument('--x',type=int);args=p.parse_args()
    filename=args.name
    if args.test:
        source=MASTER/'concept3'/'trains'/filename
        dest=QA/'study.png'
    else:
        source=ASSETS/(filename+'.png')
        dest=ASSETS/(filename+'-water.png')
    result,stats=run(source,dest,37 if 'red' in filename else 91)
    position=args.x
    if position is None:
        shots=json.loads((ROOT/'layout.json').read_text())['shots']
        shot=next(s for s in shots if 'express-'+s['key']==filename)
        train_width=result.width-2*PAD
        position=shot['bodyX'] if 'bodyX' in shot else shot['headX']-(train_width-8 if shot['direction']=='right' else 8)
    scene(source,result,Path(filename).stem,position)
    body_y=round(1110+.00125*(position-6821))
    stats['tested_world_xy']=[position-PAD,3291-body_y]
    (QA/(Path(filename).stem+'-water.json')).write_text(json.dumps(stats,indent=2))
    print(stats)
