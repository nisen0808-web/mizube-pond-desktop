from pathlib import Path
import cv2,numpy as np
R=Path(__file__).resolve().parent
src=cv2.imread(str(R.parents[2]/"outputs"/"Mizube_Railside_15360x4320.png"))
def line(x,y0,y1,step):
 p=src[y0:y1,x-12:x+13,::-1].mean(axis=1)
 for k in range(0,len(p),step):
  print(y0+k, np.rint(p[k:k+step].mean(axis=0)).astype(int).tolist(),end="; ")
 print()
for x,xr in [(7420,7455),(7990,8020),(8650,8670),(9170,9180)]:
 print("train source",x);line(x,1430,1620,10)
 print("reflection",xr);line(xr,2270,2460,10)
