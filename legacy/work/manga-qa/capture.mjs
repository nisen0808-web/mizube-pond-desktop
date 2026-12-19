import {launch,waitFor} from '../pond-qa/cdp.mjs';
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';

const root=process.cwd(),work=path.resolve('work/manga-qa'),out=path.resolve('outputs');
const clipdir=path.join(work,'frames');
fs.mkdirSync(clipdir,{recursive:true});
const delay=ms=>new Promise(r=>setTimeout(r,ms));
const report={};
const url=pathToFileURL(path.join(root,'animated_pond/index.html')).href;
const browser=await launch();
const evalState=p=>p.evaluate('PondScene.state');
const freeze=p=>p.evaluate('PondScene.freezeForCapture()');
const advance=(p,t)=>p.evaluate('PondScene.captureStep('+t+')');
async function page(w,h){
 const p=await browser.page(url,w,h);
 await waitFor(()=>p.evaluate('!!(window.PondScene && PondScene.state && typeof PondScene.freezeForCapture==="function")'),'animation API',45000);
 await freeze(p);
 await p.evaluate('Promise.all(document.fonts ? [document.fonts.ready] : [])');
 return p;
}
async function screenshot(p,target,format='jpeg',quality=93){
 const params={format,fromSurface:true,captureBeyondViewport:false};
 if(format==='jpeg')params.quality=quality;
 const r=await p.send('Page.captureScreenshot',params);
 const bytes=Buffer.from(r.data,'base64');fs.writeFileSync(target,bytes);
 return crypto.createHash('sha256').update(bytes).digest('hex').slice(0,20);
}
function find(obj,predicate){
 if(!obj||typeof obj!=='object')return null;
 if(predicate(obj))return obj;
 for(const v of Object.values(obj)){const hit=find(v,predicate);if(hit)return hit;}
 return null;
}
const fauna=s=>find(s,x=>Array.isArray(x.turtles)&&typeof x.fed==='number')||find(s,x=>Array.isArray(x.turtles));
const shore=s=>find(s,x=>typeof x.rabbits==='number'&&typeof x.squirrels==='number');
async function screenPoint(p,logical){
 const r=await p.evaluate('(()=>{let a=[...document.querySelectorAll("canvas")].map(e=>e.getBoundingClientRect()).sort((a,b)=>b.width*b.height-a.width*a.height)[0];return {x:a.x,y:a.y,w:a.width,h:a.height}})()');
 return [r.x+logical.x*r.w/1600,r.y+logical.y*r.h/450];
}
async function tap(p,xy){await p.click(...await screenPoint(p,xy));}
async function metrics(p,w,h,d){
 await p.send('Emulation.setDeviceMetricsOverride',{width:w,height:h,deviceScaleFactor:d,mobile:false});
 await p.send('Runtime.evaluate',{expression:'window.dispatchEvent(new Event("resize"))'});
 await delay(180);await advance(p,.05);
 return p.evaluate('({inner:[innerWidth,innerHeight],dpr:devicePixelRatio,c: [...document.querySelectorAll("canvas")].map(e=>[e.id,e.width,e.height])})');
}
try {
 const p=await page(1920,540);
 await advance(p,.05);
 let s=await evalState(p);
 report.initial=s;fs.writeFileSync(path.join(work,'initial.json'),JSON.stringify(s,null,2));
 const animals=fauna(s), plants=shore(s);assert(animals?.turtles?.length>=1,'No turtle');
 assert(plants?.rabbits>=1&&plants?.squirrels>=1,'No grass/tree residents');
 report.seasons={};
 for(const season of ['spring','summer','autumn','winter']){
   await p.evaluate('PondScene.season('+JSON.stringify(season)+')');
   for(let i=0;i<6;i++)await advance(p,.47);
   // The controller may briefly acknowledge changing seasons. Wait for the same plain view the desktop returns to.
   await delay(650);
   const target=season==='spring'?path.join(out,'Mizube_Spring.jpg'):path.join(work,season+'.jpg');
   report.seasons[season]=await screenshot(p,target);
   if(season==='spring')fs.copyFileSync(target,path.join(work,'spring.jpg'));
 }
 assert(new Set(Object.values(report.seasons)).size===4,'Identical seasons');
 const beforeNet=await p.evaluate("performance.getEntriesByType('resource').map(e=>e.name).filter(n=>/^https?:/i.test(n))");
 report.external=beforeNet;report.pageErrors=p.errors;
 assert(!p.errors.length,p.errors.join('\n'));assert(!beforeNet.length,'Unexpected external HTTP resource');
 const small=await page(960,270);
 await advance(small,.04);
 const f0=fauna(await evalState(small));
 const subject=f0.turtles.find(t=>t.adult)||f0.turtles[0];
 await tap(small,subject);
 const f1=fauna(await evalState(small));
 assert(f1.turtles.find(t=>t.id===subject.id)?.tucked,'Desktop pointer failed to retract turtle');
 await small.send('Input.dispatchMouseEvent',{type:'mouseMoved',x:955,y:266});
 const goal={x:Math.min(1460,subject.x+103),y:Math.min(401,subject.y+24)};
 const startDistance=Math.hypot(goal.x-subject.x,goal.y-subject.y);
 for(let n=0;n<46;n++){
   if(n===9)await tap(small,goal);
   if(n===10)await small.send('Input.dispatchMouseEvent',{type:'mouseMoved',x:955,y:266});
   for(let j=0;j<3;j++)await advance(small,1/24);
   await screenshot(small,path.join(clipdir,'f'+String(n).padStart(3,'0')+'.png'),'png');
 }
 let last=fauna(await evalState(small));let current=last.turtles.find(t=>t.id===subject.id);
 report.pointer={id:subject.id,tucked:f1.turtles.find(t=>t.id===subject.id).tucked,untucked:!current.tucked,startDistance,endDistance:Math.hypot(goal.x-current.x,goal.y-current.y),fed0:f0.fed,fed1:last.fed};
 assert(report.pointer.untucked,'Turtle did not emerge');
 assert(report.pointer.endDistance<startDistance-8,'No turtle movement toward feed');
 for(let k=0;k<52&&last.fed<=f0.fed;k++){
   for(let j=0;j<4;j++)await advance(small,1/20);
   last=fauna(await evalState(small));
 }
 report.pointer.fedAfter=last.fed;
 report.css8k=await metrics(small,7680,2160,1);
 report.dpi150=await metrics(small,5120,1440,1.5);
 for(const v of [report.css8k,report.dpi150])assert(v.c.some(c=>c[1]===7680&&c[2]===2160),'No true full-screen backing canvas '+JSON.stringify(v));
 assert(!small.errors.length,small.errors.join('\n'));
 fs.writeFileSync(path.join(work,'report.json'),JSON.stringify(report,null,2));
 console.log(JSON.stringify({counts:animals.counts,shore:plants,hashes:report.seasons,pointer:report.pointer,backing:report.css8k,scaled:report.dpi150,errors:small.errors},null,2));
}finally{await browser.close();}
