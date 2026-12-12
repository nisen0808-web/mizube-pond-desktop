from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import re
import subprocess
from PIL import Image, ImageChops, ImageStat

base = Path(__file__).resolve().parent
outputs = base.parents[2] / "outputs"
movie = outputs / "Mizube_Autoplay_7680x2160.mp4"
preview = outputs / "Mizube_Autoplay_Preview.webp"
ffmpeg = r"ffmpeg.exe"
ffprobe = r".\ffprobe.exe"

meta = json.loads(subprocess.check_output([ffprobe, "-v", "error", "-show_streams", "-show_format", "-of", "json", str(movie)]))
stream, = meta["streams"]
assert (stream["codec_type"], stream["codec_name"], stream["codec_tag_string"], stream["width"], stream["height"],
        stream["avg_frame_rate"], stream["nb_frames"], stream["sample_aspect_ratio"], stream["display_aspect_ratio"],
        round(float(meta["format"]["duration"]), 3)) == ("video", "hevc", "hvc1", 7680, 2160, "24/1", "768", "1:1", "32:9", 32.0)
print("Single silent HEVC stream, verified geometry, duration, rate and frame count", flush=True)

def decode():
    result = subprocess.check_output([ffmpeg, "-nostdin", "-hide_banner", "-v", "error", "-xerror", "-progress", "pipe:1",
        "-nostats", "-hwaccel", "cuda", "-hwaccel_output_format", "cuda", "-i", str(movie), "-map", "0:v:0", "-f", "null", "-"], text=True)
    counts = re.findall(r"^frame=\s*(\d+)$", result, re.M)
    assert counts and counts[-1] == "768"
    print("Successfully decoded all 768 frames of the delivered stream", flush=True)

def make_preview():
    subprocess.run([ffmpeg, "-nostdin", "-y", "-hide_banner", "-v", "error", "-threads", "3", "-ss", "0.5", "-i", str(movie),
        "-t", "9", "-an", "-vf", "fps=12,scale=960:270:flags=lanczos,setsar=1", "-c:v", "libwebp_anim",
        "-q:v", "78", "-compression_level", "3", "-loop", "0", "-threads", "3", str(preview)], check=True)
    with Image.open(preview) as im:
        assert im.size == (960, 270) and im.n_frames == 108
        im.seek(107); im.load()
    print("Encoded/checked animated WebP preview: 960x270, 108 frames, 9s,", preview.stat().st_size, "bytes", flush=True)

with ThreadPoolExecutor(max_workers=2) as jobs:
    work = [jobs.submit(fn) for fn in [decode, make_preview]]
    for f in work: f.result()

def lumas(start, count):
    width, height = 960, 270
    raw = subprocess.check_output([ffmpeg, "-nostdin", "-hide_banner", "-v", "error", "-ss", str(start), "-threads", "3",
        "-i", str(movie), "-frames:v", str(count), "-vf", "scale=960:270:flags=area,format=gray", "-f", "rawvideo", "pipe:1"])
    n = width * height
    assert len(raw) == n * count
    return [Image.frombytes("L", (width, height), raw[i*n:(i+1)*n]) for i in range(count)]

head, tail = lumas(0, 5), lumas(31.75, 6)
def diff(a,b): return round(ImageStat.Stat(ImageChops.difference(a,b)).mean[0], 3)
near = [diff(a,b) for seq in [head,tail] for a,b in zip(seq,seq[1:])]
print("Luma MAE at seam", diff(tail[-1], head[0]), "nearby adjacent transitions", near, "first/last avg luma", [round(ImageStat.Stat(im).mean[0],2) for im in [head[0],tail[-1]]], flush=True)
