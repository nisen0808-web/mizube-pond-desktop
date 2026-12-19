"""Make a fully offline HTML companion from the same project that ships in the ZIP."""
from base64 import b64encode
from pathlib import Path
import json
import mimetypes
import re
from io import BytesIO
from PIL import Image

root=Path(__file__).resolve().parents[2]
project=root/"art_day"
html=(project/"index.html").read_text(encoding="utf-8-sig")
assets={}
for entry in sorted(project.rglob("*")):
    if entry.is_file() and entry.suffix.lower() in {".png",".jpg",".jpeg",".webp",".svg",".avif"}:
        key=entry.relative_to(project).as_posix()
        mime=mimetypes.guess_type(key)[0] or "application/octet-stream"
        raw=entry.read_bytes()
        if entry.suffix.lower()==".png":
            converted=BytesIO()
            with Image.open(BytesIO(raw)) as source:
                source.save(converted,format="WEBP",lossless=True,method=4,exact=True)
            candidate=converted.getvalue()
            if len(candidate)<len(raw):
                raw,mime=candidate,"image/webp"
        assets[key]="data:"+mime+";base64,"+b64encode(raw).decode("ascii")
assetJSON=json.dumps(assets,ensure_ascii=True,separators=(",",":"))
bridge="""<script>
(()=>{
 const assets=ASSETS_JSON;
 const byName={};
 for (const [name,data] of Object.entries(assets)) {
   const base=name.split('/').pop(),stem=base.replace(/\\.[a-z0-9]+$/i,'');
   for (const key of [name,'./'+name,base,stem]) byName[key]=data;
 }
 window.PondSpriteURLs=byName;
 window.POND_SPRITES=byName;
 if(assets['plate-detail.jpg'])window.POND_HD_PLATE=assets['plate-detail.jpg'];
 const descriptor=Object.getOwnPropertyDescriptor(HTMLImageElement.prototype,'src');
 function localAsset(src) {
   if(typeof src!=='string'||src.startsWith('data:')||src.startsWith('blob:'))return src;
   if(assets[src])return assets[src];
   try {const url=new URL(src,document.baseURI);
    const parts=decodeURIComponent(url.pathname).split('/');
    for(let n=0;n<parts.length;n++){const tail=parts.slice(n).join('/');if(assets[tail])return assets[tail];}
   } catch {}
   return src;
 }
 Object.defineProperty(HTMLImageElement.prototype,'src',{
   configurable:descriptor.configurable,enumerable:descriptor.enumerable,get:descriptor.get,
   set(value){return descriptor.set.call(this,localAsset(value));}
 });
})();
</script>""".replace("ASSETS_JSON",assetJSON)
def add_script(match):
    name=match.group(1)
    body=(project/name).read_text(encoding="utf-8-sig")
    if name=='background.js' and body.startswith("window.POND_PLATE='data:image/jpeg;base64,"):
        body="window.POND_PLATE=window.PondSpriteURLs['plate.jpg'];"
    body=re.sub(r'</script',r'<\\/script',body,flags=re.I)
    return '<script>\n'+body+'\n</script>'
def add_css(match):
    name=match.group(1)
    return '<style>\n'+(project/name).read_text(encoding="utf-8-sig")+'\n</style>'
html = re.sub(r'<script\s+src="([^"]+)"\s*>\s*</script>',add_script,html)
html = re.sub(r'<link\s+rel="stylesheet"\s+href="([^"]+)"\s*/?>',add_css,html)
html=html.replace("</head>",bridge+"\n</head>",1)
out=root/"outputs"/"Mizube_Daylight_7680x2160.html"
out.parent.mkdir(exist_ok=True)
out.write_text(html,encoding="utf-8",newline="\n")
print(json.dumps(dict(file=str(out),art=list(assets),size=out.stat().st_size),ensure_ascii=True))
