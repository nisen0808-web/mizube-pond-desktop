from pathlib import Path
import json, math
from PIL import Image
w=Path('work/still_fine'); (w/'guides').mkdir(parents=True,exist_ok=True);(w/'render').mkdir(exist_ok=True)
src=Image.open('outputs/Mizube_Daylight_Artwork_7680x2160.jpg').convert('RGB')
X=[(0,90),(344,410),(713,790),(1240,1200),(1496,1450),(1860,1780),(1920,1850)]
Y=[(0,5),(73,75),(140,140),(235,216),(281,262),(398,395),(516,505),(540,532)]
def cubic(points,u):
 i=next((j for j in range(len(points)-1) if u<=points[j+1][0]),len(points)-2)
 def slope(k):
  if k==0:k1,k2=0,1
  elif k==len(points)-1:k1,k2=k-1,k
  else:k1,k2=k-1,k+1
  return (points[k2][1]-points[k1][1])/(points[k2][0]-points[k1][0])
 a,b=points[i],points[i+1]; h=b[0]-a[0]; t=(u-a[0])/h
 return (2*t**3-3*t*t+1)*a[1]+(t**3-2*t*t+t)*h*slope(i)+(-2*t**3+3*t*t)*b[1]+(t**3-t*t)*h*slope(i+1)
mesh=[]
for y0 in range(0,2160,90):
 for x0 in range(0,7680,96):
  x1=min(7680,x0+96);y1=min(2160,y0+90)
  a,b=cubic(X,x0/4)*4,cubic(X,x1/4)*4;c,d=cubic(Y,y0/4)*4,cubic(Y,y1/4)*4
  mesh.append(((x0,y0,x1,y1),(a,c,a,d,b,d,b,c)))
base=src.transform((7680,2160),Image.Transform.MESH,mesh,Image.Resampling.BICUBIC);base.save(w/'base.jpg',quality=98,subsampling=0)
cols=[0,1560,3020,5100,6270,7680];rows=[0,1090,2160]; specs=[]
for r in range(2):
 for c in range(5):
  ident='t%d%d'%(r,c)
  box=[max(0,cols[c]-165),max(0,rows[r]-130),min(7680,cols[c+1]+165),min(2160,rows[r+1]+130)]
  img=base.crop(box);img.thumbnail((1536,1200),Image.Resampling.LANCZOS);img.save(w/'guides'/(ident+'.jpg'),quality=95,subsampling=0)
  specs.append({'id':ident,'box':box})
(w/'manifest.json').write_text(json.dumps({'width':7680,'height':2160,'cols':cols,'rows':rows,'tiles':specs},indent=2))
base.resize((1920,540),Image.Resampling.LANCZOS).save(w/'plan.jpg',quality=93)
print(len(specs),base.size)
