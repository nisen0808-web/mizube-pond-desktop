r"""Render full-speed family and meadow shots using an unmodified Mizube.exe.

After Build.cmd, run python film28.py "C:\path\to\ffmpeg.exe".
Use --sample 0.25 for a short framing test under qa. Only export and
verification use FFmpeg. The desktop itself does not invoke this script.
"""
from pathlib import Path
import argparse
import hashlib
import os
import shutil
import subprocess as sp
import tempfile
import time

ROOT = Path(__file__).resolve().parent
QA = ROOT / "qa" / "reel28"
W, H = 1280, 720
FPS, TIMEBASE = 120, 60000
FILENAME = "Mizube_2.8_Preview_120fps.mp4"
# Native scene coordinates, given as (centre x, centre y, width).
# Shot name, first second, exclusive end, test time, opening and final view.
SHOTS = [
    ("home",   .5,  9.8,  5.1, (6782, 536, 1300), (6675, 612, 842)),
    ("upstairs", 24, 33.8, 28.5, (6661, 495, 482), None),
    ("downstairs", 40, 48.1, 44.2, (6732, 744, 320), None),
    ("first", 61, 77.8, 72.1, (1480, 1530, 1200), None),
    ("second", 205, 221, 213.7, (1480, 1530, 1200), None),
    ("third", 377, 402, 389.5, (1480, 1530, 1200), None),
]


def run(command, folder, **kwargs):
    return sp.run([str(x) for x in command], cwd=folder, check=True,
                  creationflags=sp.CREATE_NO_WINDOW, **kwargs)


def checksum(file):
    with file.open('rb') as stream:
        digest = hashlib.sha256()
        for chunk in iter(lambda: stream.read(1048576), b''):
            digest.update(chunk)
        return digest.hexdigest()


def render(ffmpeg, folder, sample):
    rows, shots = [], []
    for name, start, end, mark, first, final in SHOTS:
        base = round(start*FPS)
        total = round(end*FPS)-base
        count = min(total, round(sample*FPS)) if sample else total
        if count < 1:
            raise ValueError("Invalid duration for "+name)
        offset = max(0, min(total-count, round(mark*FPS)-base-count//2))
        rows.append('\t'.join(map(str, [name, base, total, offset, count,
                                         *first, *(final or first)])))
        shots.append((name, count))
    (folder/'shots.tsv').write_text('\n'.join(rows), encoding='ascii')
    command = sp.list2cmdline(list(map(str, [
        '-hide_banner', '-nostdin', '-v', 'error', '-xerror', '-y',
        '-f', 'rawvideo', '-pix_fmt', 'bgra', '-s', f'{W}x{H}',
        '-framerate', FPS, '-i', 'pipe:0', '-an', '-filter_threads', 3,
        '-vf', 'scale=iw:ih:out_color_matrix=bt709:out_range=tv,format=yuv420p,setsar=1',
        '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709',
        '-c:v', 'libx264', '-preset', 'veryfast', '-crf', 15, '-threads', 8,
        '-g', 4*FPS, '-x264-params', 'no-fast-pskip=1', '-fps_mode', 'passthrough',
        '-video_track_timescale', TIMEBASE, '-movflags', '+faststart', FILENAME,
    ])))
    try:
        helper = run([folder/'FamilyFilm.exe', ffmpeg, command, 'shots.tsv', W, H, FPS],
                     folder, stdout=sp.PIPE, stderr=sp.STDOUT)
    except sp.CalledProcessError as error:
        print(error.stdout.decode(errors='replace'), flush=True)
        raise
    print(helper.stdout.decode(errors='replace').strip(), flush=True)
    return folder/FILENAME, shots


def verify(ffmpeg, movie, shots):
    result = run([ffmpeg, '-v', 'error', '-xerror', '-nostdin', '-i', movie,
                  '-map', '0:v:0', '-fps_mode', 'passthrough', '-enc_time_base',
                  f'1:{TIMEBASE}', '-f', 'framehash', '-hash', 'crc32', 'pipe:1'],
                 movie.parent, stdout=sp.PIPE)
    rows = result.stdout.decode('ascii').splitlines()
    if f'#dimensions 0: {W}x{H}' not in rows or f'#tb 0: 1/{TIMEBASE}' not in rows:
        raise RuntimeError('Unexpected geometry or time base '+str(rows[:8]))
    crc = []
    ticks = TIMEBASE//FPS
    for row in rows:
        if not row or row.startswith('#'):
            continue
        stream, dts, pts, dur, size, code = map(str.strip, row.split(','))
        if int(pts) != len(crc)*ticks or int(dur) != ticks or int(size) != W*H*3//2:
            raise RuntimeError('Frame mismatch '+row)
        crc.append(code)
    if len(crc) != sum(n for _, n in shots):
        raise RuntimeError('Unexpected frame count '+str(len(crc)))
    offset = 0
    for name, count in shots:
        part = crc[offset:offset+count]
        print(name, count, 'frames / adjacent identical pairs',
              sum(a == b for a, b in zip(part, part[1:])), flush=True)
        offset += count
    print('Decoded', len(crc), 'frames, continuous timestamps,', FPS, 'fps,',
          len(crc)/FPS, 'seconds,', movie.stat().st_size, 'bytes')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('ffmpeg', type=Path)
    parser.add_argument('--exe', type=Path, default=ROOT/'Mizube.exe')
    parser.add_argument('--sample', type=float, default=0)
    parser.add_argument('--out', type=Path)
    args = parser.parse_args()
    ffmpeg = args.ffmpeg.resolve(strict=True)
    exe = args.exe.resolve(strict=True)
    csc = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    begin = time.monotonic()
    original = checksum(exe)
    print(exe.name, 'SHA256', original, flush=True)
    QA.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=QA) as tmp:
        folder = Path(tmp)
        copied = folder/'Mizube.exe'
        shutil.copyfile(exe, copied)
        run([csc, '/nologo', '/unsafe', '/platform:x64', '/optimize+',
             '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
             '/r:Mizube.exe', '/out:FamilyFilm.exe', ROOT/'qa'/'FamilyFilm.cs'], folder)
        movie, shots = render(ffmpeg, folder, args.sample)
        verify(ffmpeg, movie, shots)
        if checksum(copied) != original or checksum(exe) != original:
            raise RuntimeError('The program changed while recording')
        out = args.out or (QA/'sample.mp4' if args.sample else ROOT.parent/'outputs'/FILENAME)
        if out.suffix.lower() != '.mp4':
            raise ValueError('Output must be an mp4')
        out.parent.mkdir(parents=True, exist_ok=True)
        movie.replace(out)
    print('Saved', out, 'total %.1f seconds' % (time.monotonic()-begin))


if __name__ == '__main__':
    main()
