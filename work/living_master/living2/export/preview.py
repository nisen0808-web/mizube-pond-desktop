"""Four synchronized full panorama + two detail triptychs (native video frames)."""
import concurrent.futures
import json
from pathlib import Path
import subprocess
import sys

HERE=Path(__file__).resolve().parent
OUT=HERE.parents[3]/"outputs"
SRC=OUT/"Mizube_Living_7680x2160_60fps.mp4"
FINAL=OUT/"Mizube_Living_Preview.mp4"
FF=r"ffmpeg.exe"
FP=r".\ffprobe.exe"
SCENES=[
    # start, (source x,y,width,height), (source x,y,width,height)
    (.5, (1384,1524,736,414), (1440,20,704,396)),
    (4.5, (2386,1870,480,270), (5450,1710,512,288)),
    (6.6, (215,1138,704,396), (2790,0,704,396)),
    (14.0,(5080,325,1200,675), (5220,980,1248,702)),
]
def section(num,job):
    start,left,right=job
    path=HERE/f"chapter-{num}.mp4"
    def zoom(label, rect):
        x,y,w,h=rect
        return f"[{label}]crop=w={w}:h={h}:x={x}:y={y}:exact=1,scale=960:540:flags=lanczos,setsar=1[{label}out]"
    vf=";".join(["[0:v]format=yuv420p,split=3[wide][l][r]","[wide]scale=1920:540:flags=lanczos,setsar=1[top]",
                 zoom("l",left),zoom("r",right),"[lout][rout]hstack=inputs=2[bottom]","[top][bottom]vstack=inputs=2,format=yuv420p[video]"])
    args=[FF,"-y","-nostdin","-v","error","-ss",str(start),"-threads","3","-i",str(SRC),
       "-filter_complex_threads","3","-filter_complex",vf,"-map","[video]","-frames:v","360","-an","-c:v","libx264",
       "-preset","fast","-threads","5","-profile:v","high","-b:v","8500k","-maxrate","9600k","-bufsize","3700k","-g","120","-keyint_min","120","-sc_threshold","0","-bf","3",
       "-colorspace","bt709","-color_range","tv","-color_primaries","bt709","-color_trc","bt709",
       "-bsf:v","h264_metadata=colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1:video_full_range_flag=0","-passlogfile",str(HERE/f'stats-{num}')]
    if '--reuse-pass' not in sys.argv:subprocess.run(args+["-pass","1","-f","null","-"],check=True)
    subprocess.run(args+["-pass","2","-video_track_timescale","15360",str(path)],check=True)
    return path
def make():
    if not SRC.exists():raise FileNotFoundError(SRC)
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        fs=list(pool.map(section,range(len(SCENES)),SCENES))
    table=HERE/"preview-chapters.txt"
    table.write_text("".join(f"file '{f.name}'\n" for f in fs),encoding="ascii")
    tmp=HERE/"preview.working.mp4"
    subprocess.run([FF,"-y","-nostdin","-v","error","-f","concat","-safe","1","-i",str(table),"-c:v","copy","-tag:v","avc1","-movflags","+faststart",str(tmp)],check=True)
    meta=json.loads(subprocess.check_output([FP,"-v","error","-show_streams","-of","json",str(tmp)]))["streams"]
    s,=meta
    assert (s["width"],s["height"],s["codec_name"],s["nb_frames"],s["avg_frame_rate"],s["pix_fmt"],float(s["duration"]))==(1920,1080,"h264","1440","60/1","yuv420p",24.)
    tmp.replace(FINAL)
    print("Preview finalized",FINAL,FINAL.stat().st_size,flush=True)
if __name__=="__main__":
    make()
