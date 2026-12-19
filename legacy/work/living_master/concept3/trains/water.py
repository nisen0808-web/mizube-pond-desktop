from pathlib import Path
import cv2, numpy as np
from PIL import Image
import json

D=Path(__file__).resolve().parent
master=D.parents[1]
source=Image.open(master/'native.png')
def smooth(v):
    v=np.clip(v,0,1)
    return v*v*(3-2*v)

def run(name):
    car=np.asarray(Image.open(D/(name+'-four.png')).convert('RGBA'),dtype='f')
    h,w=car.shape[:2]
    a=car[:,:,3:4]/255
    prem=np.dstack((car[:,:,:3]*a,a))
    y,x=np.mgrid[:542,:w].astype('f')
    rippleGain=.28+.72*smooth((y-230)/185)
    wave1=y*.158 + .0032*x + .92*np.sin(.0041*x+.021*y)
    wave2=y*.283 - .0024*x + 1.02*np.sin(.0054*x-.028*y)
    wave3=y*.088 + .0029*x + .66*np.cos(.0027*x+.013*y)
    dx=rippleGain*(9*np.sin(wave1)+4*np.sin(wave2)+9*np.sin(wave3))
    dy=(.75+1.05*rippleGain)*np.sin(wave1+.93)+1.2*rippleGain*np.sin(wave3+1.5)
    # The mirrored car feet would land behind the vegetated toe of the embankment.
    # Only the exposed part of the superstructure reaches open water.
    sx=x+dx
    sy=559.-y+dy
    sampled=cv2.remap(prem,sx.astype('f'),sy.astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)
    mask=sampled[:,:,3].clip(0,1)
    pigments=np.clip(sampled[:,:,:3]/np.maximum(mask[:,:,None],.007),0,255)
    # Fine natural surface glints from a section of the actual still pond.
    specimen=np.asarray(source.crop((9780,2290,12440,2832)).convert('RGB'),dtype='f')
    lum=specimen[:,:,0]*.22+specimen[:,:,1]*.58+specimen[:,:,2]*.20
    hp=lum-cv2.GaussianBlur(lum,(0,0),4.5)
    optics=cv2.remap(hp,(750.+.51*x+115*np.sin(.002*x)).astype('f'),(y+5*np.sin(.0009*x)).astype('f'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT_101)
    patches=(.46+.54*np.sin(wave3+.5)*np.cos(.006*x-.041*y))
    glint=smooth((optics-2.)/13.)*.22 + smooth((np.sin(wave2+.7)-.73)/.27)*patches*(.06+.16*rippleGain)
    mask*=.86*(1-glint)*smooth((490.-sy)/32.)
    tint=np.float32([38,132,153])
    pigments=pigments*.76+tint*.24+np.clip(optics*.32,-5,7)[:,:,None]
    # Original roof reflections dissolve into long broken wavelets. Leave the broad
    # glass and panel regions legible, even with both trains on screen.
    fringe=smooth((220.-sy)/107.)*smooth((np.sin(wave1)+.56*np.sin(wave2+.3)-.18)/.78)
    mask*=1.-.59*fringe
    pigments*=1.-.05*fringe[:,:,None]
    rgb=np.dstack((np.clip(pigments,0,255),255*np.clip(mask,0,1))).round().astype('uint8')
    out=Image.fromarray(rgb)
    out.save(D/(name+'-reflection.png'),compress_level=5)
    demo=source.crop((6780,2198,6780+w,2740)).convert('RGBA')
    # Flat water for this contact sheet to avoid the original static train reflection.
    demo=Image.new('RGBA',out.size,(62,151,175,255));demo.alpha_composite(out)
    demo.convert('RGB').resize((1500,round(542*1500/w)),Image.Resampling.LANCZOS).save(D/(name+'-water-check.jpg'),quality=95)
    return {'image':name+'-reflection.png','size':list(out.size),'alpha_bounds':list(out.getchannel('A').getbbox()),'world_left':'body_left + 16','world_top':'3308 - body_top','clip':'crop to open pond water; vegetated near bank is in front'}
records=[run(k) for k in ['blue-right','vermilion-left']]
(D/'reflection.json').write_text(json.dumps(records,indent=2))
print(records)
