import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {spawn} from 'node:child_process';
import {pathToFileURL} from 'node:url';
import {qa,launch,waitFor} from './cdp.mjs';
import {pause,probe,dom,screen,dims,capture,truth} from './helpers.mjs';

const mode=process.argv[2]||'file';
const port=17965, base='http://127.0.0.1:'+port;
const root=path.resolve(process.argv[3]||(mode==='live'?'pond/package/wallpaper':'outputs/Willow_Pond_Try.html'));
const bridge=path.resolve(process.argv[4]||'pond/backend/bridge');
const fileUrl=pathToFileURL(root).href;
const result={mode};
const report=(k,data)=>{result[k]=data;console.log(k,JSON.stringify(data).slice(0,240));};
const write=()=>fs.writeFileSync(path.join(qa,'results-'+mode+'.json'),JSON.stringify(result,null,2));
const run=(p,fn,...args)=>p.evaluate('('+fn.toString()+')(...'+JSON.stringify(args)+')');
async function clickId(p,id){return run(p,id=>{const e=document.querySelector(id);if(!e)throw Error('No '+id);e.click();},id);}
async function select(p,id,val){return run(p,(id,val)=>{const e=document.querySelector(id);e.value=String(val);if(e.value!==String(val))throw Error('Unavailable '+id+' '+val);e.dispatchEvent(new Event('change',{bubbles:true}));},id,val);}
const SHOWN=id=>'!!document.querySelector('+JSON.stringify(id)+')?.getClientRects().length';
async function panel(p,opened){if(!!(await p.evaluate(SHOWN('#panel')))!==opened)await clickId(p,'#journal');}
async function climate(p,season,weather){
  await panel(p,true);await clickId(p,'#tab-climate');
  await select(p,'#season',season);
  await pause(90);
  await select(p,'#weather',weather);await pause(200);
  await truth(p,'PondApp.world.climate.season==='+JSON.stringify(season)+' && PondApp.world.climate.weather==='+JSON.stringify(weather),'climate '+season+'/'+weather,9000);
  await panel(p,false);
}
async function waterPoint(p){
  return run(p,()=>{const v=PondApp.view;const entries=[[.46,.49],[.48,.56],[.52,.59],[.45,.62],[.62,.64]];
    const h=window.__pondQA?.habitat;
    const [x,y]=entries.find(([x,y])=>!h||h.isWater(x,y))||entries[0];
    return {x,y,px:v.x+x*v.w,py:v.y+y*v.h};});
}
async function cli(p,command){
  await panel(p,true);await clickId(p,'#tab-ai');
  return run(p,txt=>{const e=document.querySelector('#prompt');e.value=txt;e.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#send').click();},command);
}
async function timeControls(p,speed,paused){
  await panel(p,true);await clickId(p,'#tab-climate');
  await select(p,'#speed',speed);
  if(await p.evaluate('Boolean(PondApp.world.getControls().paused)')!==paused)await clickId(p,'#pause');
  await pause(300);await panel(p,false);
}
const bridgeJson=async a=>(await fetch(base+a)).json();
let browser,server,desktop,remote;
try {
  if(mode==='live'){
    server=spawn(path.join(bridge,'runtime/python.exe'),['-I','-B','-X','utf8',path.join(bridge,'server.py'),'--ephemeral','--port',String(port),'--root',root],{windowsHide:true,stdio:['ignore','pipe','pipe']});
    await waitFor(()=>bridgeJson('/api/identity'),'live bridge',18000);
  }
  browser=await launch();
  desktop=await browser.page(mode==='live'?base+'/':fileUrl,1920,540,probe);
  await truth(desktop,'window.PondApp?.world?.animals?.length && document.querySelector("#journal")','initialized world',25000);
  await pause(1100);
  const details=await dom(desktop);fs.writeFileSync(path.join(qa,'dom-'+mode+'.json'),JSON.stringify(details,null,2));
  report('initial',await desktop.evaluate('({stats:PondApp.world.getStats(),view:PondApp.view,mode:PondApp.mode,controls:PondApp.world.getControls(),canvas:[...document.querySelectorAll("canvas")].map(c=>[c.id,c.width,c.height])})'));
  assert.ok((await desktop.evaluate('new Set(PondApp.world.animals.map(a=>a.species)).size'))>=6);
  assert.ok((await desktop.evaluate('new Set(PondApp.world.microbes.map(a=>a.species)).size'))>=3);
  if(mode==='live'){
    remote=await browser.page(base+'/control',1370,680,probe);
    await truth(remote,'window.PondApp?.world?.animals?.length','remote world',20000);
    await cli(remote,'切换到秋天，下雨');
    await desktop.bring();
    report('crossWindow',await waitFor(async()=>{
      const snap=await bridgeJson('/api/state');const w=await desktop.evaluate('PondApp.world.getControls()');
      return snap?.state?.season==='autumn' && snap?.state?.weather==='rain' && w.season==='autumn' && w.weather==='rain' && {bridge:snap.state,desktop:w};},'separate controller updates wallpaper',11000));
    await remote.bring();await cli(remote,'请给我讲一个关于月亮的故事');
    await pause(1100);
    report('modelStatus',await bridgeJson('/api/status'));
    report('chat',await remote.evaluate('document.querySelector("#panel").innerText.slice(-500)'));
    await desktop.bring();
  }
  await climate(desktop,'spring','clear');await pause(1600);
  if(mode==='file')await screen(desktop,'spring');
  await clickId(desktop,'#tool-feed');
  const pt=await waterPoint(desktop);
  const feedInfo=()=>desktop.evaluate('({food:PondApp.world.food?.length??PondApp.world.foods?.length??PondApp.world.snapshot().food?.length??PondApp.world.snapshot().foods?.length,keys:Object.keys(PondApp.world.snapshot()),last:PondApp.world.events[0]?.text,mode:PondApp.mode})');
  const before=await feedInfo();await desktop.click(pt.px,pt.py);await pause(200);const after=await feedInfo();
  report('feed',{pt,before,after});
  await clickId(desktop,'#tool-micro');await desktop.click(pt.px,pt.py);
  await truth(desktop,SHOWN('#microscope'),'microscope open',4500);
  report('micro',await desktop.evaluate('({dims:[document.querySelector("#micro-canvas").width,document.querySelector("#micro-canvas").height],text:document.querySelector("#microscope").innerText})'));
  if(mode==='file')await screen(desktop,'microscope');
  await clickId(desktop,'#close-micro');await clickId(desktop,'#tool-observe');
  await panel(desktop,true);await clickId(desktop,'#tab-life');
  const species=await desktop.evaluate('[...document.querySelectorAll("[data-species]")].map(n=>n.dataset.species)');
  report('speciesButtons',species);
  await clickId(desktop,'[data-species="turtle"]');
  await truth(desktop,SHOWN('#subject'),'individual card',4000);
  report('subject',await desktop.evaluate('document.querySelector("#subject").innerText'));
  await clickId(desktop,'#close-subject');
  await panel(desktop,false);
  await timeControls(desktop,60,false);
  const day=await desktop.evaluate('PondApp.world.days');
  await pause(850);
  assert.ok((await desktop.evaluate('PondApp.world.days'))>day);
  await timeControls(desktop,1,false);
  for(const [season,weather,name] of [['autumn','clear','autumn'],['winter','clear','winter'],['summer','storm','storm']]){
    await climate(desktop,season,weather);await pause(2500);
    report(name,await desktop.evaluate('PondApp.world.climate'));
    if(mode==='file')await screen(desktop,name);
  }
  await dims(desktop,7680,2160);
  report('native',await waitFor(()=>desktop.evaluate('(()=>{const c=document.querySelector("#fauna");return c.clientWidth===7680&&c.clientHeight===2160 && {viewport:[innerWidth,innerHeight],buffers:[...document.querySelectorAll("#landscape,#fauna")].map(c=>[c.id,c.width,c.height])};})()'),'32:9 full viewport',9000));
  await dims(desktop,1920,540);
  report('external',await desktop.evaluate('window.__pondQA.external'));
  if(mode==='live'){report('checkpoint',await bridgeJson('/api/world').then(r=>({keys:Object.keys(r),hasWorld:!!(r.world||r.snapshot),revision:r.revision??r.rev??null}))); }
  report('errors',{desktop:desktop.errors,remote:remote?.errors,network:[...desktop.issues,...(remote?.issues||[])]});
  assert.equal(desktop.errors.length,0);
  assert.equal(desktop.issues.length,0);
  assert.equal(remote?.errors.length||0,0);
  assert.equal(remote?.issues.length||0,0);
  write();
}catch(e){
  report('error',String(e.stack||e));write();process.exitCode=1;
  if(desktop){try{await screen(desktop,'failure-'+mode);}catch{}}
}finally{
  if(browser)await browser.close();
  if(server)server.kill();
}
