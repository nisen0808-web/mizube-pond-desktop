from pathlib import Path
import io
import subprocess
import cv2
import numpy as np
from PIL import Image

root=Path(__file__).resolve().parent
ffmpeg=r'ffmpeg.exe'
movie=root.parents[2]/'outputs'/'Mizube_Smooth_7680x2160_60fps.mp4'
sequence=next(root.glob('frames-*'))
for i in [120,360,600]:
    seconds=i/60
    left=(int(6725*.5 + (15360+3019+240)*.5*seconds/32)+130)//2*2
    top=620; width=880; height=170
    source=np.asarray(Image.open(sequence/f'{i:04}.jpg').crop((left,top,left+width,top+height)).convert('RGB'))
    encoded=subprocess.check_output([ffmpeg,'-nostdin','-hide_banner','-loglevel','error',
        '-ss',str(seconds),'-threads','3','-i',str(movie),'-frames:v','1','-vf',f'crop={width}:{height}:{left}:{top}',
        '-f','image2pipe','-c:v','png','pipe:1'])
    actual=np.asarray(Image.open(io.BytesIO(encoded)).convert('RGB'))
    a=cv2.cvtColor(source,cv2.COLOR_RGB2GRAY).astype('float32')
    b=cv2.cvtColor(actual,cv2.COLOR_RGB2GRAY).astype('float32')
    mx=cv2.GaussianBlur(a,(11,11),1.5); my=cv2.GaussianBlur(b,(11,11),1.5)
    xx=cv2.GaussianBlur(a*a,(11,11),1.5)-mx*mx; yy=cv2.GaussianBlur(b*b,(11,11),1.5)-my*my
    xy=cv2.GaussianBlur(a*b,(11,11),1.5)-mx*my
    ssim=(((2*mx*my+6.5025)*(2*xy+58.5225))/((mx*mx+my*my+6.5025)*(xx+yy+58.5225))).mean()
    print(f'frame {i}, {seconds:.1f}s, train windows and paintwork, raw-to-encoded luma SSIM={ssim:.4f}')
    if i==360:
        Image.fromarray(np.vstack((source,actual))).save(root/'qa'/'paintwork-comparison.jpg',quality=96)
