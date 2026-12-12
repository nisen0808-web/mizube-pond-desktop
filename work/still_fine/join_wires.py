"""Join the two native images of one utility span without breaking its visible conductors."""
import cv2
import numpy as np
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import median_filter
from scipy.signal import savgol_filter


def ribbon_centres(image, offset, x, anchors_x, anchors_y):
    """Follow subpixel centres of the painted dark strokes near coarse guide points."""
    gray=cv2.cvtColor(image,cv2.COLOR_BGR2GRAY)
    dark=cv2.morphologyEx(gray,cv2.MORPH_BLACKHAT,np.ones((13,1),np.uint8)).astype(np.float32)
    dark=cv2.blur(dark,(5,1))
    curves=[]
    for points in np.asarray(anchors_y).T:
        approximate=PchipInterpolator(anchors_x,points)(x)
        idx=np.maximum(0, np.rint(approximate).astype(int)[None,:]+np.arange(-4,5)[:,None])
        values=dark[idx,np.clip(x-offset,0,dark.shape[1]-1)[None,:]]
        best=idx[np.argmax(values,axis=0),np.arange(len(x))]
        yi=best[None,:]+np.arange(-2,3)[:,None]
        b=dark[yi,np.clip(x-offset,0,dark.shape[1]-1)[None,:]]
        center=np.sum((b*b)*yi,axis=0)/np.maximum(1,np.sum(b*b,axis=0))
        center=np.where(values.max(axis=0)>29,center,approximate)
        curves.append(savgol_filter(median_filter(center,5),19,2))
    return np.asarray(curves,dtype=np.float32)


def bridge(art, adjoining):
    # Common canvas locations of each wire, independently estimated from its two visible ends.
    pos=np.arange(5678,6435)
    xp=[5678,5700,5800,6000,6150,6250,6350,6434]
    old=ribbon_centres(art,4935,pos,xp,
                       [[218,230,241],[218,230,242],[221,234,246],[215,230,245],
                        [201,218,234],[188,206,223],[172,190,208],[155,175,193]])
    right_x=np.arange(6140,6435)
    xp=[6140,6150,6200,6250,6300,6350,6400,6434]
    right=ribbon_centres(adjoining,6105,right_x,xp,
                         [[182,192,213,222],[181,191,212,221],[174,184,206,216],
                          [166,177,200,210],[158,169,193,203],[150,161,185,196],
                          [141,152,177,188],[135,146,171,182]])
    # Extrapolate the swing of the four parallel strokes until it meets the crossarm.
    target=[]
    for track in right:
        fit=np.polyfit((right_x-6200)/500,track,2)
        curve=np.polyval(fit,(pos-6200)/500)
        curve[pos>=6140]=track
        target.append(curve)
    target=np.asarray(target,dtype=np.float32)
    g=np.clip((pos-5678)/(6140-5678),0,1)
    g=(g*g*(3-2*g)).astype(np.float32)
    mapped=old*(1-g)+target[[0,2,3]]*g
    extra=(old[0]+4.6)*(1-g)+target[1]*g
    start_y,end_y=65,305
    y=np.arange(start_y,end_y,dtype=np.float32)[:,None]
    # Interpolate a monotone, local vertical displacement instead of crossfading superposed wires.
    old_nodes=np.vstack([np.full(len(pos),start_y),old,np.full(len(pos),end_y-1)])
    new_nodes=np.vstack([old_nodes[0],mapped,old_nodes[-1]])
    map_y=np.empty((end_y-start_y,len(pos)),np.float32)
    for i in range(4):
        a,b=new_nodes[i:i+2]
        d,e=old_nodes[i:i+2]
        sel=(y>=a)&(y<=b)
        section=d+(y-a)*(e-d)/np.maximum(1,b-a)
        np.copyto(map_y,section.astype(np.float32),where=sel)
    src=art[start_y:end_y,pos[0]-4935:pos[-1]-4935+1].copy()
    xx=np.broadcast_to(np.arange(len(pos),dtype=np.float32),map_y.shape).copy()
    remapped=cv2.remap(src,xx,map_y-start_y,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
    # Borrow coverage, tint, and opacity from the real painted top stroke for the fourth conductor.
    ddy=y-extra[None,:]
    donor_x=np.maximum(xx,24)
    donor_center=old[0][np.maximum(np.arange(len(pos)),24)]
    donor_y=np.clip(donor_center[None,:]+ddy-start_y,0,end_y-start_y-1).astype(np.float32)
    donor=cv2.remap(src,donor_x,donor_y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
    bg=np.maximum(cv2.remap(src,donor_x,np.broadcast_to((donor_center-5-start_y)[None,:],xx.shape).astype(np.float32),
                            cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE),
                  cv2.remap(src,donor_x,np.broadcast_to((donor_center+5-start_y)[None,:],xx.shape).astype(np.float32),
                            cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)).astype(np.float32)
    ratio=np.clip((donor+3)/(bg+3),.06,1)
    coverage=np.clip(3.4-np.abs(ddy),0,1)*np.clip((extra-mapped[0]-1)/2,0,1)
    remapped*=1-coverage[:,:,None]*(1-ratio)
    out=art.copy()
    out[start_y:end_y,pos[0]-4935:pos[-1]-4935+1]=np.clip(np.rint(remapped),0,255).astype(np.uint8)
    return out
