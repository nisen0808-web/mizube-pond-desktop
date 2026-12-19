import numpy as np, cv2
from PIL import Image
im=np.asarray(Image.open('outputs/Mizube_Daylight_Fine_15360x4320.png'))
for x0,x1 in ((9220,9420),(9650,9700),(10000,10200),(10300,10450),(11130,11200),(11300,11314),(11780,11800),(12040,12110),(6150,6400)):
 print('\nX',x0,x1)
 a=np.median(im[1650:1730,x0:x1],axis=1).astype(int); print(' '.join(f'{j+1650}:{r}/{g}/{b}' for j,(r,g,b) in enumerate(a) if 1668<=j+1650<=1720))
