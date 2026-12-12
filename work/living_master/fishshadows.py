"""Lift the two painted koi shadows with their transparent daylight falloff."""
from fishprep import *
SHADOWS=[
 {'box':(8420,3940,9090,4165),'outline':[(95,125),(112,111),(141,93),(185,83),(220,80),(243,70),(277,67),(301,65),(337,59),(350,47),(369,40),(387,39),(401,42),(426,43),(446,41),(470,34),(494,32),(516,28),(534,26),(543,34),(532,47),(515,54),(480,63),(447,68),(423,75),(393,79),(371,89),(345,98),(316,103),(304,107),(290,123),(280,132),(254,134),(229,136),(221,142),(205,142),(190,139),(178,134),(163,138),(149,141),(118,140),(101,136)],'head':(107,126),'tail':(505,44)},
 {'box':(9320,4050,10060,4300),'outline':[(87,165),(99,152),(123,142),(135,133),(144,128),(157,131),(181,121),(196,111),(218,104),(241,94),(243,86),(263,83),(289,86),(319,85),(349,79),(384,68),(409,62),(431,62),(442,59),(466,53),(489,50),(528,50),(550,56),(572,61),(598,61),(620,64),(632,71),(628,83),(616,90),(592,94),(566,95),(548,92),(525,89),(504,92),(479,99),(461,103),(447,101),(431,103),(412,111),(403,115),(386,131),(379,135),(355,133),(333,136),(322,141),(313,151),(310,156),(285,159),(260,156),(246,153),(234,158),(224,165),(198,170),(181,180),(166,185),(162,193),(148,190),(128,182),(101,177),(90,171)],'head':(106,165),'tail':(591,69)}
]
native=Image.open(HERE/'native.png').convert('RGB'); zone=(7000,3150,11200,4320);water=arr(native.crop(zone))
avoid=[(8620,3820),(9560,3940),(8720,4034),(9680,4178)]
for i,s in enumerate(SHADOWS):
    box=s['box']; rgb=arr(native.crop(box));h,w=rgb.shape[:2]
    outline=np.zeros((h,w),np.uint8);cv2.fillPoly(outline,[np.int32(s['outline'])],255)
    # Dilated, feathered envelope includes the soft shadow penumbra and ends naturally on water.
    edge=cv2.GaussianBlur(cv2.dilate(outline,np.ones((13,13),np.uint8)),(21,21),3.8)
    fixed,clean,shift=repaint(water,rgb,edge,avoid,box,zone[:2])
    # The shadow darkens whatever water lies below it. Infer the opacity of the
    # original blue shadow pigment relative to the reconstructed pool floor.
    restored=Image.fromarray(fixed); restored.putalpha(Image.fromarray(clean));restored.save(PKG/f'sand-{i}.png',optimize=True)
    pigment=np.array([.5,47,104],np.float32)
    cf=fixed.astype(np.float32);original=rgb.astype(np.float32)
    denom=np.maximum(80,np.sum((cf-pigment)**2,axis=2))
    shade=np.sum((cf-original)*(cf-pigment),axis=2)/denom
    shade=np.clip(shade,0,.88) * (edge/255)
    shade=cv2.GaussianBlur(shade,(5,5),.85)
    alpha=np.rint(shade*255).astype(np.uint8)
    keep=np.repeat(pigment[None,None,:],h,axis=0);keep=np.repeat(keep,w,axis=1)
    # Preserve real colour changes in the original deepest shadow without importing bed caustics.
    mask=shade[:,:,None]
    estimate=(original-(1-mask)*cf)/np.maximum(mask,.01)
    keep+=.32*(np.maximum(pigment-[3,18,22],np.minimum(pigment+[3,18,22],estimate))-pigment)
    shadow=Image.fromarray(np.dstack((keep.clip(0,255).astype('uint8'),alpha)),'RGBA')
    shadow.save(PKG/f'shade-{i}.png',optimize=True)
    preview=native.crop(box);preview.paste(restored,(0,0),restored)
    preview.save(QA/f'clear-shadow-{i}.jpg',quality=95);preview.paste(shadow,(0,0),shadow);preview.save(QA/f'composite-shadow-{i}.jpg',quality=95)
    print(i,shift,flush=True)

