from pathlib import Path
import cv2, numpy as np
from scipy.signal import find_peaks
R=Path(__file__).resolve().parent
a=cv2.imread(str(R.parents[2]/"outputs/Mizube_Railside_15360x4320.png"))
g=cv2.cvtColor(a,cv2.COLOR_BGR2GRAY).astype(np.float32)
def edges(x,y,r,axis):
 if axis==0: vals=g[:,x-7:x+8].mean(axis=1); st=y-r; en=y+r
 else: vals=g[y-7:y+8].mean(axis=0); st=x-r; en=x+r
 v=np.abs(cv2.GaussianBlur(vals[:,None],(1,9),1.7)[:,0]-np.roll(cv2.GaussianBlur(vals[:,None],(1,9),1.7)[:,0],2))
 p=find_peaks(v[st:en],height=5,distance=6)[0]+st
 return [(int(i),int(v[i])) for i in p if v[i] >= np.percentile(v[p],45)]
for x in (13000,13545):
 print("upper:",x,edges(x,988,190,0))
 print("reflected:",x,edges(x,2868,190,0))
for x in (13345,13540):
 print("lower:",x,edges(x,1490,170,0))
 print("reflected:",x,edges(x,2450,185,0))
for yy in (975,2825,2870,1470,2380,2440):
 print("x",yy,edges(13300,yy,500,1))
