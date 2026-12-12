import numpy as np,cv2
from PIL import Image
from scipy.interpolate import PchipInterpolator
im=np.asarray(Image.open('outputs/Mizube_Daylight_Fine_15360x4320.png')); xa=[9690,9780,9900,10000,10400,10560,10590,10610,10630,10650,10670,10690,10720,10750,10770,10790,10810,10830,10850,10920,10940,10960,10980,11000,11020,11040,11060,11080,11125,11250]; ya=[1686,1679,1677,1678,1675,1674,1674,1671,1665,1658,1653,1651,1649,1651,1655,1661,1671,1680,1686,1685,1684,1683,1678,1674,1671,1671,1672,1674,1674,1675];p=PchipInterpolator(xa,ya); print('x, predicted, detected')
a=im.astype('float32',copy=False) if False else im[1625:1710,9600:11400].astype('float32'); gray=a.mean(2); green=a[:,:,1]-a[:,:,0];blue=a[:,:,2];score=(gray-np.roll(gray,-6,0))*.8+np.maximum(0,np.roll(green, -(-4),0))*0.4+np.maximum(0,np.roll(blue, -1,0)-np.roll(blue,5,0))*.4
for x in range(9690,11210,10):
 y=round(float(p(x))); xx=x-9600; k=y-1625; val=np.median(score[k-4:k+5,xx-3:xx+4],1);k2=k-4+np.argmax(val); print(f'{x}:{k2+1625}({val.max():.0f})',end='  ')
 if x%100==0: print()
