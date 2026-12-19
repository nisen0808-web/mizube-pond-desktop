from pathlib import Path
import subprocess
from PIL import Image, ImageDraw, ImageFont, ImageChops, ImageStat

work = Path("work/manga-qa")
out = Path("outputs")
ffmpeg = Path(r"ffmpeg.exe")
s = Image.open(work / "spring.jpg").convert("RGB")
assert s.size == (1920,540)
s.resize((800,225),Image.Resampling.LANCZOS).save("animated_pond/cover.jpg",quality=91,subsampling=0)
color = (249,247,239)
tile_w, tile_h = 800, 225
gap,pad,label = 12,16,36
canvas = Image.new("RGB", (tile_w*2+3*pad,(tile_h+label)*2+gap+2*pad), color)
d = ImageDraw.Draw(canvas)
font=ImageFont.truetype(r"C:\Windows\Fonts\YuGothB.ttc",21)
for index,(file,name) in enumerate([("spring","春　はる"),("summer","夏　なつ"),("autumn","秋　あき"),("winter","冬　ふゆ")]):
    y=pad+(index//2)*(tile_h+label+gap)
    x=pad+(index%2)*(pad+tile_w)
    img=Image.open(work/(file+".jpg")).convert("RGB")
    img=img.resize((tile_w,tile_h),Image.Resampling.LANCZOS)
    canvas.paste(img,(x,y))
    d.text((x+1,y+tile_h+3),name,fill=(41,62,48),font=font)
canvas.save(out/"Mizube_Four_Seasons.jpg",quality=91,subsampling=0)
ffargs=[str(ffmpeg),"-nostdin","-y","-v","error","-framerate","8","-i",str(work/"frames/f%03d.png"),"-filter_complex","[0:v]scale=800:225:flags=lanczos,split[a][b];[a]palettegen=max_colors=224:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle[v]","-map","[v]","-loop","0",str(out/"Mizube_Interaction.gif")]
subprocess.run(ffargs,check=True)
with Image.open(out/"Mizube_Interaction.gif") as movie:
    assert movie.n_frames==46
    movie.seek(0); a=movie.convert("RGB")
    movie.seek(40); b=movie.convert("RGB")
    assert ImageChops.difference(a,b).getbbox()
    print(f"GIF {movie.size}, {movie.n_frames} frames, {int((out/'Mizube_Interaction.gif').stat().st_size):,} bytes.")
for name in ["spring","summer","autumn","winter"]:
    sample=Image.open(work/(name+".jpg")).convert("RGB").resize((400,112))
    initial=Image.open(work/"spring.jpg").convert("RGB").resize((400,112))
    print(name,[round(k,1) for k in ImageStat.Stat(ImageChops.difference(initial,sample)).mean])
