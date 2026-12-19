"""Paint a soft motion matte from the approved water and its existing foreground silhouettes."""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

BASE=Path(__file__).resolve().parents[3]/"native.png"
OUT=Path(__file__).resolve().parent.parent
scale=2
width,height=1536,432
top=193

def smooth(a,b,d):
    t=np.clip((d-a)/(b-a),0,1)
    return t*t*(3-2*t)

source=Image.open(BASE).convert("RGB").resize((width*scale,height*scale),Image.Resampling.LANCZOS)
art=np.asarray(source).astype(np.float32)
r,g,b=art.transpose(2,0,1)
yy,xx=np.mgrid[:height*scale,:width*scale].astype(np.float32)/scale

# Far bank follows the tips of water-contact stones (entirely in illustration coordinates).
shore_x=[0,190,284,416,518,655,795,898,1029,1109,1226,1330,1451,1536]
shore_y=[204,204,204.5,204,204,202.4,202.1,203.2,204,204.5,205.5,205,205.5,206.0]
far=np.interp(xx,shore_x,shore_y)
wet=yy>=far
# Solid left bank and a guide around the visible iris leaves, wildflowers, turf, and boulders.
left_x=[0,170,184,190,200,215,235,255,275,300,320,350,380,410,440,467,490,515,533,545,558,575,585,595,610]
solid=[432,432,299,300,302,303,305,307,309,311,313,317,320,326,334,343,353,363,375,396,397,398,404,440,455]
fringe=[195,195,198,209,206,211,218,238,251,273,270,280,279,303,302,291,302,319,335,355,389,390,396,420,444]
left_solid=(xx<608)&(yy>np.interp(xx,left_x,solid))
left_zone=(xx<611)&(yy>np.interp(xx,left_x,fringe)-3)
# Foreground reeds at right crop obscure the water but their narrow gaps remain transparent.
right_x=[1270,1310,1345,1370,1390,1410,1430,1450,1470,1490,1508,1521,1535]
right_solid=[455,454,449,447,443,438,438,435,433,429,423,417,412]
right_fringe=[453,443,404,390,350,347,337,311,273,276,274,284,298]
right_land=(xx>=1270)&(yy>np.interp(xx,right_x,right_solid))
right_zone=(xx>=1270)&(yy>np.interp(xx,right_x,right_fringe)-2)
# Water between foreground plants is blue/cyan. A protruding leaf, plume, flower or stone
# is retained even where it is too thin to outline individually at desktop resolution.
warm=(r>b-6)&(g>b-5)
leaf=(g>b+6)
iris=(b>g*1.14)&(r>g*.85)
fg=((warm|leaf|iris)&(left_zone|right_zone)) | left_solid | right_land
# Exclude the full tree and its emerging roots, not just the segmented green portions.
trunk=xx<np.interp(yy,[193,207,222,250,277,304,432],[204,198,195,189,187,184,184])
fg |=trunk
wet&=~fg
# Clip near the extreme left grasses only. Give every shore silhouette its own quiet margin.
dist=cv2.distanceTransform(wet.astype(np.uint8),cv2.DIST_L2,5)/scale
strength=smooth(.45,5.5,dist)*smooth(.6,10,yy-far)
# Existing painted koi are seen through water. Attenuate the shift at their body centres.
for cx,cy,rx,ry,angle,keep in [(862,383,24,6,-19,.53),(956,397,21,5.5,-17,.54),(1193,365,21,5.0,13,.31)]:
    theta=np.deg2rad(angle)
    u=(xx-cx)*np.cos(theta)+(yy-cy)*np.sin(theta)
    v=-(xx-cx)*np.sin(theta)+(yy-cy)*np.cos(theta)
    d=np.sqrt((u/rx)**2+(v/ry)**2)
    strength*=keep+(1-keep)*smooth(.47,1.7,d)
alpha=np.uint8(np.clip(strength[top*scale:]*255+.5,0,255))
rgba=np.empty((*alpha.shape,4),np.uint8)
rgba[:,:,:3]=255
rgba[:,:,3]=alpha
Image.fromarray(rgba).save(OUT/"shore.png",optimize=True)
# A local QA preview, solely for verifying actual shoreline/plant coverage.
vis=np.asarray(source).copy().astype(np.float32)
m=strength[:,:,None]*.46
vis=vis*(1-m)+np.array([235,41,120])*m
Image.fromarray(vis.astype(np.uint8)).resize((1536,432),Image.Resampling.LANCZOS).save(OUT/"test"/"mask-qa.jpg",quality=94)
