from PIL import Image
from statistics import median
s=Image.open('outputs/Mizube_Daylight_Fine_15360x4320.png');
for x in (9700,9900,10185,10400,10580,10615,10635,10655,10690,10725,10750,10780,10800,10820,10840,10862,10905,10935,11070,11150,11260,11300,11330,11490,11780,11800,12090):
 print(x, end=' ')
 q={}
 for y in range(1640,1735):
  p=[s.getpixel((i,y)) for i in range(x-2,x+3)];rgb=tuple(int(median([e[c] for e in p])) for c in range(3));
  r,g,b=rgb
  q[y]=('G' if g-r>5 and g>b*1.2 else 'g' if (r+g)*.5-b>45 and g>100 and r<g*1.2 else 'K' if sum(rgb)/3<80 else 'W' if sum(rgb)/3>175 else 'o')
 print(''.join(q.values()))
