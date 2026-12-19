from pathlib import Path
import json
import numpy as np
import cv2
from PIL import Image, ImageDraw
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d

D=Path(__file__).resolve().parent
src=Image.open(D.parent.parent/'outputs/Mizube_Daylight_Fine_15360x4320.png').convert('RGB')
L,T,R,B=9650,1588,12155,1765
img=np.array(src.crop((L,T,R,B)))
H,W=img.shape[:2]; iy,ix=np.mgrid[:H,:W];x=ix+L;y=iy+T; xx=x[0]
def fade(a):
    a=np.clip(a,0,1);return a*a*(3-2*a)
def mix(base,paint,alpha):
    return np.clip(base.astype(np.float32)+(paint.astype(np.float32)-base)*alpha[...,None],0,255)
def remap(im,u,v):
    return cv2.remap(im,np.broadcast_to(u,(H,W)).astype('float32'),np.broadcast_to(v,(H,W)).astype('float32'),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
def poly(points, feather=.65):
    a=np.zeros((H,W),'uint8'); coords=np.array([(u-L,v-T) for u,v in points],np.int32);cv2.fillPoly(a,[coords],255,lineType=cv2.LINE_AA);return cv2.GaussianBlur(a.astype('float32')/255,(0,0),feather)
def curve(anchors):
    a,b=map(np.array,zip(*anchors));return PchipInterpolator(a,b,extrapolate=False)(np.clip(xx,a[0],a[-1]))

# Old ridge in the asphalt/ballast is lifted back into the tangent. The displacement
# tapers vertically through the meadow and ballast so they remain continuous.
anchors=[(9650,1686),(9745,1685),(9772,1682),(9782,1676),(9820,1676),(9880,1676),(9970,1677),(10080,1678),(10145,1678),(10200,1676),(10370,1675),(10560,1675),(10582,1674),(10600,1673),(10610,1671),(10620,1669),(10630,1666),(10640,1662),(10650,1658),(10660,1656),(10670,1654),(10680,1652),(10694,1651),(10706,1649),(10740,1649),(10752,1649),(10760,1650),(10770,1653),(10780,1657),(10790,1662),(10800,1666),(10810,1671),(10820,1676),(10830,1681),(10845,1684),(10864,1686),(10902,1685),(10915,1684),(10938,1684),(10950,1682),(10971,1678),(10985,1673),(11000,1671),(11010,1672),(11023,1670),(11042,1669),(11058,1671),(11070,1673),(11083,1675),(11110,1675),(11152,1674),(11200,1675),(11302,1675)]
old=curve(anchors); far=1675.25+.00125*(xx-10200); near=far+19
start=fade((xx-9745)/52); approach=start*(1-fade((xx-11295)/10)); d=old-far
vertical=fade((y-(far-82))/66)*fade(((near+62)-y)/48)
result=remap(img,ix,iy+d*vertical*approach); result=result.astype('float32')

# For the paving preserve the diagonal white shoulder, deleting only the former
# undulating strokes and blending in shaded pigment farther from the two railheads.
oldfar=curve([(11478,1683),(11530,1683),(11550,1681),(11610,1678),(11645,1678),(11688,1682),(11725,1683),(11768,1684),(11810,1682),(11840,1680),(11965,1680),(12020,1679),(12064,1678),(12115,1679)])
oldnear=curve([(11478,1721),(11515,1721),(11548,1721),(11577,1716),(11606,1712),(11623,1711),(11650,1711),(11668,1712),(11700,1716),(11721,1718),(11748,1718),(11767,1717),(11788,1715),(11812,1714),(11828,1715)])
edge=curve([(11474,1648),(11500,1650),(11548,1655),(11590,1660),(11625,1664),(11653,1669),(11676,1673),(11697,1680),(11726,1689),(11752,1697),(11782,1705),(11806,1710),(11825,1715),(11851,1720),(11900,1733),(11960,1751),(12120,1790)])
right=(x>=11475)&(x<=12125)
m=((abs(y-oldfar)<11)&right)|((abs(y-oldnear)<8)&(x>=11475)&(x<11837))
inpaint=cv2.inpaint(img,(m*255).astype('uint8'),6,cv2.INPAINT_TELEA)
result=mix(result,inpaint,cv2.GaussianBlur(m.astype('float32'),(0,0),.55))
# Borrow immediately adjacent strokes parallel to the road shoulder; this preserves
# the diagonal painted edge where the two curled lines used to cross it.
vals=[];weights=[]
for dx in [-96,-74,-52,-35,35,52,74,96]:
    u=np.clip(ix+dx,0,W-1); fv=edge[u]; v=y+fv-edge
    c=remap(img,u,v-T); mf=remap((m*255).astype('uint8'),u,v-T)/255
    rv=(u+L>11483)&(u+L<11837)&(v<1757)&(v>1649)
    # Bright poles are excluded from the paving-edge clone.
    rv&=~(((u+L>11650)&(u+L<11672)&(v<1674))|((u+L>11732)&(u+L<11760)&(v<1690))|((u+L>11835)&(u+L<11863)&(v<1703)))
    w=(1-mf)**4*rv/(.5+abs(dx)/65);vals.append(c.astype('float32')*w[...,None]);weights.append(w)
sw=np.sum(weights,axis=0);c=np.sum(vals,axis=0)/np.maximum(1e-6,sw[...,None]); edgeband=1-fade((abs(y-edge)-4)/12)
result=mix(result,c,edgeband*m*fade(sw/1.0)*(x<11850))

# Real ballast, web, plates and sleepers from the straight section on the same line.
# The two crowns in the donor are independently flattened before the strip is fit.
donor=np.array(src.crop((6080,1648,6660,1740)))
u0=xx-9770+16*np.sin((xx-9770)*.008)+9*np.sin((xx-9770)*.018)
u=65+np.abs(((u0+181)%930)-465)
don_back=1673.3+.001*(u-160);don_near=1693.9+.001*(u-160)
v=don_back+(y-far)*(don_near-don_back)/19
rail=remap(donor,u,v-1648).astype('float32');rail=rail*np.array([.98,.92,.93])+np.array([2.,4.,9.]);
# The rolled metal above ballast is more muted than the same surface on road.
metal=fade((y-(far-2.8))/2.6)*fade(((near+15)-y)/8)
# At the right verge some of the low sleepers disappear into sunlit grass.
shoulder=fade((edge-y-2)/13); left=approach; verge=(x>11475)*shoulder
strength=metal*np.maximum(left,verge*.92)*fade((12123-x)/6)
result=mix(result,rail,strength)

# A newly painted closeup of crossing steel gives the embedded material its own
# specular color and flangeway; it differs from the raised webs over the ballast.
gen=np.array(Image.open(D/'rail-asphalt-redraw.png').convert('RGB'))
road=fade((y-edge+6)/12)*(x>=11475)&np.ones_like(x,dtype=bool) if False else fade((y-edge+6)/12)*(x>=11475)
for is_near,line in enumerate((far,near)):
    yy=(y-line);gx=140+np.mod((x-11478)*2.5+is_near*160,1430)
    mat=remap(gen,gx,406.9+yy*3.35).astype('float32');mat=mat*np.array([.86,.85,.82])+np.array([16,17,18]);
    # A flangeway sits on the gauge side of each rail, inset into the asphalt.
    if is_near:
        ga=fade((yy+4.2)/1.1)*fade((-yy-1.0)/1.2)*.90
        result=mix(result,np.array([66,69,78]),road*ga)
    else:
        ga=fade((yy-2.4)/1.2)*fade((7.1-yy)/1.35)*.88
        result=mix(result,np.array([75,72,77]),road*ga)
    a=fade((yy+2.5)/1.5)*fade((4.5-yy)/1.75)
    result=mix(result,mat,road*a)

# The original foreground is put back ahead of both steel surfaces, including
# their anti-aliased edges. Half-hidden ties stay half hidden by the same leaves.
protect=np.zeros((H,W),np.float32)
for pts in [
 [(10858,1590),(10906,1590),(10906,1650),(10890,1682),(10884,1735),(10855,1735)],
 [(11123,1620),(11142,1620),(11139,1727),(11113,1723)],
 [(11197,1640),(11200,1640),(11195,1710),(11194,1738),(11188,1738)],
 [(11246,1635),(11262,1635),(11262,1742),(11242,1742)],
 [(11316,1642),(11350,1641),(11359,1606),(11387,1606),(11394,1640),(11478,1640),(11478,1751),(11302,1755),(11302,1660),(11315,1656)],
 [(11650,1641),(11667,1641),(11672,1670),(11656,1668)],
 [(11733,1640),(11753,1640),(11755,1680),(11755,1684),(11736,1684)],
 [(11836,1644),(11857,1644),(11863,1699),(11836,1698)],
 [(11906,1630),(12006,1630),(12006,1686),(12021,1688),(12023,1744),(11893,1740),(11893,1689),(11906,1687)],
 [(12020,1640),(12048,1640),(12050,1735),(12021,1735)],
 [(12116,1610),(12154,1610),(12154,1755),(12110,1755),(12109,1712),(12115,1712)]
]: protect=np.maximum(protect,poly(pts))
f=img.astype('float32');r,g,b=f.transpose(2,0,1)
green=fade((g-b-29)/32)*fade((g-r+15)/33)
foreground=fade((y-(old+5))/9)*((x<11306)&(x>9760))
# Include the tiny bright-green stalks already in front of the crown and the big
# foreground bushes on both sides of the grey mast. No canopy is painted over steel.
front_bush=np.maximum(poly([(10656,1712),(10688,1687),(10722,1665),(10748,1675),(10762,1667),(10806,1701),(10817,1732),(10663,1748)]),poly([(10815,1691),(10829,1674),(10843,1684),(10854,1704),(10879,1675),(10909,1667),(10919,1678),(10936,1696),(10955,1687),(10972,1670),(11005,1672),(11037,1677),(11057,1689),(11076,1698),(11118,1722),(11115,1742),(10825,1753)]))
protect=np.maximum(protect,green*np.maximum(foreground,front_bush))
protect=np.maximum(protect,green*fade((y-near-3)/8)*fade((edge-y+1)/6)*(x>11477))
result=mix(result,img,protect)

# Emit an actual alpha matte. Completely unchanged pixels have exactly zero weight.
patch=np.rint(np.clip(result,0,255)).astype('uint8');delta=np.max(abs(patch.astype('int16')-img.astype('int16')),axis=2)
mask=(delta>0).astype('uint8')*255
cv2.setNumThreads(3)
Image.fromarray(patch).save(D/'rail-source-repair.png',compress_level=6)
Image.fromarray(mask,'L').save(D/'rail-source-mask.png')
(D/'rail.json').write_text(json.dumps([{'image':'rail-source-repair.png','mask':'rail-source-mask.png','box':[L,T,R,B]}]),encoding='utf8')
def qa(name,box,ratio=1):
    ox,oy,ex,ey=box; before=src.crop(box); after=before.copy();after.paste(Image.fromarray(patch),(L-ox,T-oy),Image.fromarray(mask));
    sheet=Image.new('RGB',(before.width,before.height*2+5),'white');sheet.paste(before,(0,0));sheet.paste(after,(0,before.height+5));sheet.resize((round(sheet.width*ratio),round(sheet.height*ratio)),Image.Resampling.LANCZOS).save(D/name,quality=94)
qa('rail-geometry-review.jpg',(9610,1620,11295,1737),.80)
qa('rail-crossing-review.jpg',(11100,1615,12155,1753),1)
print('patch pixels',int(np.sum(mask>0)), 'box',L,T,R,B)
