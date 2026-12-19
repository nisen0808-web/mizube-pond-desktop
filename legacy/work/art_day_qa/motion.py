from pathlib import Path
from PIL import Image
base=Path(__file__).resolve().parent
files=[base/'frames'/f'{i:03d}.jpg' for i in range(37)]
frames=[Image.open(f).convert('RGB') for f in files]
assert all(im.size==(1280,360) for im in frames)
out=base.parents[1]/'outputs'/'Mizube_Daylight_Motion.webp'
frames[0].save(out,format='WEBP',save_all=True,append_images=frames[1:],
               duration=[150]*36+[450],loop=1,quality=86,method=3)
with Image.open(out) as encoded:
    assert encoded.n_frames==37 and encoded.is_animated
print(out.name,out.stat().st_size)
