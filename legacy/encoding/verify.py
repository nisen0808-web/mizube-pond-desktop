"""Independent decode: timing, shape, no black frames, motion, cyclic edge."""
from pathlib import Path
import json
import subprocess
import sys
sys.path.insert(0,r".")
import numpy as np

folder=Path(r".")
movie=Path(sys.argv[1])
probe=subprocess.check_output([str(folder/"ffprobe.exe"),"-v","error","-show_entries",
    "stream=codec_name,codec_tag_string,width,height,r_frame_rate,nb_frames,pix_fmt,color_space,duration:format=size",
    "-of","json",str(movie)])
print(probe.decode().strip())
decoded=subprocess.check_output([str(folder/"ffmpeg.exe"),"-v","error","-hwaccel","cuda",
   "-i",str(movie),"-vf","scale=640:180:flags=area,format=gray","-f","rawvideo","pipe:1"])
frames=np.frombuffer(decoded,dtype="uint8").reshape((-1,180,640))
delta=np.abs(frames[1:].astype("int16")-frames[:-1].astype("int16"))
seam=np.abs(frames[-1].astype("int16")-frames[0].astype("int16"))
def measure(region):
    series=delta[region].mean(axis=(1,2))
    return dict(median=round(float(np.median(series)),3),p95=round(float(np.percentile(series,95)),3),
               peak=round(float(np.max(series)),3),seam=round(float(seam[region[1:]].mean()),3))
report={"frames":len(frames),"min_mean_luma":round(float(np.min(frames.mean(axis=(1,2)))),2),
        "all":measure(np.s_[:,:,:]),"water":measure(np.s_[:,136:,:]),"sky":measure(np.s_[:,:75,:320]),
        "building":measure(np.s_[:,88:113,83:158]),"water_0_vs_3s":float(np.abs(
            frames[0,136:].astype("int16")-frames[90,136:].astype("int16")).mean())}
print(json.dumps(report))
