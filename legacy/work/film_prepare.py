"""Prepare a real camera shot at the physical resolution of the target desktop."""
import argparse
import json
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("source", type=Path)
parser.add_argument("folder", type=Path)
parser.add_argument("--top", type=float, default=.5, help="position in available vertical margin")
parser.add_argument("--left", type=float, default=.5)
parser.add_argument("--start", type=float, default=0)
parser.add_argument("--duration", type=float)
args = parser.parse_args()
tools = Path(r".")
ffmpeg = str(tools / "ffmpeg.exe")
probe = str(tools / "ffprobe.exe")
def info(p):
    return json.loads(subprocess.check_output([probe,"-v","error","-show_format","-show_streams","-of","json",str(p)]))
src=info(args.source)
stream=next(s for s in src["streams"] if s["codec_type"]=="video")
w,h=stream["width"],stream["height"]
cropw=min(w, int(h*32/9))//2*2
croph=min(h, int(w*9/32))//2*2
x=round((w-cropw)*args.left/2)*2
y=round((h-croph)*args.top/2)*2
args.folder.mkdir(parents=True,exist_ok=True)
base=[ffmpeg,"-nostdin","-y","-hide_banner","-loglevel","error","-ss",str(args.start),"-i",str(args.source)]
if args.duration:base+=["-t",str(args.duration)]
vf=f"crop={cropw}:{croph}:{x}:{y},scale=7680:2160:flags=lanczos,setsar=1"
base+=["-map","0:v:0","-an","-sn","-dn"]
out=args.folder/"Pond.mp4"
subprocess.run(base+["-vf",vf,"-c:v","hevc_nvenc","-preset","p5","-tune","hq","-rc","vbr","-cq","20","-b:v","0","-pix_fmt","yuv420p","-tag:v","hvc1","-movflags","+faststart",str(out)],check=True)
encoded=info(out)
print(json.dumps({"source_size":[w,h],"crop":[cropw,croph,x,y],"size":[encoded["streams"][0]["width"],encoded["streams"][0]["height"]],"bytes":out.stat().st_size,"duration":encoded["format"]["duration"]}))
