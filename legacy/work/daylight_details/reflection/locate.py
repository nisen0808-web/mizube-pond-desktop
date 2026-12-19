from pathlib import Path
from PIL import Image,ImageDraw
ROOT=Path(__file__).resolve().parent
SOURCE=ROOT.parents[2]/"outputs"/"Mizube_Railside_15360x4320.png"
a=Image.open(SOURCE)
def grid(name,areas):
    canvas=Image.new("RGB",(1250, sum(n for _,n in areas)+45*len(areas)),"#161616")
    d=ImageDraw.Draw(canvas)
    pos=0
    for box,h in areas:
        x0,y0,x1,y1=box
        sc=min(1170/(x1-x0),h/(y1-y0))
        a1=a.crop(box).resize((round((x1-x0)*sc),round((y1-y0)*sc)),Image.Resampling.LANCZOS)
        canvas.paste(a1,(65,pos+30))
        for x in range(((x0+99)//100)*100,x1,100):
            xpx=65+(x-x0)*sc
            if x%200==0:
                d.text((xpx-10,pos),str(x),fill="white")
            d.line([(xpx,pos+24),(xpx,pos+30)],fill="white")
        for y in range(((y0+49)//50)*50,y1,50):
            ypx=pos+30+(y-y0)*sc
            if y%100==0:
                d.text((3,ypx-6),str(y),fill="white")
            d.line([(60,ypx),(65,ypx)],fill="white")
        pos+=h+45
    canvas.save(ROOT/name,quality=94)
grid("train-geometry.jpg",[((6350,1115,9940,1770),260),((6350,2110,9940,2770),260)])
grid("house-geometry.jpg",[((12200,720,14600,1760),440),((12200,2250,14600,3370),440)])
