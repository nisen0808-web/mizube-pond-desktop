from pathlib import Path
import cv2
import numpy as np
from scipy.ndimage import distance_transform_edt
from PIL import Image
HERE=Path(__file__).resolve().parent
L2=HERE.parent.parent
DEST=L2/'new/mammals/rabbit'
W,H=690,525
BOX=(2840,3270,3530,3795)
rgb=np.array(Image.open(HERE/'original.png').convert('RGB'))
def polygon(pts,blur=0):
    out=np.zeros((H,W),np.uint8);cv2.fillPoly(out,[np.int32(pts)],255,lineType=cv2.LINE_AA)
    return cv2.GaussianBlur(out,(0,0),blur) if blur else out
out=[(79,391),(80,374),(90,367),(121,379),(117,354),(120,317),(131,284),(154,254),(186,237),(214,225),(253,213),(293,205),(333,207),(366,212),(393,224),(420,241),(401,222),(385,207),(381,195),(386,188),(396,185),(412,190),(438,200),(466,216),(490,238),(509,260),(528,287),(517,249),(508,214),(503,182),(503,145),(505,115),(506,102),(512,90),(523,85),(535,91),(545,104),(555,123),(565,155),(571,189),(576,226),(580,268),(584,304),(603,322),(619,341),(627,358),(630,379),(632,399),(637,414),(643,425),(643,435),(635,442),(619,444),(601,441),(575,435),(551,426),(534,417),(509,425),(482,433),(482,440),(496,450),(506,458),(507,464),(496,467),(468,470),(444,467),(420,460),(398,444),(371,441),(366,450),(391,453),(409,460),(423,474),(424,481),(410,483),(401,488),(373,483),(352,487),(321,484),(278,484),(240,483),(200,484),(182,480),(185,465),(195,448),(205,434),(174,444),(146,444),(128,440),(112,438),(98,426),(89,412)]
ee=[[(497,75),(543,73),(580,127),(592,229),(593,298),(585,315),(571,323),(552,320),(539,306),(528,281),(513,248),(505,215),(497,167)],[(374,179),(397,178),(450,194),(494,225),(529,267),(546,294),(551,315),(538,325),(523,322),(514,314),(485,303),(463,299),(443,284),(422,264),(410,240),(395,220),(382,209)]]
def kernel(n):return cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(n,n))
def run():
    rough=polygon(out);mask=np.zeros((H,W),np.uint8)
    mask[cv2.dilate(rough,kernel(23))>0]=2;mask[cv2.dilate(rough,kernel(5))>0]=3;mask[cv2.erode(rough,kernel(15))>230]=1
    bg=np.zeros((1,65),np.float64);fg=bg.copy();cv2.setRNGSeed(205)
    cv2.grabCut(rgb[:,:,::-1].copy(),mask,None,bg,fg,5,cv2.GC_INIT_WITH_MASK)
    solid=np.uint8((mask==1)|(mask==3));n,labels,stats,_=cv2.connectedComponentsWithStats(solid);solid=np.uint8(labels==1+np.argmax(stats[1:,cv2.CC_STAT_AREA]))
    inner=cv2.erode(solid,kernel(7)).astype(bool);outer=~cv2.dilate(solid,kernel(9)).astype(bool)
    pf=distance_transform_edt(~inner,return_indices=True)[1];pb=distance_transform_edt(~outer,return_indices=True)[1];cp=rgb.astype(float);f=cp[tuple(pf)];b=cp[tuple(pb)];v=f-b
    a=np.clip(np.sum((cp-b)*v,axis=2)/(np.sum(v*v,axis=2)+.01),0,1);a[inner]=1;a[outer]=0;a=np.clip((a-.035)/.93,0,1)
    rr,gg,bb=cp[:,:,0],cp[:,:,1],cp[:,:,2];yy,xx=np.indices(solid.shape)
    gap=[(246,449),(255,443),(266,438),(280,433),(294,429),(309,426),(324,430),(345,436),(365,432),(381,428),(393,431),(404,440),(415,446),(438,457),(442,462),(428,471),(420,465),(411,460),(396,455),(380,451),(361,449),(346,449),(328,450),(300,452),(270,453),(250,452)]
    a*=1-polygon(gap,.8)/255
    outline_green=(gg-rr>8)&(gg-bb>25)&(yy>428)&(xx<205)&(yy>452-(xx-148)*.36)
    a[outline_green]=0
    green=(((gg-rr>11)&(gg-bb>38))|((gg-rr>3)&(gg-bb>82)))&inner&(yy>378)&((xx<410)|(yy>433))
    cc=cv2.inpaint(rgb.copy(),cv2.dilate(np.uint8(green),kernel(3)),3,cv2.INPAINT_TELEA).astype(float)
    de=np.clip((cc-(1-a[:,:,None])*b)/np.maximum(a[:,:,None],.075),0,255)
    w=np.clip((1-a)*2,0,1)[:,:,None];cc=np.uint8(cc*(1-w)+de*w)
    def write(name,colors,alpha):
        layer=np.dstack([colors,np.uint8(np.rint(255*np.clip(alpha,0,1)))]);layer[layer[:,:,3]==0]=0;Image.fromarray(layer).save(HERE/(name+'.png'));return layer
    sprite=write('sprite',cc,a)
    poly1=polygon(ee[0],.45)/255;poly2=polygon(ee[1],.45)/255
    e1=poly1*a;e2=poly2*(1-poly1)*a
    write('long',cc,e1);write('back',cc,e2)
    edge=np.interp(xx,[340,375,405,436,469,494,522,552,573,586],[210,218,231,245,261,280,298,309,306,310])
    overlap=np.maximum(e1,e2)*np.clip((yy-edge)/3,0,1)
    y2=np.clip(np.rint(yy+22+10*np.clip((525-xx)/90,0,1)).astype(int),0,H-1)
    cc2=(cc*(1-overlap[:,:,None])+cc[y2,xx]*overlap[:,:,None]).astype(np.uint8)
    write('core',cc2,a*(1-np.maximum(poly1,poly2))+np.minimum(a,overlap))
    matte=Image.new('RGB',(W,H),'#46858a');i=Image.fromarray(sprite);matte.paste(i,mask=i.getchannel('A'));matte.save(HERE/'key-check.jpg',quality=95)
if __name__=='__main__':run()
