r"""Render 120 Hz close-ups using an unchanged copy of the Windows release.

Run Build.cmd first, then python compare27.py "C:\path\to\ffmpeg.exe".
For a short camera check use --sample 0.25. A small .NET helper calls Draw
on the shipping renderer offscreen. Only the D3D viewport origin and virtual
canvas dimensions change. Each shot plays at real speed, with waiting time
between shots omitted. A quiet label identifies each scene, then fades.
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
QA = ROOT / 'qa' / 'reel27'
FPS = 120
W, H = 1280, 720
# Name, first second, duration, panorama width, center in scene, crop, sample time, label.
SHOTS = [
    ('yawn', 64, 14, 12288, 3050, 3210, 1280, 72, '兔兔|打个大哈欠'),
    ('headshake', 208, 12.8, 12288, 3050, 3210, 1280, 213.7, '兔兔|摇摇头'),
    ('standing', 381, 21, 8704, 3050, 3050, 1280, 391.6, '兔兔|起身抖毛'),
    ('waterline', 146, 6, 30720, 5470, 4140, 864, 149.7, '小龟|爬上岸'),
    ('meadow', 47, 8.5, 30720, 4510, 3740, 768, 51, '小龟|草地上转身'),
    ('swim-back', 96, 7, 30720, 5524, 4160, 896, 99.4, '小龟|回到水里'),
    ('typing', .5, 7.5, 30720, 12994, 997, 560, 2.5, '二楼|窗边打字'),
]

HELPER = r"""
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
unsafe class Camera {
    delegate void SetViewport(IntPtr ctx,int n,float* p);
    static FieldInfo Get(string name) {
        var f=typeof(Renderer).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
        if(f==null)throw new MissingFieldException(name);
        return f;
    }
    static void Label(string caption) {
        var txt=caption.Split('|');
        using(var b=new Bitmap(320,60,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(b))
        using(var a=new Font("Microsoft YaHei UI",21,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var t=new Font("Microsoft YaHei UI",24,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var bg=new SolidBrush(Color.FromArgb(192,13,40,38)))
        using(var small=new SolidBrush(Color.FromArgb(246,224,158)))
        using(var paper=new SolidBrush(Color.FromArgb(255,254,243)))
        using(var pen=new Pen(Color.FromArgb(119,250,255,237),1.3f))
        using(var path=new GraphicsPath()) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            var fmt=StringFormat.GenericTypographic;
            float divider=34+g.MeasureString(txt[0],a,300,fmt).Width;
            float right=divider+36+g.MeasureString(txt[1],t,300,fmt).Width;
            const int dia=17;
            path.AddArc(1,1,dia,dia,180,90);
            path.AddArc(right-dia,1,dia,dia,270,90);
            path.AddArc(right-dia,56-dia,dia,dia,0,90);
            path.AddArc(1,56-dia,dia,dia,90,90);
            path.CloseFigure();g.FillPath(bg,path);
            g.DrawString(txt[0],a,small,19,13,fmt);
            g.DrawLine(pen,divider,17,divider,41);
            g.DrawString(txt[1],t,paper,divider+16,11,fmt);
            b.Save("caption.png",ImageFormat.Png);
        }
    }
    [STAThread] public static int Main(string[] a) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        FieldInfo wi=Get("width"),hi=Get("height");
        using(var r=new Renderer(IntPtr.Zero,1280,720)) {
            var ctx=(IntPtr)Get("context").GetValue(r);
            var ptr=Marshal.ReadIntPtr(Marshal.ReadIntPtr(ctx),44*IntPtr.Size);
            var viewport=(SetViewport)Marshal.GetDelegateForFunctionPointer(ptr,typeof(SetViewport));
            float* v=stackalloc float[6];
            Console.WriteLine("D3D11 software={0} version={1}",r.Software,typeof(Renderer).Assembly.GetName().Version);
            foreach(var s in File.ReadAllLines(a[1],Encoding.UTF8)) {
                var f=s.Split('\t');
                int w=int.Parse(f[1]), h=int.Parse(f[2]), sw=int.Parse(f[3]), sh=sw*9/32;
                double start=double.Parse(f[6]);
                int frames=int.Parse(f[7]),fps=int.Parse(f[8]);
                Label(f[9]);
                r.Resize(w,h);
                v[0]=-int.Parse(f[4]);v[1]=-int.Parse(f[5]);
                v[2]=sw; v[3]=sh; v[4]=0; v[5]=1;
                viewport(ctx,1,v);
                var data=new byte[w*h*4];
                var watch=Stopwatch.StartNew();
                var info=new ProcessStartInfo(a[0],f[10]) {
                    UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true
                };
                using(var proc=Process.Start(info)) {
                    if(proc==null)throw new Exception("Encoder initialization failed");
                    using(var output=proc.StandardInput.BaseStream) {
                        for(int k=0;k<frames;k++){
                            // Compute exactly the same projection/texture LOD as the
                            // full virtual frame. Read back only the cropped target.
                            wi.SetValue(r,sw); hi.SetValue(r,sh);
                            r.Draw(start+(double)k/fps,false);
                            wi.SetValue(r,w); hi.SetValue(r,h);
                            r.Capture(data);
                            output.Write(data,0,data.Length);
                        }
                    }
                    proc.WaitForExit();
                    if(proc.ExitCode!=0)throw new Exception("Encoder failed: "+proc.ExitCode);
                }
                Console.WriteLine("{0}: t={1:F3}, {2} frames, {3:F2}s",f[0],start,frames,watch.Elapsed.TotalSeconds);
            }
        }
        return 0;
    }
}
"""


def run(command, folder, **kwargs):
    return sp.run([str(x) for x in command], cwd=folder, check=True,
                  creationflags=sp.CREATE_NO_WINDOW, **kwargs)


def compile_helper(folder, exe):
    csc = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    shutil.copyfile(exe, folder/exe.name)
    (folder/'Camera.cs').write_text(HELPER, encoding='utf-8-sig')
    run([csc, '/nologo', '/unsafe', '/platform:x64', '/optimize+',
         '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
         '/r:'+exe.name, '/out:Camera.exe', 'Camera.cs'], folder)


def encoder(name, w, h, frames):
    graph = (
        f'[0:v]scale={W}:{H}:flags=lanczos,format=bgra,setsar=1[art];'
        '[1:v]format=rgba,fade=t=out:st=1.65:d=0.55:alpha=1[title];'
        '[art][title]overlay=34:30:format=rgb:shortest=1,'
        'scale=iw:ih:out_color_matrix=bt709:out_range=tv,format=yuv420p[v]'
    )
    return sp.list2cmdline(list(map(str, [
        '-nostdin', '-v', 'error', '-xerror', '-y', '-filter_complex_threads', 3,
        '-f', 'rawvideo', '-pix_fmt', 'bgra', '-s', f'{w}x{h}', '-framerate', FPS,
        '-i', 'pipe:0', '-loop', 1, '-framerate', FPS, '-i', 'caption.png',
        '-filter_complex', graph, '-map', '[v]', '-an', '-frames:v', frames,
        '-fps_mode', 'passthrough', '-c:v', 'libx264', '-preset', 'veryfast',
        '-threads', 8, '-crf', 15, '-g', 4*FPS, '-x264-params', 'no-fast-pskip=1',
        '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709',
        '-video_track_timescale', 60000, name+'.mp4',
    ])))


def render(ffmpeg, folder, sample):
    shots, plan = [], []
    for name, start, length, sw, cx, cy, w, mark, caption in SHOTS:
        h=w*9//16
        x=round(cx*sw/15360-w/2)
        y=round(cy*sw/15360-h/2)
        if x<0 or y<0 or x+w>sw or y+h>sw*9//32 or sw>32767:
            raise ValueError('Invalid shot framing '+name)
        if sample:
            end=start+length
            length=min(sample,length)
            start=min(end-length,max(start,mark-length/2))
        n=round(length*FPS)
        if n<=0: raise ValueError('Sample is shorter than one frame')
        plan.append('\t'.join(map(str,[name,w,h,sw,x,y,start,n,FPS,caption,encoder(name,w,h,n)])))
        shots.append((name,n))
    (folder/'plan.tsv').write_text('\n'.join(plan), encoding='utf-8-sig')
    try:
        job=run([folder/'Camera.exe', ffmpeg, 'plan.tsv'],folder,
                stdout=sp.PIPE,stderr=sp.STDOUT)
    except sp.CalledProcessError as ex:
        print(ex.stdout.decode(errors='replace'),flush=True)
        raise
    print(job.stdout.decode(errors='replace'),flush=True)
    index=''.join(f"file '{name}.mp4'\n" for name,_ in shots)
    (folder/'shots.txt').write_text(index,encoding='ascii')
    path=folder/'Mizube_2.7_Preview_120fps.mp4'
    run([ffmpeg,'-v','error','-xerror','-nostdin','-y','-f','concat','-safe','0',
         '-i','shots.txt','-map','0:v:0','-c:v','copy','-metadata',
         'title=水边的电车 · 兔兔的午睡','-video_track_timescale','60000',
         '-movflags','+faststart',path],folder)
    return path,shots


def verify(ffmpeg, path, shots):
    result=run([ffmpeg,'-v','error','-xerror','-nostdin','-i',path,
        '-map','0:v:0','-fps_mode','passthrough','-f','framehash','-hash','crc32',
        'pipe:1'],path.parent,stdout=sp.PIPE)
    rows=result.stdout.decode('ascii').splitlines()
    if f'#dimensions 0: {W}x{H}' not in rows or f'#tb 0: 1/{FPS}' not in rows:
        raise RuntimeError('Video geometry or time base mismatch '+str(rows[:8]))
    crc=[]
    for row in rows:
        if not row or row.startswith('#'): continue
        stream,dts,pts,dur,size,code=map(str.strip,row.split(','))
        if int(pts)!=len(crc) or int(dur)!=1 or int(size)!=W*H*3//2:
            raise RuntimeError('Frame mismatch '+row)
        crc.append(code)
    if len(crc)!=sum(n for name,n in shots):
        raise RuntimeError('Unexpected frame count '+str(len(crc)))
    offset=0
    for name,n in shots:
        part=crc[offset:offset+n]
        print(name, n, 'frames / adjacent identical pairs',
              sum(a==b for a,b in zip(part,part[1:])),flush=True)
        offset+=n
    print('Decoded',len(crc),'frames, continuous timestamps,',FPS,'fps,',path.stat().st_size,'bytes')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('ffmpeg',type=Path)
    parser.add_argument('--exe',type=Path,default=ROOT/'Mizube.exe')
    parser.add_argument('--sample',type=float,default=0)
    parser.add_argument('--out',type=Path)
    args=parser.parse_args()
    ffmpeg=args.ffmpeg.resolve(strict=True)
    exe=args.exe.resolve(strict=True)
    start=time.monotonic()
    checksum=hashlib.sha256(exe.read_bytes()).hexdigest()
    print(exe.name,'SHA256',checksum,flush=True)
    QA.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=QA) as tmp:
        folder=Path(tmp)
        compile_helper(folder,exe)
        path,shots=render(ffmpeg,folder,args.sample)
        verify(ffmpeg,path,shots)
        for copy in (exe,folder/exe.name):
            if hashlib.sha256(copy.read_bytes()).hexdigest()!=checksum:
                raise RuntimeError('The program changed while recording')
        out=args.out or (QA/'sample.mp4' if args.sample else ROOT.parent/'outputs'/path.name)
        out.parent.mkdir(parents=True,exist_ok=True)
        path.replace(out)
    print('Saved',out,'total %.1f seconds'%(time.monotonic()-start))


if __name__=='__main__':
    main()

