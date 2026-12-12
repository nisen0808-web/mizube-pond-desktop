from pathlib import Path
from PIL import Image,ImageDraw,ImageFilter

folder=Path(__file__).parent
W,H=1250,352
waterline=[(0,259),(70,258),(155,257),(215,254),(306,253),(369,251),
           (398,250),(500,250),(660,249),(810,249),(900,249),(1060,249),
           (1200,250),(1250,250)]
water=Image.new("L",(W,H))
ImageDraw.Draw(water).polygon(waterline+[(W,H),(0,H)], fill=255)
water.filter(ImageFilter.GaussianBlur(1.6)).save(folder/"tidal_water.png")

skyline=[(0,175),(24,180),(53,180),(75,188),(89,193),(151,193),(151,185),
         (171,180),(189,177),(208,177),(210,169),(223,167),(233,175),
         (311,173),(316,158),(321,151),(332,145),(343,144),(355,150),
         (364,158),(370,173),(384,175),(386,187),(345,201),(324,212),
         (321,227),(355,235),(382,243),(403,245),(451,238),(485,242),
         (528,237),(565,244),(659,247),(819,245),(894,233),(960,231),
         (1010,227),(1030,229),(1055,235),(1160,240),(1250,240)]
sky=Image.new("L",(W,H))
draw=ImageDraw.Draw(sky)
draw.polygon([(0,0),(W,0)]+skyline[::-1], fill=255)
draw.ellipse((775,40,1056,322), fill=0)
draw.polygon([(645,201),(664,191),(1170,50),(1205,49),(1221,53),
              (1212,63),(1139,87),(688,207),(648,209)],fill=0)
sky.filter(ImageFilter.GaussianBlur(2.)).save(folder/"tidal_sky.png")
