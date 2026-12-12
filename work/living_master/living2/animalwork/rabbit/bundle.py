from pathlib import Path
import json
here=Path(__file__).resolve().parent
new=here.parent.parent/'new'
geo={k:json.loads((here/(k+'-geometry.json')).read_text()) for k in ('hop','graze','turn')}
rabbit=(here/'rabbit-runtime.template.js').read_text(encoding='utf8').replace('__RABBIT_GEOMETRY__',json.dumps(geo,separators=(',',':')))
(here/'rabbit-render.js').write_text(rabbit,encoding='utf8')
squirrel=new/'mammals/squirrel/runtime.js'
if squirrel.exists():
    footer="""(function(){
 async function load(loadImage){await Promise.all([window.PondGrazingHare.load(loadImage),window.PondTreeSquirrel.load(loadImage)]);}
 function draw(ctx,t,period=32){window.PondTreeSquirrel.draw(ctx,t,period);window.PondGrazingHare.draw(ctx,t,period);}
 window.Mammals={load,draw};
})();"""
    (new/'mammals.js').write_text(squirrel.read_text(encoding='utf8')+'\n'+rabbit+'\n'+footer,encoding='utf8')
