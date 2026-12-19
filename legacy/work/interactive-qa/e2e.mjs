import {spawn} from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
import {qa, launch, waitFor} from './cdp.mjs';

const root=path.resolve(process.argv[2]||'interactive/package/wallpaper');
const bridgeRoot=path.resolve(process.argv[3]||'interactive/bridge');
const port=17961, base='http://127.0.0.1:'+port;
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
const collect={};
const json=async p=>(await fetch(base+p)).json();
const probe=`(() => {
 const ctx=WebGLRenderingContext.prototype, locs=new WeakMap(), latest=new Map();
 const origLookup=ctx.getUniformLocation, origSet=ctx.uniform4fv, origDraw=ctx.drawArrays;
 ctx.getUniformLocation=function(p,n){const l=origLookup.call(this,p,n);if(l)locs.set(l,n);return l;};
 ctx.uniform4fv=function(l,v){ if(l)latest.set(locs.get(l),[l,Float32Array.from(v)]);return origSet.apply(this,arguments);};
 ctx.drawArrays=function(...args) {
    const gl=this, result=origDraw.apply(gl,args);
    const kind=window.__pixelTest;
    if(!kind)return result;
    const item=latest.get(kind+'[0]');
    if(!item || !item[1].some((v,i)=>i%4===2 && v>=0))return result;
    const [loc,values]=item, width=gl.drawingBufferWidth,height=gl.drawingBufferHeight;
    if(width*height>1500000)return result;
    const sample=()=>{const out=new Uint8Array(width*height*4);gl.readPixels(0,0,width,height,gl.RGBA,gl.UNSIGNED_BYTE,out);return out;};
    const on=sample(), blank=Float32Array.from(values);
    for(let i=2;i<blank.length;i+=4)blank[i]=-10000;
    origSet.call(gl,loc,blank);origDraw.apply(gl,args);const off=sample();
    origSet.call(gl,loc,values);origDraw.apply(gl,args);
    let changed=0,peak=0;for(let i=0;i<on.length;i+=4){const d=Math.max(Math.abs(on[i]-off[i]),Math.abs(on[i+1]-off[i+1]),Math.abs(on[i+2]-off[i+2]));if(d>=2)changed++;if(d>peak)peak=d;}
    if(changed>=5){window.__pixelResult={kind,changed,peak,width,height};window.__pixelTest=null;}
    return result;
 };
 window.__sceneMood=()=>Array.from(latest.get('mood')?.[1]||[]);
})();`;
const server=spawn(path.join(bridgeRoot,'runtime','python.exe'),['-I','-B','-X','utf8',path.join(bridgeRoot,'server.py'),'--ephemeral','--port',String(port),'--root',root],{windowsHide:true,stdio:'ignore'});
let browser;
try {
 await waitFor(()=>json('/api/identity'),'bridge');
 collect.model=await json('/api/status');
 browser=await launch();
 const desktop=await browser.page(base+'/',1280,360,probe);
 await waitFor(()=>desktop.evaluate("document.querySelector('#sky')?.dataset.tidalRenderer==='webgl'"),'WebGL desktop');
 collect.initial=await desktop.evaluate("({canvas:[sky.width,sky.height],viewport:[innerWidth,innerHeight],closed:document.querySelector('#dock').hidden,title:document.title})");
 assert.equal(collect.initial.closed,true);
 await desktop.screenshot('desktop.png');
 for (const [kind,x,y] of [['splashes',470,305],['meteors',330,46]]) {
   await desktop.evaluate("window.__pixelResult=null;window.__pixelTest="+JSON.stringify(kind));
   await desktop.click(x,y);
   collect[kind]=await waitFor(()=>desktop.evaluate('window.__pixelResult'),kind+' native framebuffer change',6500);
 }
 const cc=await browser.page(base+'/control',1380,700);
 await waitFor(()=>cc.evaluate("!document.querySelector('#dock').hidden"),'controller opens dock');
 await cc.screenshot('controller.png');
 await cc.evaluate("document.querySelector('#tab-chat').click()");
 async function prompt(text) {
   await cc.evaluate("(()=>{const a=document.querySelector('#prompt');a.value="+JSON.stringify(text)+";a.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#message-form').requestSubmit()})()");
 }
 await prompt('海浪调到75%，雾调到10%');
 collect.state=await waitFor(async()=>{const o=await json('/api/state');return Math.abs(o.state.waves-.75)<.02 && Math.abs(o.state.mist-.1)<.02 && o;},'Chinese command persisted',10500);
 await waitFor(()=>cc.evaluate("!document.querySelector('#station-status').innerText.includes('正在')"),'stable controller status');
 await cc.screenshot('controller-in-use.png');
 await cc.send('Emulation.setDeviceMetricsOverride',{width:1920,height:540,deviceScaleFactor:1,mobile:false});
 await sleep(550);
 await cc.screenshot('controller-ultrawide.png');
 await desktop.bring();
 collect.desktopMood=await waitFor(async()=>{const mood=await desktop.evaluate('window.__sceneMood()');return Math.abs(mood[0]-.75)<.025 && Math.abs(mood[3]-.10)<.025 && mood;},'separate browser storage contexts synced',12500);
 await cc.bring();
 await cc.evaluate("document.querySelector('#tab-scene').click()");
 collect.controls=await cc.evaluate("Array.from(document.querySelectorAll('input[type=range]'),x=>({id:x.id,v:x.value,min:x.min,max:x.max}))");
 assert.equal(collect.controls.length,4);
 await cc.evaluate("(()=>{const el=document.querySelector('#warmth');el.value='83';el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}))})()");
 collect.sliderSync=await waitFor(async()=>{const o=await json('/api/state');return o.state.warmth===.83&&o.state.warmth;},'manual slider action');
 await cc.evaluate("document.querySelector('#tab-chat').click()");
 await prompt('你好，聊聊银河系的历史');
 await sleep(900);
 collect.chatText=await cc.evaluate("document.querySelector('#reply-list').innerText");
 collect.badge=await cc.evaluate("document.querySelector('#station-status').innerText");
 // Resize a foreground desktop view to the monitor's exact physical resolution.
 await desktop.bring();
 await desktop.send('Emulation.setDeviceMetricsOverride',{width:7680,height:2160,deviceScaleFactor:1,mobile:false});
 collect.native=await waitFor(()=>desktop.evaluate("sky.width===7680 && sky.height===2160 && [sky.width,sky.height,sky.dataset.tidalRenderer]"),'native 7680 desktop',7000);
 await desktop.send('Emulation.setDeviceMetricsOverride',{width:1280,height:360,deviceScaleFactor:1,mobile:false});
 const file=await browser.page(pathToFileURL(path.join(root,'index.html')).href+'?mode=control',1024,600);
 await waitFor(()=>file.evaluate("['webgl','canvas2d'].includes(sky.dataset.tidalRenderer)"),'local offline artwork');
 await file.evaluate("if(document.querySelector('#dock').hidden)document.querySelector('#open-dock').click();const a=document.querySelector('#prompt');a.value='来一颗流星';a.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#message-form').requestSubmit()");
 await sleep(400);
 collect.fileMode=await file.evaluate("({render:sky.dataset.tidalRenderer,status:document.querySelector('#station-status').innerText,chat:document.querySelector('#reply-list').innerText})");
 const twoD=await browser.page(pathToFileURL(path.join(root,'index.html')).href,1000,400,"(()=>{const f=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(t,...rest){return t.includes('webgl')?null:f.call(this,t,...rest);};})()");
 await waitFor(()=>twoD.evaluate("sky.dataset.tidalRenderer==='canvas2d'"),'2D fallback with no WebGL');
 await twoD.click(500,345);
 collect.noGL=await twoD.evaluate("({render:sky.dataset.tidalRenderer,w:sky.width,h:sky.height,pixel:Array.from(sky.getContext('2d').getImageData(420,120,1,1).data)})");
 collect.errors={desktop:desktop.errors,controller:cc.errors,file:file.errors,twoD:twoD.errors,network:[...desktop.issues,...cc.issues,...file.issues,...twoD.issues]};
 fs.writeFileSync(path.join(qa,'results.json'),JSON.stringify(collect,null,2));
 console.log(JSON.stringify(collect));
} catch(e) {
 console.error('QA FAILED',e.message);
 console.error('Partial:',JSON.stringify(collect));
 fs.writeFileSync(path.join(qa,'partial.json'), JSON.stringify(collect,null,2));process.exitCode=1;
} finally {
 if(browser) await browser.close();
 server.kill();
}
