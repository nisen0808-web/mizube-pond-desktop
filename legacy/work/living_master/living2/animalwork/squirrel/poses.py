"""Bake actual-source, connected-triangle body/limb and separate tail poses, once offline."""
from pathlib import Path
import numpy as np
import cv2, math,json
from PIL import Image,ImageDraw
HERE=Path(__file__).resolve().parent
OUT=HERE.parents[1]/'new/mammals/squirrel'
im=np.asarray(Image.open(HERE/'source.png').convert('RGBA'))
H,W=im.shape[:2]; P=1.6
FW,FH=684,396; AX,AY=339,319
foot=np.array([214*P,298*P],np.float32)
def mask(points):
 m=Image.new('L',(W*3,H*3));ImageDraw.Draw(m).polygon([(round(x*3/P),round(y*3/P)) for x,y in points],fill=255);return np.asarray(m.resize((W,H),Image.Resampling.LANCZOS)).astype('float32')/255
split=mask([(-50,-50),(340,-50),(340,180),(310,222),(284,244),(270,263),(255,283),(242,302),(229,335),(223,375),(228,397),(232,425),(246,450),(262,467),(263,580),(-50,580)])
def premult(m):
 a=im[:,:,3].astype('float32')/255*m
 return np.uint8(np.clip(np.dstack([im[:,:,:3]*a[:,:,None],a*255])+.5,0,255))
tail=premult(split);body=premult(1-split)
fore=mask([(402,340),(416,329),(426,315),(442,314),(454,329),(480,334),(508,336),(536,334),(554,326),(567,322),(580,323),(586,354),(572,367),(545,379),(486,373),(455,390),(415,389)])
movingCore=premult((1-split)*(1-fore));movingArm=premult((1-split)*fore)
def sm(x,a,b):t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def rot(x,y,cx,cy,an):
 dx=x-cx;dy=y-cy;co=np.cos(an);si=np.sin(an);return cx+dx*co-dy*si,cy+dx*si+dy*co
def project(coords,part,run=0,phase=0,flick=0,bend=0,turn=None):
 x=coords[...,0]*P;y=coords[...,1]*P;u=x.copy();v=y.copy();g=np.sin(phase);r=np.cos(phase);tuck=(1-r)*.5
 if part=='tail':
  le=sm((456-v)/345,0,1);up=sm((347-v)/260,0,1)
  x,y=rot(x,y,235,442,le*(-.39*run+.15*run*np.sin(phase-.65)+.15*flick))
  x,y=rot(x,y,196,295,up*(.13*run*np.sin(phase-1.09)+.27*flick))
  y+=run*9*tuck
  if turn is not None:
   c=np.interp(v,[45,76,130,175,228,282,337,396,456],[163,198,220,233,203,171,160,182,233]);ar=np.sin(math.pi*turn)
   sect=sm((453-v)/130,0,1)
   x=(1-turn)*c+turn*(2*foot[0]-c)+(x-c)*(1-.19*ar)+ar*sect*24;y+=ar*sect*(49+13*np.sin(v/104))
 else:
  # The cream whisker pad overlaps the forearm in height. Peel the brown forearm
  # away along its actual curved gap, preserving the short natural chin.
  chin=np.interp(u,[399,446,472,502,535,553,565,583],[316,322,333,332,333,326,318,315])
  arm=(sm(u,408,493) if part=='arm' else (0 if run else sm(u,406,497)*sm(v,chin-1.5,chin+3.0)*(1-sm(v,382,422))))
  x,y=rot(x,y,419,331,arm*run*(.33+.13*r)-arm*flick*.075)
  x+=arm*run*20*r;y+=arm*run*5
  near=sm(v,412,465)*(1-sm(u,389,416));far=sm(v,407,446)*sm(u,393,411)
  x+=run*(near*(-23*g-13*r)+far*(17*g+9*r));y-=run*(near*12*max(0,-g)+far*12*max(0,g))
  ha=(0 if part=='arm' else sm(u,397,466)*(1-sm(v,chin+4,chin+16)))
  x,y=rot(x,y,425,285,ha*(run*(-.035+.065*g)+.075*flick+.4*bend))
  x-=ha*bend*169;y+=ha*(bend*28+run*(5+4*tuck))
  spine=sm(u,263,452)*(1-sm(v,421,472))
  x+=run*spine*(16+15*r);y+=run*spine*(10+9*tuck)
  x,y=rot(x,y,300,454,run*(.21+.08*r));x=341+(x-341)*(1-.16*bend);y-=bend*7
 return np.stack([AX+(x-foot[0])/P,AY+(y-foot[1])/P],axis=-1).astype('float32')
def grid(t):
 step=5 if t=='body' else 8
 yr,xr=np.mgrid[10:321:step,12:401:step];source=np.dstack((xr,yr)).astype('float32')
 idx=np.arange(xr.size).reshape(xr.shape);a=idx[:-1,:-1].ravel();b=idx[:-1,1:].ravel();c=idx[1:,:-1].ravel();d=idx[1:,1:].ravel()
 tris=np.vstack([np.stack([a,b,d],axis=1),np.stack([a,d,c],axis=1)]);source=source.reshape(-1,2)
 alpha=(body if t=='body' else tail)[:,:,3]
 dil=cv2.dilate(alpha,np.ones((19,19),np.uint8));mid=np.rint(source[tris].mean(axis=1)).astype(int)
 return source,tris[dil[mid[:,1],mid[:,0]]>0]
GR={p:grid(p) for p in ['tail','body']}
def raster(part,run,phase,flick,bend,turn=None,flip=False):
 src,idx=GR['body' if part=='arm' else part]
 dest=project(src,part,run,phase,flick,bend,turn);tri=dest[idx]
 if run:
  toes=np.array([[384,476],[455,452],[568,345]],np.float32)/P
  gg=project(toes,'body',run,phase,flick,bend)
  tri[:,:,1]+=(AY+(480-foot[1])/P-gg[:,1].max())*run
 if flip:tri[:,:,0]=2*AX-tri[:,:,0]
 tri=np.round(tri*64)/64
 mn=np.floor(tri.min(axis=1)).astype(int);mx=np.ceil(tri.max(axis=1)).astype(int);wh=mx-mn+1
 yy,xx=np.mgrid[:wh[:,1].max(),:wh[:,0].max()];X=mn[:,0,None,None]+xx;Y=mn[:,1,None,None]+yy
 a,b,c=tri[:,0],tri[:,1],tri[:,2];dx=(b-a)[:,0,None,None];dy=(b-a)[:,1,None,None];ex=(c-a)[:,0,None,None];ey=(c-a)[:,1,None,None]
 det=dx*ey-ex*dy;det=np.where(abs(det)<.0001,.0001,det)
 U=((X-a[:,0,None,None])*ey-(Y-a[:,1,None,None])*ex)/det;V=((Y-a[:,1,None,None])*dx-(X-a[:,0,None,None])*dy)/det
 ok=(U>=-.002)&(V>=-.002)&(U+V<=1.002)&(X>=0)&(X<FW)&(Y>=0)&(Y<FH)
 i,j,k=np.where(ok);destY=Y[i,j,0];destX=X[i,0,k]
 ss=src[idx];sa=ss[:,0];sb=ss[:,1];sc=ss[:,2];uv=sa[i]+U[i,j,k,None]*(sb[i]-sa[i])+V[i,j,k,None]*(sc[i]-sa[i])
 m=np.full((FH,FW,2),-500,np.float32);m[destY,destX]=uv
 texture=tail if part=='tail' else (movingArm if part=='arm' else (movingCore if run else body))
 return cv2.remap(texture,m,None,cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT).astype('float32')/255
def over(a,b):return a+b*(1-a[:,:,3:])
def straight(p):
 a=np.clip(p[:,:,3:],0,1);rgb=np.divide(p[:,:,:3],a,out=np.zeros_like(p[:,:,:3]),where=a>.001)
 return Image.fromarray(np.uint8(np.clip(np.dstack([rgb,a])*255+.5,0,255)))
def pose(key,run=0,phase=0,flick=0,turn=None):
 bend=0 if turn is None else math.sin(math.pi*turn)**2
 T=raster('tail',run,phase,flick+.23*bend,bend,turn)
 if turn is not None and turn>.80:
  q=sm(turn,.80,1);T=T*(1-q)+raster('tail',run,phase,flick+.23*bend,bend,flip=True)*q
 B=raster('body',run,phase,flick,bend,flip=turn is not None and turn>=.5)
 if run:B=over(raster('arm',run,phase,flick,bend),B)
 if turn is not None and .46<turn<.54:
  p=sm(turn,.46,.54);other=raster('body',run,phase,flick,bend,flip=turn<.5)
  B=B*(p if turn>=.5 else 1-p)+other*(1-p if turn>=.5 else p)
 v=straight(over(T,B) if turn is not None and .19<turn<.84 else over(B,T))
 box=v.getchannel('A').getbbox()
 if box is None or min(box[:2])<=0 or box[2]>=FW or box[3]>=FH:raise ValueError((key,box))
 return v.crop(box),box[:2]
pages=[];records={};pending=[];examples=[]
def emit():
 if not pending:return
 n=len(pages);name='pose-'+str(n)+'.webp';q=Image.new('RGBA',(4*547,math.ceil(len(pending)/4)*346))
 for j,(k,p,ori) in enumerate(pending):
  if p.width>543 or p.height>342:raise ValueError((k,p.size))
  x=2+j%4*547;y=2+j//4*346;q.paste(p,(x,y));records[k]=[n,x,y,p.width,p.height,ori[0]-AX,ori[1]-AY]
 q.save(OUT/name,lossless=True,method=2);pages.append(name);pending.clear()
def save(k,**params):
 p,off=pose(k,**params);pending.append((k,p,off))
 if k in ('r3-0','r3-6','r3-12','r3-18','i8','i16','p10','p20'):
  q=Image.new('RGB',(FW,FH),(104,127,125));q.paste(p,off,p);examples.append(q.resize((300,195)))
 if len(pending)==12:emit()
if __name__=='__main__':
 for level in range(1,4):
  for f in range(24):save('r%d-%d'%(level,f),run=level/3,phase=f*math.tau/24)
 for f in range(17):save('i'+str(f),flick=(f-8)/8)
 for f in range(21):save('p'+str(f),turn=f/20)
 emit()
 sheet=Image.new('RGB',(4*300,2*195));[sheet.paste(v,(i%4*300,i//4*195)) for i,v in enumerate(examples)];sheet.save(HERE/'poses.jpg',quality=93)
 (HERE/'meta.json').write_text(json.dumps(dict(pages=pages,records=records,branch=json.loads((HERE/'clear.json').read_text())),separators=(',',':')))
 print('baked',len(records),len(pages))
