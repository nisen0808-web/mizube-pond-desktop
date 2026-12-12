from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED
import json
import re

here=Path(__file__).resolve().parent
pkg=here/'pkg'
archive=here.parents[1]/'outputs'/'Mizube_Autoplay_Desktop.zip'
allowed={'.html','.js','.png','.webp','.cmd','.jpg','.json','.exe','.dll','.txt'}
items=[]
for file in sorted(pkg.rglob('*')):
    name=file.relative_to(pkg)
    if file.is_file() and file.suffix.lower() in allowed and 'test' not in name.parts and all(not n.startswith('.') for n in name.parts):
        items.append(file)
index=(pkg/'index.html').read_text(encoding='utf8')
for src in re.findall(r'<script src="([^"]+)"',index):
    assert pkg/src in items, src
levels=json.loads((pkg/'backdrop.js').read_text().split('=',1)[1].rstrip(';\n'))
assert sorted(level['width'] for level in levels)==[3840,7680,23040]
for level in levels:
    assert all(pkg/tile['file'] in items for tile in level['tiles'])
    assert sum(tile['w']*tile['h'] for tile in level['tiles'])==level['width']*level['height']
with ZipFile(archive,'w',allowZip64=True) as out:
    for file in items:
        compress=ZIP_STORED if file.suffix.lower() in {'.webp','.png','.jpg'} else ZIP_DEFLATED
        out.write(file,file.relative_to(pkg).as_posix(),compress_type=compress)
with ZipFile(archive) as out:
    assert out.testzip() is None
    assert json.loads(out.read('LivelyInfo.json'))['FileName'] in out.namelist()
print(archive.name,archive.stat().st_size,len(items),'entries, CRC OK',flush=True)
