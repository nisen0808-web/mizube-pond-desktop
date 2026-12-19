const assert=require('node:assert/strict');
require('../../pond/src/life.js');
const landSpecies=new Set(['rabbit','squirrel','grasshopper']);
const animalKeys=['fish','shrimp','turtle','rabbit','squirrel','grasshopper'];
const microKeys=['algae','paramecium','rotifer'];
const water=(x,y)=>((x-.54)/.348)**2+((y-.54)/.326)**2 < 1;
const h={isWater:water,isLand:(x,y)=>!water(x,y),sample(zone,rand){
  if (zone==='shore') {
    const a=rand()*2*Math.PI;
    return {x:.54+Math.sin(a)*.345,y:.54+Math.cos(a)*.325};
  }
  for(;;){const x=.02+rand()*.96,y=.03+rand()*.92;if(water(x,y)===(zone==='water'))return {x,y};}
}};
for(const seed of [42,91,1945,13421,8891]){
  const w=PondLife.create({seed,habitat:h});
  const seasons=new Set(),weather=new Set(),matured=new Set(),trueBirth=new Set();
  w.setControls({speed:60});
  for(let i=0;i<220;i++){
    w.step(.5);seasons.add(w.climate.season);weather.add(w.climate.weather);
    for(const a of w.animals){
      assert.equal(water(a.x,a.y),!landSpecies.has(a.species));
      if(a.generation>0){
        assert.equal(a.parentIds.length,2);trueBirth.add(a.species);
        if(a.stage==='adult')matured.add(a.species);
      }
    }
    for(const a of w.microbes)assert.ok(water(a.x,a.y));
    for(const n of w.nests.filter(n=>n.species==='turtle'))assert.ok(!water(n.x,n.y));
  }
  const s=w.getStats();
  for(const k of animalKeys.concat(microKeys))assert.ok(s.births[k]>0,`no ${k} birth at seed ${seed}`);
  assert.deepEqual(animalKeys.filter(k=>!trueBirth.has(k)),[]);
  assert.deepEqual(animalKeys.filter(k=>!matured.has(k)),[]);
  assert.equal(seasons.size,4);assert.equal(weather.size,4);
  assert.equal(w.feed(0,0),false);assert.equal(w.feed(.55,.5),true);
  assert(w.food.length>0);
  w.setControls({season:'winter',weather:'storm'});assert(w.climate.snow>.7);assert(w.climate.storm>.8);
  w.setControls({season:'spring',weather:'rain'});assert(w.climate.rain>.5);assert.equal(w.climate.snow,0);
  w.setControls({paused:true});const paused=w.snapshot();w.step(60);assert.deepEqual(w.snapshot(),paused);
  w.setControls({paused:false,season:'auto',weather:'auto'});
  const a=PondLife.create({habitat:h,snapshot:w.snapshot()});
  assert.deepEqual(a.snapshot(),w.snapshot());
  a.step(2.6);w.step(2.6);assert.deepEqual(a.snapshot(),w.snapshot());
  console.log(seed,'all 6 macro species born and matured; all 3 micro taxa reproduced; counts',Object.values(s.births).join('/'));
}
