from pathlib import Path
from PIL import Image,ImageDraw
D=Path('work/living_master/living2/canopyqa');I=Image.open(D.parent.parent/'native.png')
def labeled(name,box,ratio):
 im=I.crop(box);im=im.resize((round(im.width*ratio),round(im.height*ratio)),Image.Resampling.LANCZOS);b=Image.new('RGB',(im.width+46,im.height+22),'#182126');b.paste(im,(46,22));d=ImageDraw.Draw(b);l,t,r,bb=box
 step=100 if ratio>.65 else 200 if ratio>.33 else 500
 for x in range(((l+step-1)//step)*step,r,step):
  pos=46+(x-l)*ratio;d.text((pos-14,0),str(x),fill='white');d.line((pos,14,pos,22),fill='white')
 for y in range(((t+step-1)//step)*step,bb,step):
  pos=22+(y-t)*ratio;d.text((0,pos-6),str(y),fill='white');d.line((34,pos,46,pos),fill='white')
 b.save(D/(name+'.jpg'),quality=95)
labeled('canopy',(0,0,8450,1580),.2);labeled('perch',(0,2210,1770,3280),.67);labeled('perch2',(950,2430,1500,2990),1.3);labeled('open',(4300,30,8320,1140),.36);labeled('left',(0,0,4000,1520),.34)
