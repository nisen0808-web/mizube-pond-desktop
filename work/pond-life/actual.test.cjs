const assert=require('node:assert/strict');
global.window=global;
require('../../pond/src/habitat.js');
require('../../pond/src/life.js');
const names=['fish','shrimp','turtle','rabbit','squirrel','grasshopper'],lens=[.114,.071,.126,.143,.149,.047];
for(const seed of [4549,42,91,1945,13579]){
  const w=PondLife.create({seed,habitat:PondHabitat});
  const distances=w.animals.map(a=>Math.min(...w.animals.filter(b=>b!==a).map(b=>Math.hypot((a.x-b.x)*32/9,a.y-b.y)/(.5*(lens[names.indexOf(a.species)]*a.size+lens[names.indexOf(b.species)]*b.size)))));
  const m=new Set(),h=new Set();
  w.setControls({speed:60});
  for(let i=0;i<220;i++){
    w.step(.5);
    for(const a of w.animals){
      if(a.stage==='adult'&&a.generation>0)m.add(a.species);
      assert.ok((names.indexOf(a.species)<3?PondHabitat.isWater:PondHabitat.isLand)(a.x,a.y));
      if(a.behavior==='shelter'&&names.indexOf(a.species)>=3)h.add(w.climate.weather);
    }
    assert.ok(w.nests.every(n=>n.species!=='turtle'||PondHabitat.isLand(n.x,n.y)));
  }
  assert.equal(m.size,6);
  for(const [key,value] of Object.entries(w.getStats().births))assert.ok(value>0,key);
  assert.ok(h.has('wind')&&h.has('rain'));
  const restored=PondLife.create({habitat:PondHabitat,snapshot:w.snapshot()});
  restored.step(.5);w.step(.5);assert.deepEqual(restored.snapshot(),w.snapshot());
  console.log(seed,'initial silhouette min ratio',Math.min(...distances).toFixed(2),'mean ratio',(distances.reduce((a,b)=>a+b)/distances.length).toFixed(2),'births',Object.values(w.getStats().births).join('/'));
}
// Eggs preserve parent IDs and generation when neither adult survives incubation.
const w=PondLife.create({seed:4549,habitat:PondHabitat});w.setControls({speed:60});
let clutch;
for(let i=0;i<180&&!clutch;i++){w.step(.1);clutch=w.nests.find(n=>n.species==='fish');}
assert.ok(clutch);
const saved=w.snapshot();
saved.animals=saved.animals.filter(a=>a.id!==clutch.mother&&a.id!==clutch.father);
const reload=PondLife.create({habitat:PondHabitat,snapshot:saved});
reload.step(1.6);
const orphan=reload.animals.find(a=>a.parentIds[0]===clutch.mother&&a.parentIds[1]===clutch.father);
assert.ok(orphan);assert.equal(orphan.generation,clutch.generation);
console.log('independent egg clutch retained both deceased parents and correct generation');
