"""Verify cloud motion and loop boundaries using raw frames from the desktop renderer."""
import numpy as np
import os,subprocess as sp,sys
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
def frames(exe,times,box=(0,0,5120,320)):
 x,y,w,h=box
 cmd=[str(Path(exe).resolve()),'test-cut','5120','1440','-','60',*map(str,box)]
 for t in times:cmd.extend([str(t),'0.01666666667'])
 p=sp.run(cmd,check=True,capture_output=True,creationflags=sp.CREATE_NO_WINDOW)
 return dict(zip(times,np.frombuffer(p.stdout,np.uint8).reshape(len(times),h,w,4)[:,:,:,2].copy()))
def track(f,t0,t1,region,expected,label):
 x,y,w,h=region
 src=f[t0][y:y+h,x:x+w].astype('f')
 cost=[np.abs(src-f[t1][y:y+h,x+s:x+s+w]).mean() for s in range(-56,57)]
 best=int(np.argmin(cost))-56
 print(label,t0,t1,'shift',best,'expected',round(expected,2),'px, MAD',round(float(cost[56]),2),'->',round(float(min(cost)),2))
 assert abs(best-expected)<1.01 and min(cost)<.9*cost[56]
rates=[('far',266,(1930,242,112,31),2870),('near',17,(3300,43,200,90),5060),('mist',266,(1925,192,112,30),3750)]
def check(exe,speed):
 times=sorted(set(x[1]*speed+d for x in rates for d in (0,4,4*speed)))
 f=frames(exe,times)
 print('sample at matching cloud phases, 5120x1440')
 for layer,t,reg,span in rates:
  track(f,t*speed,t*speed+4,reg,span*4/300/speed*2/3,layer)
  if speed>1:track(f,t*speed,(t+4)*speed,reg,span*4/300*2/3,layer+' equal distance')
if len(sys.argv)>1:check(sys.argv[1],1)
check('Check.exe',6)
dt=1/60
times=[0,1800]+[t+k*dt for t in range(300,1801,300) for k in [-1,0,1]]
f=frames('Check.exe',times)
assert not np.array_equal(f[0],f[300]) and np.array_equal(f[0],f[1800])
for t in range(300,1801,300):
 d=[np.abs(f[t].astype('f')-f[t+k*dt]).mean() for k in [-1,1]]
 print('sky',t,'s, adjacent frame MAD',*[round(float(x),3) for x in d])
 assert max(d)<1.0
g=frames('Check.exe',[0,300,1800],(0,435,5120,220))
assert np.array_equal(g[0],g[300]) and np.array_equal(g[0],g[1800])
print('PASS rail/paddy band repeats at 300s, sky continues and repeats at 1800s')
