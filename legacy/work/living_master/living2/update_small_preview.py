from pathlib import Path
import subprocess
from PIL import Image
here=Path(__file__).resolve().parent
out=here.parents[2]/'outputs'
ffmpeg=r'ffmpeg.exe'
src=out/'Mizube_Living_7680x2160_60fps.mp4'
dest=out/'Mizube_Living_Panorama_Preview.webp'
subprocess.run([ffmpeg,'-y','-nostdin','-loglevel','error','-ss','11','-threads','2','-i',str(src),
    '-vf','scale=960:270:flags=lanczos,setsar=1','-frames:v','540','-c:v','libwebp_anim','-compression_level','2',
    '-q:v','75','-loop','0','-threads','2',str(dest)],check=True)
with Image.open(dest) as f:
    assert f.size==(960,270) and f.n_frames==540 and f.info['loop']==0
    f.seek(539);f.load()
print(dest.name,dest.stat().st_size)
