import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
const require=createRequire(import.meta.url);
global.window=global;
require('../../pond/src/habitat.js');
require('../../pond/src/life.js');
const habitat=global.PondHabitat;
const seeds=[11,9517,198006,0x73fa1462], reports=[];
for(const seed of seeds) {
  const w=PondLife.create({seed,habitat});w.setControls({speed:60});
  const initialYoung=new Set(w.animals.filter(a=>a.stage==='juvenile').map(a=>a.id));
  const maturation=new Set(), seasons=new Set(),weather=new Set();let violations=0;
  let turtles=0,turtleNearest=[],births=null;
  for(let t=0;t<120;t++) {
    w.step(1);
    for(const a of w.animals) {
      if(a.stage==='adult'&&initialYoung.has(a.id))maturation.add(a.species);
      const wet=['fish','shrimp','turtle'].includes(a.species);
      if(!(wet?habitat.isWater(a.x,a.y):habitat.isLand(a.x,a.y)))violations++;
      assert.ok(Number.isFinite(a.size)&&a.size>0);
    }
    for(const n of w.nests){
      if(n.species!=='turtle')continue;
      assert.ok(habitat.isLand(n.x,n.y),'terrestrial turtle nest');
      assert.ok(Array.from({length:48},(_,i)=>i*Math.PI/24).some(h=>[.025,.043,.054].some(r=>habitat.isWater(n.x+Math.cos(h)*r*9/32,n.y+Math.sin(h)*r))),'turtle nest on waterfront');
      const d=Math.min(...w.animals.filter(a=>a.species==='turtle').map(a=>Math.hypot((a.x-n.x)*32/9,a.y-n.y)));
      turtles++;turtleNearest.push(d);
    }
    seasons.add(w.climate.season);weather.add(w.climate.weather);
    if(t===29) {
      const c=PondLife.create({snapshot:w.snapshot(),habitat});c.step(1);
      const d=PondLife.create({snapshot:w.snapshot(),habitat});d.step(1);
      assert.deepEqual(c.snapshot(),d.snapshot(),'checkpoint deterministic');
    }
    births=w.getStats().births;
  }
  assert.equal(violations,0);assert.equal(seasons.size,4);assert.ok(weather.size>=3);
  assert.equal(maturation.size,6);assert.ok(Object.values(births).every(n=>n>0));
  reports.push({seed,elapsedDays:w.days,seasons:[...seasons],weather:[...weather],firstYoungSpeciesMatured:maturation.size,births,habitatViolations:violations,turtleNestSampleCount:turtles});
}
console.log(JSON.stringify(reports,null,2));
