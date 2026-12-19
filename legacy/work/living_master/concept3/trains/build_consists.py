from pathlib import Path
import json, sys
import numpy as np
import cv2
from PIL import Image,ImageDraw,ImageFont,ImageFilter

P=Path(__file__).resolve().parent
MASTER=P.parents[1]
cv2.setNumThreads(3)
PADDING=8
H=594
joint=1324

def smooth(v):
    v=np.clip(v,0,1)
    return v*v*(3-2*v)

def paint(src,kind):
    a=np.asarray(src.convert('RGBA'),dtype='f')
    a[:,:,:3]*=a[:,:,3:4]/255
    if kind=='blue':
        formation=[('tailA',1228),('centerB',1376),('centerA',1248),('headB',1600)]
    else:
        formation=[('headLeft',1487),('centerB',1376),('centerA',1248),('tailRight',1295)]
    width=sum(n for _,n in formation)+2*PADDING
    canvas=np.zeros((H,width,4),'uint8')
    joints=[]
    cursor=PADDING
    for form,n in formation:
        y,u=np.mgrid[:H,:n].astype('f')
        x=u+cursor-PADDING
        targetRoof=200.-.0105*x
        targetFloor=472.-.0039*x
        targetWheel=568.+.00125*x
        def sample(q):
            roof=201.5-.0318*(q-96.)
            floor=472.-.0086*(q-96.)
            wheel=568.+.00125*(q-96.)
            # Keep native wheel diameter and all horizontal wheel/door spacing.
            # Reconcile the source roof pitches only in the sheet metal above the bogies.
            sy=np.where(y<targetRoof,roof+y-targetRoof,
                np.where(y<targetFloor,roof+(y-targetRoof)/(targetFloor-targetRoof)*(floor-roof),
                np.where(y<targetWheel-65,floor+(y-targetFloor)/(targetWheel-65-targetFloor)*(wheel-65-floor),wheel+y-targetWheel)))
            return cv2.remap(a,q.astype('f'),sy.astype('f'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)
        def splice(first,second,start,end):
            m=smooth((u-start)/(end-start))[:,:,None]
            return first*(1-m)+second*m
        if form=='tailA':
            result=sample(96+u)
        if form=='headB':
            result=sample(joint+u)
        if form=='centerB':
            # At the far end take an actual non-driving vestibule, retaining the full bogie.
            low=smooth((y-targetFloor-5)/18)
            result=splice(sample(joint+u),sample(joint+u-n),1197+72*low,1210+73*low)
        if form=='centerA':
            # Adjacent vestibule half comes from the right-hand carriage of the donor.
            low=smooth((y-targetFloor-4)/16)
            result=splice(sample(joint+u),sample(joint-n+u),135+290*low,151+290*low)
        if form=='headLeft':
            # Reverse only the blank cab end. Passenger windows, logos and doors keep
            # their reading direction. Rejoin the side between the two door jambs.
            low=smooth((y-targetFloor-3)/16)
            result=splice(sample(2924-u),sample(u-163),365+316*low,378+320*low)
        if form=='tailRight':
            # Use an unlettered flat rear end. The rightmost 180 px are authentic rump metal.
            low=smooth((y-targetFloor-4)/17)
            result=splice(sample(joint+u),sample(2715-joint-u),1026-215*low,1040-215*low)
        alpha=result[:,:,3:4].clip(0,255)
        rgb=np.clip(result[:,:,:3]*255/np.maximum(alpha,.01),0,255)
        bright=rgb.mean(axis=2)
        # In the donor a sliver of white rail crown runs between a pair of wheels.
        # Keep this fixed scenery on the background instead of carrying it with the car.
        contact=1.-smooth((y-targetWheel-.1)/1.35)
        stray=smooth((y-targetWheel+2.4)/2.7)*smooth((bright-135)/40)
        alpha*=((1.-stray)*contact)[:,:,None]
        canvas[:,cursor:cursor+n]=np.rint(np.dstack((rgb,alpha))).astype('uint8')
        cursor+=n
        joints.append(cursor)
    return Image.fromarray(canvas),joints[:-1]

def destination(im):
    # Restrained destination card behind the left-facing cab glazing.
    # Recomputed on the final orientation so both kanji retain their reading direction.
    layer=Image.new('RGBA',(156,52));d=ImageDraw.Draw(layer)
    d.rounded_rectangle((1,1,154,50),radius=6,fill=(25,43,49,239),outline=(118,136,132,247),width=3)
    font=ImageFont.truetype('C:/Windows/Fonts/YuGothB.ttc',40)
    d.text((78,27),'普 通',font=font,fill=(245,233,191,255),anchor='mm',stroke_width=0)
    # The cab glass spans about 110px at this scale. Fit a small horizontal sign
    # into its upper corner and preserve the glass tint on the card.
    sign=layer.resize((52,17),Image.Resampling.LANCZOS)
    im.alpha_composite(sign,(94,264))

def emblems(im,joints):
    badge=Image.open(P/'return-headmark.png').convert('RGBA')
    badge=badge.crop(badge.getchannel('A').point(lambda n:255 if n>18 else 0).getbbox())
    for x,width,height,ys,q in [(580,62,65,419,410)]+[(j+106,65,69,403,1430) for j in joints]:
        # Reproject its centre onto the same panel height as the original.
        sx=201.5-.0318*(q-96)
        sf=472.-.0086*(q-96)
        tx=200.-.0105*(x-PADDING)
        tf=472.-.0039*(x-PADDING)
        cy=round(tx+(ys-sx)/(sf-sx)*(tf-tx))
        ink=np.array(badge.resize((width,height),Image.Resampling.LANCZOS),dtype='f')
        ink[:,:,:3]*=np.float32([.988,.977,.941])
        ink[:,:,3]*=.975
        im.alpha_composite(Image.fromarray(ink.clip(0,255).round().astype('uint8')),(x-width//2,cy-height//2))

def write(k,source):
    im,joints=paint(Image.open(source),k)
    if k=='red':
        emblems(im,joints)
        destination(im)
    name='blue-right-four.png' if k=='blue' else 'vermilion-left-four.png'
    im.save(P/name,compress_level=5)
    preview=Image.new('RGBA',im.size,(102,123,125,255));preview.alpha_composite(im)
    preview.convert('RGB').resize((1920,round(H*1920/im.width)),Image.Resampling.LANCZOS).save(P/(k+'-review.jpg'),quality=96)
    print(k,im.size,im.getchannel('A').getbbox(),joints)
    return dict(image=name,source_size=im.size,alpha_bounds=im.getchannel('A').getbbox(),gangway_centres=joints,local_contact_datum=[PADDING,568],track_slope=.00125)

if __name__=='__main__':
    sources={'blue':MASTER/'rail'/'train-sprite.png','red':P/'red-plain.png'}
    selected=sys.argv[1:] or list(sources)
    info=[write(k,sources[k]) for k in selected]
    for k,record in zip(selected,info):
        (P/(k+'.json')).write_text(json.dumps(record,indent=2),encoding='utf-8')
