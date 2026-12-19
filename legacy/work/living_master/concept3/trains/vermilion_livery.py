from pathlib import Path
import cv2
import numpy as np
from PIL import Image

dest = Path(__file__).resolve().parent
master = dest.parents[1]
blue = Image.open(master/'rail'/'train-sprite.png').convert('RGBA')
image = np.asarray(blue)
clean = np.asarray(Image.open(master.parent/'daylight_details'/'train'/'source.png')
                   .convert('RGB').crop((35, 40, 3054, 633))).astype('float32')
out = image[:, :, :3].astype('float32').copy()
h, w = clean.shape[:2]
y, x = np.ogrid[:h, :w]
r, g, b = np.moveaxis(clean, 2, 0)

def smooth(a):
    u = np.clip(a, 0, 1)
    return u*u*(3-2*u)

def blend(base, color, matte):
    return base + (color-base)*matte[..., None]

def line(center, thickness):
    return smooth((thickness/2+.8-np.abs(y-center))/1.5)

# Paint on the actual blue enamel, including the doors. The original blue was
# a different saturation at the rounded nose where it turns out of the sun.
top = np.interp(x, [92, 1261, 1372, 2668, 2923], [379,362,360,334,335])
foot = np.interp(x, [92, 1261, 1372, 2668, 2923], [476,469,470,456,456])
panel = smooth((y-top+8)/7)*smooth((foot+3-y)/4)
enamel = smooth((b-r-13)/24)*smooth((g-r-4)/18)*smooth((b-g-4)/15)*panel
# A neutral brushstroke on this thin section is part of the metal hardware.
# Preserve those highlights and the same native fluctuations in the steel skin.
light = .105*r+.55*g+.345*b
illum = np.clip(light/202., .12, 1.37)**1.23
relief = light-cv2.GaussianBlur(light, (0,0), 3.0)
red = np.float32([208.,73.,46.])*illum[...,None]+.33*relief[...,None]
spec = smooth((r-112)/120)*smooth((light-170)/53)
red += np.float32([11.,20.,19.])*spec[...,None]
# The broad cream belt and fine golden keyline wrap the whole front below its
# curved central apron. Their lines follow the enamel as it turns into shade.
stripe = np.interp(x, [94, 1242, 1342, 2603, 2685, 2832, 2922],
                   [442,431,429,413,412,411,413])
fw = np.interp(x, [100,2690,2923], [10.8,13.5,12.1])
level = np.maximum(illum,.32)[...,None]
cream = np.float32([244.,217.,159.])*level+.26*relief[...,None]
cream = blend(cream, np.float32([255,238,201])*level, line(stripe-fw*.33, 1.5)*.59)
coat = blend(red, cream, line(stripe, fw))
gold = np.float32([224.,177.,102.])*level+.21*relief[...,None]
coat = blend(coat, gold, line(stripe+fw*.5+5.2,2.2)*.85)
# At the bellows the belt is interrupted. Darken only the existing blue
# reflectance of the folded rubber and leave its vertical ribs untouched.
joint = smooth((x-1272)/3)*(1-smooth((x-1350)/3))
steel = (.18*r+.48*g+.34*b)[...,None]*np.float32([.89,.90,.88])
coat = blend(coat, steel, joint)
out = blend(out, np.clip(coat,0,255), enamel)
# A blue pilot plate flanks the coupler at the very front. Respray this small
# metal shield without affecting the black coupler, grey plough or bogies.
pilot = smooth((x-2834)/18)*smooth((y-foot+1)/3)*smooth((b-g-12)/20)*smooth((g-r-25)/25)
pilot *= smooth((546-y)/10)
pilot_paint = np.float32([142.,54.,43.])*np.clip(light/136.,.23,1.28)[...,None]+.27*relief[...,None]
out = blend(out, np.clip(pilot_paint,0,255),pilot)

# Reshape only the glass illumination. The brushed-metal rims, the circular
# contours and the driver windows remain exactly as painted in the source.
def lamp(cx, cy, rx, ry, top_lamp=False):
    global out
    d=np.sqrt(((x-cx)/rx)**2+((y-cy)/ry)**2)
    matte=smooth((1-d)*5.5)
    if top_lamp:
        matte*=smooth((light-62)/64)
        lumin=np.clip(light*.72+80,50,250)
        optic=np.stack([lumin+7,lumin+6,lumin-3],axis=-1)
    else:
        matte*=smooth((r-b-24)/46)
        lumin=np.clip(.65*r+.25*g+.1*b+10,50,251)
        optic=np.stack([lumin+9,lumin+1,lumin-20],axis=-1)
    out=blend(out,np.clip(optic,0,255),matte)

lamp(2746.8,394.7,11.8,14.4)
lamp(2902.4,398.2,10.5,13.8)
lamp(2820.7,163.8,11.7,13.8,True)
tail=np.sqrt(((x-122.25)/4.9)**2+((y-428)/5.3)**2)
tail_m=smooth((1-tail)*3.6)*smooth((r-g-24)/38)
tail_glass=np.stack([r*.4+153,g*.39+17,b*.33+15],axis=-1)
out=blend(out,np.clip(tail_glass,0,255),tail_m)

train=Image.fromarray(np.dstack((np.clip(np.rint(out),0,255).astype('uint8'),image[:,:,3])))
train.save(dest/'red-plain.png')
badge=Image.open(dest/'return-headmark.png').convert('RGBA')
crop=badge.getchannel('A').point(lambda n:255 if n>18 else 0).getbbox()
badge=badge.crop(crop)
for cx,cy,bw,bh in [(187,420,61,65),(1430,403,67,71)]:
    mark=badge.resize((bw,bh),Image.Resampling.LANCZOS)
    # The accent is enamel mounted to the flank. Retain subtle native metal
    # shading underneath it to match the scale and light of the original print.
    left=cx-bw//2;top=cy-bh//2
    area=np.array(mark).astype('float32')
    local=illum[top:top+bh,left:left+bw]
    area[:,:,:3]*=np.clip(.935+local*.07,.965,1.025)[...,None]*np.float32([1,.986,.938])
    area[:,:,3]*=.975
    train.alpha_composite(Image.fromarray(area.clip(0,255).round().astype('uint8')),(left,top))
train.save(dest/'vermilion-base.png')
back=Image.new('RGBA',blue.size,(124,134,133));back.alpha_composite(train)
back.convert('RGB').resize((1510,297),Image.Resampling.LANCZOS).save(dest/'vermilion-qa.jpg',quality=96)
print('native size',train.size,'bbox',train.getchannel('A').getbbox(),'alpha same',
      np.array_equal(np.asarray(train.getchannel('A')),image[:,:,3]))
