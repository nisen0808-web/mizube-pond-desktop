"""Measure the train's displacement directly in 7680x2160 video or its native JPEG sequence.

Use 2 seconds from the unobstructed first segment, before the cab reaches the line-side pole.
All assigned landmark and step values are in original 7680px image coordinates.
"""
from pathlib import Path
import subprocess, argparse,json, csv
import numpy as np
import cv2
from PIL import Image
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
FFMPEG=Path('ffmpeg.exe')
ROI=(4250,585,1800,220)
LANDMARKS={'cab':(4703,631,4809,751),'doors':(4551,647,4616,763),'windows':(4385,655,4515,721)}
cv2.setNumThreads(2)
def frames(path,n):
    x,y,w,h=ROI
    if path.is_dir():
        for j in range(n):
            with Image.open(path/f'{j:04d}.jpg') as im:
                assert im.size==(7680,2160)
                yield np.asarray(im.crop((x,y,x+w,y+h)).convert('L')).copy()
        return
    with subprocess.Popen([str(FFMPEG),'-hide_banner','-loglevel','error','-threads','2','-i',str(path),
                           '-vf',f'crop={w}:{h}:{x}:{y},format=gray','-filter_threads','1','-frames:v',str(n),
                           '-threads','1','-f','rawvideo','-pix_fmt','gray','-an','pipe:1'],
                          stdout=subprocess.PIPE,stderr=subprocess.PIPE) as proc:
        for _ in range(n):
            buf=proc.stdout.read(w*h)
            if len(buf)!=w*h:raise ValueError('requested segment could not be decoded: '+proc.stderr.read().decode(errors='replace'))
            yield np.frombuffer(buf,np.uint8).reshape(h,w)
        if proc.wait()!=0:raise RuntimeError(proc.stderr.read().decode(errors='replace'))
def peak_subpixel(scores,x,y):
    # Quadratic interpolation of both coordinates around the correlation maximum.
    def one(neg,centre,pos):
        d=neg-2*centre+pos
        return float(np.clip(.5*(neg-pos)/d,-.65,.65)) if abs(d)>1e-9 else 0.
    dx=one(scores[y,x-1],scores[y,x],scores[y,x+1]) if 0<x<scores.shape[1]-1 else 0
    dy=one(scores[y-1,x],scores[y,x],scores[y+1,x]) if 0<y<scores.shape[0]-1 else 0
    return dx,dy
def measured(source,fps,seconds,tag):
    n=round(fps*seconds)
    captures=frames(source,n)
    base=next(captures);x0,y0=ROI[:2]
    tracks={}
    for name,(x,y,r,b) in LANDMARKS.items():
        x-=x0;r-=x0;y-=y0;b-=y0
        tracks[name]={'template':base[y:b,x:r].copy(),'pos':(float(x),float(y)),'origin':(float(x),float(y))}
    rows=[]
    for i,frame in enumerate(captures,1):
        rec={'frame':i,'time':round(i/fps,5)}
        for name,tr in tracks.items():
            oldx,oldy=tr['pos']
            rx=int(round(oldx));ry=int(round(oldy))
            h,w=tr['template'].shape
            # Symmetrical search includes the prior position; there is no programmed motion model.
            l=max(0,rx-30);t=max(0,ry-7);r=min(frame.shape[1],rx+30+w);b=min(frame.shape[0],ry+7+h)
            scores=cv2.matchTemplate(frame[t:b,l:r],tr['template'],cv2.TM_CCOEFF_NORMED)
            _,score,_,(ix,iy)=cv2.minMaxLoc(scores)
            dx,dy=peak_subpixel(scores,ix,iy)
            nx=l+ix+dx;ny=t+iy+dy;tr['pos']=(nx,ny)
            rec.update({name+'_x':round(nx+x0,4),name+'_y':round(ny+y0,4),
                        name+'_dx':round(nx-oldx,4),name+'_corr':round(score,5)})
        rec['median_dx']=round(np.median([rec[k+'_dx'] for k in tracks]),4)
        rows.append(rec)
    values=np.array([r['median_dx'] for r in rows])
    means={k:float(np.mean([r[k+'_dx'] for r in rows])) for k in tracks}
    scores={k:float(np.min([r[k+'_corr'] for r in rows])) for k in tracks}
    spread=np.array([np.ptp([r[k+'_dx'] for k in tracks]) for r in rows])
    output={'file':source.name,'resolution':[7680,2160],'fps':fps,'frames':n,'first_frame':0,'last_frame':n-1,
            'signed_px_step':{'mean':float(values.mean()),'median':float(np.median(values)),
                    'min':float(values.min()),'max':float(values.max()),'p05':float(np.percentile(values,5)),
                    'p95':float(np.percentile(values,95)),'sd':float(np.std(values))},
            'mean_px_per_second':float(values.mean()*fps),'near_stationary_steps_under_0.25px':int(np.sum(np.abs(values)<.25)),
            'reversed_steps':int(np.sum(values<-.25)),'landmark_min_correlation':scores,
            'landmark_mean_step':means,'maximum_landmark_disagreement_px':float(spread.max())}
    (HERE/(tag+'.json')).write_text(json.dumps(output,indent=2))
    with (HERE/(tag+'.csv')).open('w',newline='') as out:
        writer=csv.DictWriter(out,fieldnames=list(rows[0]));writer.writeheader();writer.writerows(rows)
    print(json.dumps(output,indent=2),flush=True)
    if min(scores.values())<.80 or spread.max()>2.0:raise ValueError('Review landmark confidence in the selected segment.')
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('path',type=Path);p.add_argument('--fps',type=float,required=True);
    p.add_argument('--tag',required=True);p.add_argument('--seconds',type=float,default=2);a=p.parse_args()
    measured(a.path,a.fps,a.seconds,a.tag)

