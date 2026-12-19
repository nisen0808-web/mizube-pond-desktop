from pathlib import Path
from PIL import Image
from io import BytesIO
from base64 import b64encode
import json
q=Path(__file__).resolve().parent
base=q.parents[1]/"native.png"
buf=BytesIO(); im=Image.open(base).convert("RGB").resize((3840,1080),Image.Resampling.LANCZOS);im.save(buf,"JPEG",quality=95,subsampling=0)
def uri(b,m):return f"data:{m};base64,"+b64encode(b).decode()
items={"scene":uri(buf.getvalue(),"image/jpeg")}
for name in ["brushwater","shore"]:
 items["pond/"+name+".png"]=uri((q.parent/"new"/"pond"/(name+".png")).read_bytes(),"image/png")
(q/"assets.js").write_text("window.PondFixture="+json.dumps(items)+";")
