import subprocess as sp,sys,os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent.parent))
import film30
ff=Path(sys.argv[1]).resolve()
dst=Path('../outputs/Mizube_2.9_vs_3.0_120fps.mp4').resolve()
parts=[('[0:v]','2.9','L'),('[1:v]','3.0','R')]
font=Path(os.environ['WINDIR'])/'Fonts/msyhbd.ttc'
font=font.as_posix().replace(':',r'\:')
graph=''.join(f"{src}scale=960:540:flags=lanczos,setsar=1,drawtext=fontfile='{font}':text='{label}':fontcolor=white:fontsize=27:x=32:y=28:box=1:boxcolor=0x112b38@0.76:boxborderw=8[{name}];" for src,label,name in parts)
graph+='[L][R]hstack=inputs=2,drawbox=x=959:y=0:w=2:h=ih:c=white@0.85:t=fill,format=yuv420p[v]'
sp.run([ff,'-v','error','-nostdin','-y','-i','../outputs/Mizube_Tutu_2.9_120fps.mp4','-i','../outputs/Mizube_Tutu_3.0_120fps.mp4','-filter_complex',graph,'-map','[v]','-an','-c:v','libx264','-preset','veryfast','-crf','14','-threads','8','-color_primaries','bt709','-colorspace','bt709','-color_trc','bt709','-fps_mode','passthrough','-g','480','-video_track_timescale','60000','-movflags','faststart',dst],check=True)
film30.W,film30.H=1920,540
film30.verify(ff,dst,[('Pair',2880)])
for num,t in enumerate([7.54,11.40,19.78]):
 sp.run([ff,'-v','error','-nostdin','-y','-ss',str(t),'-i',dst,'-vf','scale=1248:-2:flags=lanczos','-frames:v','1','-q:v','2','qa/paired30_'+str(num)+'.jpg'],check=True)
