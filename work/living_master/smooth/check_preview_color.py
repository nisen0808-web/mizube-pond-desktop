from pathlib import Path
from PIL import Image, ImageStat, ImageChops
import subprocess
root=Path(__file__).resolve().parent
out=root.parents[2]/'outputs'
ff=r"ffmpeg.exe"
def frame(file,t,filter):
    raw=subprocess.check_output([ff,'-hide_banner','-nostdin','-loglevel','error','-ss',str(t),'-threads','2','-i',str(file),'-frames:v','1','-vf',filter+',scale=320:180,format=rgb24','-f','rawvideo','pipe:1'])
    return Image.frombytes('RGB',(320,180),raw)
master=frame(out/'Mizube_Smooth_7680x2160_60fps.mp4',4,'crop=2048:1152:4800:350')
mini=frame(out/'Mizube_Train_60fps_Preview.mp4',1.5,'null')
for k,im in [('Master',master),('Preview',mini)]:
    rgb=im.split()
    print(k, 'mean |R-B|:', round(ImageStat.Stat(ImageChops.difference(rgb[0],rgb[2])).mean[0],2))
diff=ImageStat.Stat(ImageChops.difference(master,mini)).mean
print('RGB mean absolute differences compared with master:',*[round(x,2) for x in diff])
if max(diff)>6:raise ValueError('Preview colour or framing does not match master.')
