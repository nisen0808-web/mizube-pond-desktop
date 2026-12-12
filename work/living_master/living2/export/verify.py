from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from fractions import Fraction
import json, statistics, struct, subprocess, sys
from pathlib import Path
from PIL import Image, ImageChops, ImageStat
from preview import HERE, OUT, FF, FP, SCENES

def run(args):
    return subprocess.check_output([str(x) for x in args])

def atoms(file):
    kinds=[]
    with file.open('rb') as f:
        size=file.stat().st_size
        while f.tell()<size:
            start=f.tell();n,tag=struct.unpack('>I4s',f.read(8))
            if n==1:n,=struct.unpack('>Q',f.read(8))
            if n==0:n=size-start
            assert n>=8 and start+n<=size
            kinds.append(tag);f.seek(start+n)
    return kinds

def structure(file, fps, seconds, geometry, codec):
    cmd=[FP,'-v','error','-show_entries','stream=codec_type,codec_name,codec_tag_string,pix_fmt,width,height,avg_frame_rate,r_frame_rate,sample_aspect_ratio,display_aspect_ratio,nb_frames,time_base,color_range,color_space,color_transfer,color_primaries:format=duration:packet=pts,dts,duration,size,flags','-of','json',file]
    meta=json.loads(run(cmd));s,=meta['streams'];pf=meta['packets'];n=fps*seconds
    assert (s['codec_type'],s['codec_name'],s['codec_tag_string'],s['pix_fmt'],s['width'],s['height'],s['avg_frame_rate'],s['r_frame_rate'],s['nb_frames'],s['sample_aspect_ratio'])==('video',codec,{'hevc':'hvc1','h264':'avc1'}[codec],'yuv420p',*geometry,f'{fps}/1',f'{fps}/1',str(n),'1:1')
    assert s['display_aspect_ratio']==str(Fraction(*geometry)).replace('/',':') and Fraction(meta['format']['duration'])==seconds
    assert (s['color_range'],s['color_space'],s['color_transfer'],s['color_primaries'])==('tv','bt709','bt709','bt709')
    tb=Fraction(s['time_base']);dt=Fraction(1,fps);ticks=int(dt/tb)
    assert ticks*tb==dt and len(pf)==n
    pts=sorted(int(p['pts']) for p in pf);dts=sorted(int(p['dts']) for p in pf)
    assert pts==list(range(0,n*ticks,ticks))
    assert all(b-a==ticks for a,b in zip(dts,dts[1:])) and all(int(p['duration'])==ticks for p in pf)
    sizes=[int(p['size']) for p in sorted(pf,key=lambda p:int(p['dts']))]
    peak=max(sum(sizes[i:i+fps]) for i in range(n-fps+1))*8/1e6
    gop=sorted(int(p['pts'])*tb for p in pf if 'K' in p['flags'])
    assert atoms(file).index(b'moov')<atoms(file).index(b'mdat')
    return dict(frames=n,rate=fps,duration=seconds,geometry=geometry,pixel='yuv420p',tag=s['codec_tag_string'],
        colour='BT.709 limited',faststart=True,max_gop_seconds=float(max(b-a for a,b in zip(gop,gop[1:]+[seconds]))),
        average_mbps=round(sum(sizes)*8/seconds/1e6,3),peak_1s_mbps=round(peak,3),size=file.stat().st_size)

def decode(file,fps,seconds,tag):
    # Real hardware decode, full stream. Store small luma thumbnails for frame-to-frame integrity.
    sink=HERE/f'{tag}-384p-luma.raw'
    gpu=tag!='preview'
    hw=['-hwaccel','cuda','-hwaccel_output_format','cuda'] if gpu else ['-threads','3','-filter_threads','2']
    vf='scale_cuda=w=384:h=108:format=nv12,hwdownload,format=nv12,extractplanes=y' if gpu else 'scale=384:108:flags=area,format=yuv420p,extractplanes=y'
    args=[FF,'-v','error','-xerror','-nostdin',*hw,'-i',file,
        '-vf',vf,'-an','-fps_mode','passthrough','-pix_fmt','gray','-f','rawvideo','pipe:1']
    n=0; first=last=None; latest=[]; duplicates=[]; motion=[]
    with sink.open('wb') as cache, subprocess.Popen([str(a) for a in args],stdout=subprocess.PIPE) as proc:
        while True:
            buf=proc.stdout.read(384*108)
            if not buf:break
            assert len(buf)==384*108
            cache.write(buf)
            im=Image.frombytes('L',(384,108),buf)
            if last is not None:
                v=ImageStat.Stat(ImageChops.difference(im,last)).mean[0]
                if not v:duplicates.append(n)
                if 12<=n/fps<22:motion.append(v)
                if n<=5 or n>=fps*seconds-5:latest.append(v)
            else:first=im
            n+=1;last=im
        assert proc.wait()==0
    assert n==fps*seconds
    if seconds==32:assert min(motion)>0
    return dict(decoded=n,duplicate_lowres_frames=len(duplicates),duplicate_frames=duplicates[:14],
      seam_luma_mae=round(ImageStat.Stat(ImageChops.difference(first,last)).mean[0],4),
      adjacent_near_seam=[round(x,4)for x in latest])

def matches():
    a=HERE/'120-384p-luma.raw';b=HERE/'60-384p-luma.raw';n=384*108;v=[]
    with a.open('rb') as full,b.open('rb') as half:
        while (small:=half.read(n)):
            even=full.read(n);full.read(n)
            v.append(ImageStat.Stat(ImageChops.difference(Image.frombytes('L',(384,108),even),Image.frombytes('L',(384,108),small))).mean[0])
        assert not full.read(1)
    assert len(v)==1920 and statistics.median(v)<3 and max(v)<7
    return {'pairs':len(v),'mean_luma_error':round(statistics.mean(v),3),'max_luma_error':round(max(v),3)}

def passage(file,fps):
    start=15;x0=4000;y0=655;w=1400;h=82
    data=run([FF,'-v','error','-nostdin','-ss',str(start),'-threads','3','-i',file,'-frames:v',str(fps),
        '-vf',f'crop={w}:{h}:{x0}:{y0},extractplanes=y','-fps_mode','passthrough','-f','rawvideo','pipe:1'])
    count=Counter();minimum=99
    for i in range(fps-1):
        now=start+i/fps;x=round((-3760+756*now+2.6*now*now)/2)+230-x0
        a=Image.frombytes('L',(w,h),data[i*w*h:(i+1)*w*h]).crop((x,12,x+220,65))
        b=Image.frombytes('L',(w,h),data[(i+1)*w*h:(i+2)*w*h])
        err=[ImageStat.Stat(ImageChops.difference(a,b.crop((x+d,12,x+220+d,65)))).mean[0] for d in range(13)]
        minimum=min(minimum,err[0]);count[min(range(len(err)),key=err.__getitem__)]+=1
    assert count[0]<fps*.02 and minimum>0
    return {'pairs':fps-1,'best_shifts_px':dict(count),'min_luma_change':round(minimum,2)}

def rgb(file,t,vf,w,h):
    data=run([FF,'-v','error','-ss',str(t),'-threads','3','-i',file,'-frames:v','1','-vf',vf+f',scale={w}:{h}:flags=area,format=rgb24','-f','rawvideo','pipe:1'])
    return Image.frombytes('RGB',(w,h),data)

def check_preview(master,file):
    rows=[];thumbs=[]
    for i,(start,left,right) in enumerate(SCENES):
        t=start+2;clip=rgb(file,i*6+2,'null',480,270)
        target=Image.new('RGB',(480,270));target.paste(rgb(master,t,'null',480,135),(0,0))
        for j,rect in enumerate([left,right]):
            x,y,w,h=rect;target.paste(rgb(master,t,f'crop={w}:{h}:{x}:{y}:exact=1',240,135),(j*240,135))
        diff=ImageStat.Stat(ImageChops.difference(target,clip)).mean
        assert max(diff)<7,(i,diff)
        rows.append([round(x,2)for x in diff]);thumbs.append(clip)
    sheet=Image.new('RGB',(960,540))
    for i,im in enumerate(thumbs):sheet.paste(im,(i%2*480,i//2*270))
    sheet.save(HERE/'final-chapters.jpg',quality=94)
    return rows

def verify_masters():
    result={}
    for rate in (120,60):
        p=OUT/f'Mizube_Living_7680x2160_{rate}fps.mp4'
        r=structure(p,rate,32,(7680,2160),'hevc');r.update(decode(p,rate,32,str(rate)));r['train_motion']=passage(p,rate)
        result[str(rate)]=r;print(rate,r,flush=True)
    result['sametime_even_frames']=matches();print('Same time:',result['sametime_even_frames'],flush=True)
    (HERE/'master-verification.json').write_text(json.dumps(result,indent=2),encoding='utf-8')

def verify_preview():
    p=OUT/'Mizube_Living_Preview.mp4'
    r=structure(p,60,24,(1920,1080),'h264');r.update(decode(p,60,24,'preview'))
    r['chapter_rgb_mean_errors']=check_preview(OUT/'Mizube_Living_7680x2160_60fps.mp4',p)
    (HERE/'preview-verification.json').write_text(json.dumps(r,indent=2),encoding='utf-8');print(r,flush=True)
if __name__=='__main__':
    if '--preview' in sys.argv:verify_preview()
    else:verify_masters()
