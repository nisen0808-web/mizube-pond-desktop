"""Measure the dog-layer pixels from the release program at native 7680x2160 sampling.
Usage (work folder): python qa/pose29/check.py     # optional --exe path --tag shortlabel
CSV stores absolute adjacent premultiplied BGRA differences, count of pixels changing
silhouette membership (alpha >= 176), and longest opaque runs at fixed screen columns.
The floor shadow is included in SAD, not ordinarily in the silhouette. This is a
deterministic sampling check; hardware presentation rate is measured separately.
"""
from pathlib import Path
import argparse,csv,hashlib,os,shutil,subprocess,statistics as st,tempfile
q=Path(__file__).resolve().parent
def stats(rows):
    print('intervals',len(rows),'duplicates',sum(r['sad']==0 for r in rows))
    assert all(r['sad']>0 for r in rows)
    groups=[('all',rows),('rise',[r for r in rows if r['fore']+r['rear']>0 and r['standTime']<7 and not r['shake']]),('shake',[r for r in rows if r['shake']>0]),('down',[r for r in rows if r['fore']+r['rear']>0 and r['standTime']>10 and not r['shake']])]
    for label,data in groups:
        if not data:continue
        print(label,len(data))
        for key in ('sad','silhouetteXor','areaDiff','largeChange'):
            vals=sorted(data,key=lambda r:-abs(r[key]))
            print(' ',key,'99pct',int(abs(vals[len(vals)//100][key])),'peaks',' '.join(f"{int(r[key])}@{r['t']:.4f}" for r in vals[:3]))
    standing=[r for r in rows if r['fore']>.999 and r['rear']>.999 and not r['shake']]
    if standing:
        print('steady samples',len(standing))
        print('median thickness by native x:',' '.join(f"{k}={st.median(r[k] for r in standing):g}" for k in ['d1385','d1410','d1435','d1460','d1480','d1500','d1520','chestHeight','area']))
    for k in ('sad','absAlpha','silhouetteXor'):
        peaks=[]
        for i in range(3,len(rows)-3):
            score=rows[i][k]
            if score<max(r[k] for r in rows)*.015:continue
            baseline=st.median(r[k] for r in rows[i-3:i]+rows[i+1:i+4])
            peaks.append((score/max(baseline,1),score,rows[i]['t']))
        print(k,'vs surrounding 6 frames',' '.join(f"{f:.2f}x={int(v)}@{t:.4f}" for f,v,t in sorted(peaks,reverse=True)[:5]))
def main():
    p=argparse.ArgumentParser()
    p.add_argument('--exe',type=Path,default=q.parent.parent/'Mizube.exe')
    p.add_argument('--start',type=float,default=385);p.add_argument('--end',type=float,default=403)
    p.add_argument('--hz',type=int,default=120)
    p.add_argument('--tag',default='live')
    a=p.parse_args()
    assert a.tag.isalnum() and a.hz>0 and a.end>a.start
    output=q/(a.tag+'.csv')
    with tempfile.TemporaryDirectory(dir=q) as td:
        folder=Path(td)
        dst=folder/'Mizube.exe';shutil.copyfile(a.exe,dst)
        print('SHA',hashlib.sha256(dst.read_bytes()).hexdigest(),flush=True)
        csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
        command=[csc,'/nologo','/unsafe','/platform:x64','/optimize+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Mizube.exe','/out:Pose.exe',q/'Pose.cs']
        subprocess.run(command,cwd=folder,check=True)
        subprocess.run([folder/'Pose.exe',str(a.start),str(a.end),str(a.hz),output],cwd=folder,check=True)
    rows=[{k:float(v) for k,v in r.items()} for r in csv.DictReader(output.open())]
    stats(rows)
if __name__=='__main__':main()
