"""Check carriage detail in the finished video against its captured source frame."""
from pathlib import Path
import math
import subprocess
from PIL import Image, ImageChops, ImageStat, ImageFilter

here=Path(__file__).resolve().parent
source=next(here.glob("frames-*/0270.jpg"))
movie=here.parents[2] / "outputs/Mizube_Smooth_7680x2160_60fps.mp4"
ffmpeg=r"ffmpeg.exe"
x,y,w,h=4992,610,704,186
raw=subprocess.check_output([ffmpeg,"-nostdin","-v","error","-ss","4.5","-threads","3","-i",str(movie),"-frames:v","1",
  "-vf",f"crop={w}:{h}:{x}:{y},format=rgb24","-f","rawvideo","pipe:1"])
assert len(raw)==w*h*3
a=Image.open(source).crop((x,y,x+w,y+h)).convert("L")
b=Image.frombytes("RGB",(w,h),raw).convert("L")
diff=ImageStat.Stat(ImageChops.difference(a,b))
def edges(im):
    return ImageStat.Stat(im.filter(ImageFilter.FIND_EDGES).crop((2,2,w-2,h-2))).mean[0]
print(f"Train window crop at t=4.5s: luma PSNR {20*math.log10(255/diff.rms[0]):.2f} dB; absolute luma difference {diff.mean[0]:.2f}/255; source and encoded edge energy {edges(a):.2f} / {edges(b):.2f}.")
