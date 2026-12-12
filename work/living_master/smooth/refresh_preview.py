from pathlib import Path
import subprocess
from PIL import Image

root=Path(__file__).resolve().parent
output=root.parents[2]/'outputs'
source=output/'Mizube_Smooth_7680x2160_60fps.mp4'
preview=output/'Mizube_Smooth_Preview_60fps.webp'
ffmpeg=r'ffmpeg.exe'
subprocess.run([ffmpeg,'-y','-nostdin','-loglevel','error','-ss','0.5','-threads','2','-i',str(source),
                '-vf','scale=960:270:flags=lanczos,setsar=1','-frames:v','540','-an','-c:v','libwebp_anim',
                '-q:v','75','-compression_level','2','-loop','0','-threads','2',str(preview)],check=True)
with Image.open(preview) as im:
    assert im.n_frames==540 and im.size==(960,270)
    delays=[]
    for i in range(540):
        im.seek(i)
        im.load()
        delays.append(im.info['duration'])
    assert max(delays)<=18 and abs(sum(delays)-9000)<3
    print('540 frames, frame times (ms):',sorted(set(delays)),'total:',sum(delays),'bytes:',preview.stat().st_size)
