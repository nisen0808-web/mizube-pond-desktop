from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import base64
import json
import re
import shutil
import sys

src = Path("pond/src")
package = Path("pond/package")
dest = Path("outputs")
dest.mkdir(exist_ok=True)
package.mkdir(parents=True, exist_ok=True)
shutil.copytree("pond/backend", package, dirs_exist_ok=True, ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
shutil.copytree(src, package/"wallpaper", dirs_exist_ok=True, ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
if Path("pond/使用说明.txt").is_file():
    shutil.copy2("pond/使用说明.txt",package/"使用说明.txt")
template=(src/"index.html").read_text(encoding="utf8")
art="data:image/webp;base64,"+base64.b64encode((src/"assets/pond.webp").read_bytes()).decode("ascii")
css=(src/"pond.css").read_text(encoding="utf8").replace("url(assets/pond.webp)","var(--pond-art)")
config="window.POND_STANDALONE=true;window.POND_ART="+json.dumps(art)+";document.documentElement.style.setProperty('--pond-art','url('+window.POND_ART+')');"
csp="""<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'none'; media-src data:; base-uri 'none'; form-action 'none'">"""
template=template.replace('<link rel="stylesheet" href="pond.css">',csp+"<style>"+css+"</style><script>"+config+"</script>")
def inline_script(match):
    code=(src/match.group(1)).read_text(encoding="utf8")
    assert "</script" not in code.lower()
    return "<script>"+code+"</script>"
template=re.sub(r'<script src="([^"]+)"></script>',inline_script,template)
out=dest/"Willow_Pond_Try.html"
out.write_text(template,encoding="utf8")
archive=dest/"Willow_Pond_AI_Windows.zip"
with ZipFile(archive,"w",ZIP_DEFLATED,compresslevel=6) as z:
    for f in sorted(package.rglob("*")):
        if f.is_file() and "__pycache__" not in f.parts and f.suffix!=".pyc":
            z.write(f, f.relative_to(package).as_posix())
with ZipFile(archive) as z:
    assert z.testzip() is None
    assert set(re.findall(r'<script src="([^"]+)"', (src/"index.html").read_text(encoding="utf8"))).issubset({n.removeprefix("wallpaper/") for n in z.namelist()})
    print("Windows ZIP",archive.stat().st_size,len(z.namelist()),"files; offline HTML",out.stat().st_size)
