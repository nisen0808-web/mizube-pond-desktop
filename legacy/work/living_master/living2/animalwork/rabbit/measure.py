from pathlib import Path
import cv2
import json
import numpy as np
from PIL import Image,ImageChops
HERE=Path(__file__).resolve().parent
def load(i):return Image.open(HERE/f'joint-{i}.png').convert('RGB')
original=load(0)
assert ImageChops.difference(original,load(9)).getbbox() is None
def eye_match(frame,shift):
    gray=np.asarray(frame.convert('L'));src=np.asarray(original.convert('L'))
    # The catchlight and two painted lid edges survive slight cranial pitch.
    left,top=409,522
    reference=src[top:top+25,left:left+25]
    dx=left+shift-19;dy=top-20
    match=cv2.matchTemplate(gray[dy:dy+60,dx:dx+63],reference,cv2.TM_CCOEFF_NORMED)
    _,score,_,loc=cv2.minMaxLoc(match)
    return [dx+loc[0],dy+loc[1],round(score,3)]
report={'loop_changed_pixels':0,'rabbit_eye_patch_origin':eye_match(original,0),
        'rabbit_eye_patch_end':eye_match(load(4),320)}
for i in [1,2,3,4,7]:
    diff=np.max(np.abs(np.asarray(original,dtype=int)-np.asarray(load(i),dtype=int)),axis=2)
    report[str(i)]={'tree_changed':int(np.sum(diff[:280]>9)),'meadow_changed':int(np.sum(diff[280:]>9))}
report['rabbit_eye_projected_design_dx']=2*(report['rabbit_eye_patch_end'][0]-report['rabbit_eye_patch_origin'][0])
sheet=Image.new('RGB',(1260,639))
for n,i in enumerate((0,1,3,4,7,8)):
    shot=load(i)
    cell=Image.new('RGB',(420,213))
    branch=shot.crop((72,92,840,280));branch.thumbnail((420,103),Image.Resampling.LANCZOS)
    meadow=shot.crop((65,375,851,650));meadow.thumbnail((420,141),Image.Resampling.LANCZOS)
    cell.paste(branch,(0,0));cell.paste(meadow,(0,95))
    sheet.paste(cell,((n%3)*420,(n//3)*213))
sheet.crop((0,0,1260,426)).save(HERE/'joint-proof.jpg',quality=94)
(HERE/'joint-measured.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print(report)
