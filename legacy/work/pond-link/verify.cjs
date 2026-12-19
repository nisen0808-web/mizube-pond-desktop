const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),crypto=require('node:crypto'),assert=require('node:assert/strict');
const {spawn}=require('node:child_process');
const cwd=process.cwd(), port=17972, base='http://127.0.0.1:'+port;
const scripts=['habitat','life','link'].map(s=>fs.readFileSync('pond/src/'+s+'.js','utf8'));
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
const wait=async fn=>{for(let i=0;i<150;i++){if(await fn())return;await sleep(70);}throw Error('timed out '+fn);};
const readAPI=async route=>(await fetch(base+'/api/'+route)).json();
const contexts=new Set(),records=new Map();
function tab(local,role) {
  const win=new EventTarget(),doc=new EventTarget();doc.hidden=false;
  const timers=[];
  let hits=0;
  const c={document:doc,location:new URL(local?base:'file:///pond-test.html'),navigator:{},AbortController,console,crypto:crypto.webcrypto,
    setTimeout,clearTimeout,setInterval:fn=>{timers.push(fn);return fn;},clearInterval:()=>{},events:[],
    addEventListener:win.addEventListener.bind(win),removeEventListener:win.removeEventListener.bind(win),
    fetch:(url,opts)=>{hits++;return fetch(base+url,opts);}};
  const broadcast=(key,newValue)=>{for(const context of contexts){if(context.win===win)continue;const e=new Event('storage');Object.assign(e,{key,newValue});queueMicrotask(()=>context.win.dispatchEvent(e));}};
  c.localStorage={get length(){return records.size},key:i=>[...records.keys()][i],getItem:k=>records.get(k)||null,setItem(k,v){records.set(k,v);broadcast(k,v)},removeItem(k){records.delete(k);broadcast(k,null);}};
  c.window=c;
  const ctx=vm.createContext(c);scripts.forEach(s=>vm.runInContext(s,ctx));
  const link=c.PondLink.create({role,habitat:c.PondHabitat,onEvent:e=>c.events.push(e)});
  const view={win,c,link,tick:()=>timers[0](),get hits(){return hits;},close(){link.destroy();contexts.delete(view);}};
  contexts.add(view);return view;
}
async function main() {
  const a=tab(false,'wallpaper'),b=tab(false,'control');
  assert(a.link.leader && !b.link.leader);
  await b.link.action({event:'feed',x:.5,y:.5,state:{speed:60}});
  await sleep(50);a.tick();b.tick();
  assert.equal(a.link.world.food.length,1);assert.equal(b.link.world.food.length,1);
  a.link.step(.2);a.close();
  await sleep(10);b.tick();assert(b.link.leader);
  assert.equal(b.link.world.food.length,1);assert.equal(b.link.world.getControls().speed,60);
  b.link.step(.2);b.close();
  const c=tab(false,'wallpaper');
  assert(c.link.world.days>.1);assert.equal(c.link.world.food.length,1);assert.equal(c.hits,0);
  assert.deepEqual(Array.from((await c.link.status()).models),[]);
  await assert.rejects(c.link.chat('hello'));c.close();
  console.log('standalone: two tab election, shared feed/speed, handoff, restart, zero external fetches OK');

  const proc=spawn(path.resolve('pond/backend/bridge/runtime/python.exe'),['-I','-B','-X','utf8',path.resolve('pond/backend/bridge/server.py'),'--port',String(port),'--ephemeral'],{windowsHide:true,stdio:'ignore'});
  const opened=[];
  try{
    await wait(async()=>{try{return (await readAPI('identity')).app==='willow-pond-v1';}catch{return false;}});
    const ctrl=tab(true,'control');opened.push(ctrl);
    await wait(()=>ctrl.link.connected && ctrl.link.revision>0);
    await ctrl.link.action({state:{speed:12},event:'feed',x:.5,y:.5});ctrl.link.step(.2);
    const wall=tab(true,'wallpaper');opened.push(wall);
    await wait(()=>wall.link.connected&&wall.link.leader);
    ctrl.tick();await wait(()=>!ctrl.link.leader);
    assert.equal(wall.link.world.food.length,1);
    await ctrl.link.action({state:{season:'winter',weather:'storm'},event:'feed',x:.52,y:.51});
    wall.tick();
    await wait(async()=>{let cp=await readAPI('world');return cp.snapshot?.food?.length===2;});
    assert.equal(wall.link.world.food.length,2);
    assert.equal(wall.link.world.getControls().weather,'storm');
    const ck=await readAPI('world');assert.equal(ck.stats.weather,'storm');assert.equal(ck.appliedSeq,2);
    ctrl.tick();await wait(()=>ctrl.link.revision===ck.revision);assert.equal(ctrl.link.world.food.length,2);
    await ctrl.link.action({state:{paused:true}});wall.tick();
    await wait(async()=>{let cp=await readAPI('world');return cp.appliedSeq===3;});
    const d=wall.link.world.days;wall.link.step(.25);assert.equal(wall.link.world.days,d);
    const model=await ctrl.link.status();assert(Array.isArray(model.models));
    if(!model.models.length)await assert.rejects(ctrl.link.chat('hello'));
    console.log('real bridge: control -> wallpaper takeover, two feeds exactly once each, controls, stats, pause, unavailable chat OK');
  } finally{opened.forEach(o=>o.close());proc.kill();}
}
main().catch(e=>{console.error(e);process.exitCode=1;});
