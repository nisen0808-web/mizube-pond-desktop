from pathlib import Path
from PIL import Image, ImageChops, ImageStat
import argparse
import json
import subprocess


FF = r'ffmpeg.exe'
PROBE = r'.\ffprobe.exe'
QADIR = Path(__file__).resolve().parent


def info(path):
    command = [PROBE, '-v', 'error', '-show_entries', 'stream=codec_type,codec_name,width,height,nb_frames,r_frame_rate,pix_fmt:format=duration,size', '-of', 'json', str(path)]
    return json.loads(subprocess.check_output(command))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('master', type=Path)
    parser.add_argument('preview', type=Path)
    args = parser.parse_args()
    metadata = info(args.master)
    video, = metadata['streams']
    n = int(video['nb_frames'])
    samples = sorted(set([0, 1, 2, n//4, n//4+1, n//2, n//2+1, 3*n//4, 3*n//4+1, n-3, n-2, n-1]))
    expr = '+'.join(f'eq(n\\,{x})' for x in samples)
    graph = f'[0:v]scale_cuda=1920:540:interp_algo=lanczos,split=2[v][q];[q]hwdownload,format=nv12,select={expr},format=rgb24[imgs]'
    command = [FF, '-y', '-hide_banner', '-loglevel', 'error', '-hwaccel', 'cuda', '-hwaccel_output_format', 'cuda', '-i', str(args.master), '-filter_complex', graph, '-map', '[v]', '-an', '-c:v', 'h264_nvenc', '-preset', 'p5', '-tune', 'hq', '-rc', 'vbr', '-cq', '20', '-b:v', '0', '-g', '60', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-color_range', 'tv', '-movflags', '+faststart', str(args.preview), '-map', '[imgs]', '-fps_mode', 'passthrough', '-threads', '1', '-compression_level', '1', str(QADIR/'sample_%03d.png')]
    subprocess.run(command, check=True)
    images = {frame: Image.open(QADIR/f'sample_{i:03d}.png').convert('L') for i, frame in enumerate(samples,1)}
    boxes = {'full': None, 'forewater': (115, 428, 1810, 528), 'shore_building': (100, 250, 580, 374), 'planet': (1330, 175, 1490, 245)}
    transitions = [(n-2,n-1),(n-1,0),(0,1),(1,2),(n//4,n//4+1),(n//2,n//2+1),(3*n//4,3*n//4+1),(0,n//4)]
    print('master',json.dumps(metadata))
    print('preview',json.dumps(info(args.preview)))
    for a,b in transitions:
        diff=ImageChops.difference(images[a],images[b]); print(f'{a}->{b}', {label:round(ImageStat.Stat(diff if box is None else diff.crop(box)).mean[0],4) for label,box in boxes.items()})


if __name__ == '__main__':
    main()
