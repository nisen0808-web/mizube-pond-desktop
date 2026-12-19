from pathlib import Path
import os, shutil, sys
here=Path(__file__).resolve().parent
new=here/'new'
stage=here/'stage'
stage.mkdir(exist_ok=True)
base=here.parent/'pkg'
for name in ['rail-data.js','backdrop.js','birds.js','breeze.js','fish.js','rail','scene','birds','breeze','fish','water']:
    src=base/name
    files=[src] if src.is_file() else src.rglob('*')
    for item in files:
        if not item.is_file() or 'test' in item.parts: continue
        if item.name.startswith('23040_'): continue
        target=stage/item.relative_to(base)
        target.parent.mkdir(exist_ok=True,parents=True)
        if not target.exists(): shutil.copyfile(item,target)
for src in new.rglob('*'):
    if not src.is_file() or 'test' in src.parts:continue
    target=stage/src.relative_to(new)
    target.parent.mkdir(exist_ok=True,parents=True)
    # Never overwrite the old master via a hard link (some new JS files use old names).
    if target.exists():target.unlink()
    shutil.copyfile(src,target)
scripts=['backdrop','rail-data','rail-fixtures','railpass','birds','breeze','fish','mammals','turtles','canopy','pond','scene']
stub={'mammals':('Mammals',['draw']),'turtles':('Turtles',['drawRock','drawWater']),'canopy':('Canopy',['draw']),'pond':('PondFlow',['draw'])}
for s in scripts:
    if not (new/(s+'.js')).exists() and s in stub and '--draft' in sys.argv:
        name,methods=stub[s];(stage/(s+'.js')).write_text('window.'+name+'={load:async()=>{},'+','.join(k+':()=>{}' for k in methods)+'};')
    if '--draft' not in sys.argv and s in stub:assert (new/(s+'.js')).exists(),s
    assert (stage/(s+'.js')).exists(),s
html='<!doctype html><html lang="zh"><head><meta charset="utf-8"><link rel="icon" href="data:,"><title>水边的电车</title><style>html,body{height:100%;margin:0;overflow:hidden;background:#101818}body{display:grid;place-items:center}canvas{display:block;width:min(100vw,355.55556vh);height:auto;aspect-ratio:32/9;pointer-events:none}</style></head><body><canvas id="scene" width="32" height="9"></canvas>'+''.join('<script src="'+s+'.js"></script>' for s in scripts)+'</body></html>'
(stage/'index.html').write_text(html,encoding='utf8')
print('Scene staged',len(list(stage.rglob('*'))))
