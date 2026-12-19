from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from fractions import Fraction
import json
import math
from pathlib import Path
import re
import statistics
import struct
import subprocess
import tempfile

from PIL import Image, ImageChops, ImageStat


HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[2] / "outputs"
MASTER = OUTPUT / "Mizube_Smooth_7680x2160_60fps.mp4"
PREVIEW = OUTPUT / "Mizube_Train_60fps_Preview.mp4"
FFMPEG = Path(r"ffmpeg.exe")
FFPROBE = Path(r".\ffprobe.exe")
FPS = 60
PREVIEW_START = 2.5
PREVIEW_SECONDS = 6
REGION_X, REGION_Y, REGION_W, REGION_H = 3500, 674, 3200, 50


def check(condition, message):
    if not condition:
        raise ValueError(message)


def mp4_atoms(movie):
    atoms = []
    file_length = movie.stat().st_size
    with movie.open("rb") as file:
        while file.tell() < file_length:
            start = file.tell()
            length, kind = struct.unpack(">I4s", file.read(8))
            header_length = 8
            if length == 1:
                length, = struct.unpack(">Q", file.read(8))
                header_length = 16
            elif length == 0:
                length = file_length - start
            check(length >= header_length and start + length <= file_length, "Corrupt MP4 atom")
            atoms.append(kind.decode("ascii"))
            file.seek(start + length)
    return atoms


def inspect_movie(movie, codec, tag, geometry, frame_count):
    entries = ("packet=pts,dts,duration,size,flags:"
               "stream=codec_type,codec_name,codec_tag_string,profile,level,pix_fmt,width,height,"
               "avg_frame_rate,r_frame_rate,nb_frames,time_base,sample_aspect_ratio,display_aspect_ratio,"
               "color_range,color_space,color_transfer,color_primaries:"
               "format=duration,size")
    info = json.loads(subprocess.check_output([FFPROBE, "-v", "error", "-show_entries", entries,
                                               "-of", "json", movie]))
    stream, = info["streams"]
    dar = Fraction(*geometry)
    expected = ("video", codec, tag, "yuv420p", *geometry, "60/1", "60/1", str(frame_count), "1:1",
                f"{dar.numerator}:{dar.denominator}")
    actual = tuple(stream[key] for key in ("codec_type", "codec_name", "codec_tag_string", "pix_fmt",
                   "width", "height", "avg_frame_rate", "r_frame_rate", "nb_frames", "sample_aspect_ratio",
                   "display_aspect_ratio"))
    check(actual == expected, f"{movie.name} geometry, cadence, or codec: {actual}")
    atoms = mp4_atoms(movie)
    check(atoms.index("moov") < atoms.index("mdat"), "Missing faststart header")
    packets = info["packets"]
    check(len(packets) == frame_count, "Packet count differs from frame count")
    base = Fraction(stream["time_base"])
    pts = sorted(int(p["pts"]) for p in packets)
    check(all(t * base == Fraction(n, FPS) for n, t in enumerate(pts)), "Display timestamps are not uniform")
    check(all(int(p["duration"]) * base == Fraction(1, FPS) for p in packets), "Packet durations are not uniform")
    check(Fraction(info["format"]["duration"]) == Fraction(frame_count, FPS), "Unexpected duration")
    ordered = sorted(packets, key=lambda p: int(p["dts"]))
    check(all((int(b["dts"])-int(a["dts"]))*base == Fraction(1, FPS) for a,b in zip(ordered,ordered[1:])),
          "Decode timestamps are not uniform")
    sizes = [int(p["size"]) for p in ordered]
    rolling = sum(sizes[:FPS])
    high = rolling
    for idx in range(FPS, len(sizes)):
        rolling += sizes[idx] - sizes[idx-FPS]
        high = max(high, rolling)
    gops = sorted(float(int(p["pts"]) * base) for p in ordered if "K" in p["flags"])
    return {
        "file_bytes": movie.stat().st_size, "frames": frame_count, "seconds": frame_count/FPS,
        "resolution": list(geometry), "format": stream["profile"], "level_ffprobe": stream["level"],
        "format_tag": tag, "sample_format": stream["pix_fmt"], "presentation_interval": "1/60",
        "average_video_mbps": round(sum(sizes)*8/(frame_count/FPS)/1e6, 3),
        "peak_rolling_60_packets_mbps": round(high*8/1e6, 3), "faststart": True,
        "keyframe_count": len(gops), "max_gop_seconds": max(b-a for a,b in zip(gops, gops[1:]+[frame_count/FPS])),
        "colour": [stream.get(k) for k in ("color_range","color_space","color_transfer","color_primaries")],
    }


def full_decode(movie, frame_count, hardware):
    mode = ["-hwaccel", "cuda", "-hwaccel_output_format", "cuda"] if hardware else ["-threads","3"]
    args = [FFMPEG,"-nostdin","-hide_banner","-v","error","-xerror","-progress","pipe:1","-nostats",
            *mode,"-i",movie,"-map","0:v:0","-fps_mode","passthrough","-f","null","-"]
    out = subprocess.check_output(args, text=True)
    counted = re.findall(r"^frame=\s*(\d+)$", out, re.M)
    check(counted and int(counted[-1]) == frame_count and "progress=end" in out, "Full decode incomplete")
    return int(counted[-1])


def render_excerpt(source, temporary_preview, rate=FPS, duration=PREVIEW_SECONDS):
    crop = f"crop={REGION_W}:{REGION_H}:{REGION_X}:{REGION_Y},extractplanes=y"
    picture = "crop=2048:1152:4800:350,scale=1280:720:flags=lanczos,format=yuv420p,setsar=1"
    frames = round(rate * duration)
    read = [FFMPEG,"-nostdin","-y","-hide_banner","-v","error","-xerror","-threads","5",
            "-ss",str(PREVIEW_START),"-t",str(duration),"-i",source,"-map","0:v:0","-an","-filter_threads","4"]
    args = [*read,"-vf",picture,"-fps_mode","passthrough","-c:v","libx264","-threads","4","-preset","fast","-crf","17",
            "-g",str(rate * 2),"-pix_fmt","yuv420p","-color_range","tv","-colorspace","bt709","-color_primaries","bt709",
            "-color_trc","bt709","-movflags","+faststart",temporary_preview]
    subprocess.run(args, check=True)
    raw = subprocess.check_output([*read,"-vf",crop,"-fps_mode","passthrough","-c:v","rawvideo","-threads","1","-f","rawvideo","pipe:1"])
    pixels = REGION_W * REGION_H
    check(len(raw) == frames * pixels, f"Excerpt did not contain all {frames} source frames")
    roi = [Image.frombytes("L", (REGION_W,REGION_H), raw[n*pixels:(n+1)*pixels]) for n in range(frames)]
    return quantify_motion(roi, rate)


def verify_colour(source, excerpt):
    def frame(movie, when, area):
        rgb = subprocess.check_output([FFMPEG, "-v", "error", "-ss", str(when), "-threads", "4", "-i", movie,
            "-vf", area + "scale=256:144:flags=area,format=rgb24", "-frames:v", "1", "-f", "rawvideo", "-"])
        return Image.frombytes("RGB", (256,144), rgb).convert("YCbCr")
    original = frame(source, PREVIEW_START + .5, "crop=2048:1152:4800:350,")
    output = frame(excerpt, .5, "")
    reference_dev = ImageStat.Stat(original).stddev[1:]
    sample_dev = ImageStat.Stat(output).stddev[1:]
    chroma_error = ImageStat.Stat(ImageChops.difference(original,output)).mean[1:]
    check(min(reference_dev)>10 and all(a>0.85*b for a,b in zip(sample_dev,reference_dev))
          and max(chroma_error)<3,"Preview colours differ from matching master crop")
    return {"mean_abs_cbcr_vs_master":[round(x,3) for x in chroma_error], "cbcr_stddev":[round(x,2) for x in sample_dev]}


def quantify_motion(roi, rate):
    # Track the first carriage's windows across the frame. Geometry is indexed to
    # release-test/rail-data.js and rail.js at the 7680-wide output scale.
    start_source, end_source = 6725, 9744
    travel_source = 15360 + (end_source - start_source) + 240
    speed = travel_source / 2 / 32
    expected_step = speed / rate
    shifts, diffs = [], []
    radius = math.ceil(expected_step) + 5
    for n, (a, b) in enumerate(zip(roi, roi[1:])):
        origin = round(start_source / 2 + speed * (PREVIEW_START + n/rate) - REGION_X)
        candidates = []
        # A crossing pole can cover one set of windows. Use the window group
        # whose appearance best distinguishes translation from a stationary patch.
        for off in (165, 325, 490):
            local_x = origin + off
            end = local_x + 115
            check(0 <= local_x and end + radius < REGION_W, "Car-window tracking left ROI")
            patch = a.crop((local_x,0,end,REGION_H))
            match = []
            for dx in range(radius+1):
                next_patch = b.crop((local_x+dx,0,end+dx,REGION_H))
                match.append(ImageStat.Stat(ImageChops.difference(patch,next_patch)).mean[0])
            best = min(range(len(match)), key=match.__getitem__)
            candidates.append((match[0] - match[best], best, match[0]))
        _, best_dx, raw_mae = max(candidates)
        shifts.append(best_dx)
        diffs.append(raw_mae)
    duplicates = sum(d==0 for d in diffs)
    nonzero = sum(i>0 for i in shifts)
    check(duplicates == 0, "Pixel-identical train frame pair in crossing window")
    check(nonzero >= .95*len(shifts) and abs(statistics.median(shifts)-expected_step)<1.5,
          f"Unexpected train displacement distribution {dict(Counter(shifts))}")
    return {"adjacent_pairs":len(shifts),"pixel_equal_pairs":duplicates,"min_mean_luma_change":round(min(diffs),3),
            "expected_pixels_per_frame":round(expected_step,3),"measured_shift_counts":dict(sorted(Counter(shifts).items())),
            "positive_shift_pairs":nonzero}


def main():
    report = {"master": inspect_movie(MASTER,"hevc","hvc1",(7680,2160),1920)}
    with tempfile.TemporaryDirectory(dir=HERE) as tmp:
        extracted = Path(tmp) / "Mizube_Train_60fps_Preview.mp4"
        with ThreadPoolExecutor(max_workers=2) as pool:
            decoding = pool.submit(full_decode,MASTER,1920,True)
            region = render_excerpt(MASTER,extracted)
            report["native_train_motion"] = region
            report["master"]["decoded_frames"] = decoding.result()
        report["preview"] = inspect_movie(extracted,"h264","avc1",(1280,720),360)
        report["preview"]["source_start_seconds"] = PREVIEW_START
        report["preview"]["source_crop_xywh"] = [4800,350,2048,1152]
        report["preview"]["colour_match"] = verify_colour(MASTER,extracted)
        report["preview"]["decoded_frames"] = full_decode(extracted,360,False)
        if PREVIEW.exists():
            raise FileExistsError(f"Final preview already exists: {PREVIEW}")
        extracted.replace(PREVIEW)
    text = json.dumps(report,indent=2,ensure_ascii=False)
    (HERE / "verification.json").write_text(text, encoding="utf-8")
    print(text, flush=True)


if __name__ == "__main__":
    main()
