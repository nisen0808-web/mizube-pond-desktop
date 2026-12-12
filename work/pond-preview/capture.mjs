import {launch} from '../interactive-qa/cdp.mjs';
import {pathToFileURL} from 'node:url';
import path from 'node:path';
import fs from 'node:fs';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
const base=path.resolve('work/pond-preview'), W=1600,H=450,fps=20,seconds=16;
const output=path.resolve('outputs/Willow_Pond_Preview.mp4');
const ff='ffmpeg.exe';
const clock=`(()=>{
 const pending=new Map();let clock=1000,next=1;
 Object.defineProperty(performance,'now',{value:()=>clock});
 window.requestAnimationFrame=f=>{const k=next++;pending.set(k,f);return k};
 window.cancelAnimationFrame=k=>pending.delete(k);
 window.advance=d=>{clock+=d;const calls=[...pending.values()];pending.clear();for(const f of calls)f(clock);};
})();`;
const driver=await launch();let ffmpeg;
try{
 const page=await driver.page(pathToFileURL(path.resolve('outputs/Willow_Pond_Try.html')).href,W,H,clock);
 await page.evaluate('PondFauna.ready()');
 await page.evaluate(`(()=>{document.querySelector('#season').value='spring';document.querySelector('#season').dispatchEvent(new Event('change'));document.querySelector('#weather').value='clear';document.querySelector('#weather').dispatchEvent(new Event('change'));})();`);
 await page.evaluate(`(async()=>{for(let k=0;k<41;k++){advance(200);await Promise.resolve()}})()`);
 const set=async(id,value)=>page.evaluate(`(()=>{const el=document.getElementById(${JSON.stringify(id)});el.value=${JSON.stringify(value)};el.dispatchEvent(new Event('change'))})()`);
 const btn=async id=>page.evaluate(`document.getElementById(${JSON.stringify(id)}).click()`);
 const clickPond=async(x,y)=>page.click(x*W,y*H);
 const log=fs.openSync(path.join(base,'encode.log'),'w');
 ffmpeg=spawn(ff,['-y','-v','error','-f','image2pipe','-c:v','mjpeg','-framerate',String(fps),'-i','pipe:0','-an','-c:v','libx264','-preset','veryfast','-crf','19','-pix_fmt','yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-movflags','+faststart',output],{windowsHide:true,stdio:['pipe','ignore',log]});
 ffmpeg.stdin.on('error',()=>{});
 const verification={};
 for(let i=0;i<fps*seconds;i++){
   if(i===31)await btn('tool-feed');
   if(i===40)await clickPond(.49,.53);
   if(i===55)await clickPond(.48,.55);
   if(i===f(4.5))await btn('tool-observe');
   if(i===f(4.9))await btn('journal');
   if(i===f(5.3))await btn('tab-climate');
   if(i===f(5.7))await set('season','autumn');
   if(i===f(6.15))await set('weather','storm');
   if(i===f(6.85))await btn('close-panel');
   if(i===f(10.8))await btn('tool-micro');
   if(i===f(11.15)){
     const point=await page.evaluate(`(()=>{let best=[.56,.51],score=0;for(const a of PondApp.world.microbes){if(a.x<.23||a.x>.78||a.y<.30||a.y>.72)continue;let d=PondApp.world.microbes.filter(b=>Math.hypot((b.x-a.x)*32/9,b.y-a.y)<.28);let rank=new Set(d.map(x=>x.species)).size*100+d.length;if(rank>score){score=rank;best=[a.x,a.y]}}return best})()`);
     await clickPond(...point);
   }
   if(i===f(13.0)){
     await page.evaluate(`(()=>{const c=document.getElementById('micro-canvas');c.focus();c.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',bubbles:true}))})()`);
   }
   await page.evaluate('advance(50)');
   if([0,43,136,184,226,266,319].includes(i)){
     verification[i]=await page.evaluate(`({climate:PondApp.world.climate.weather,season:PondApp.world.climate.season,food:PondApp.world.food.length,mode:PondApp.mode,micro:!document.querySelector('#microscope').hidden,detail:document.querySelector('#micro-detail').textContent})`);
   }
   const jpg=await page.send('Page.captureScreenshot',{format:'jpeg',quality:91,fromSurface:true,optimizeForSpeed:true});
   const frame=Buffer.from(jpg.data,'base64');
   if([0,43,148,185,226,267].includes(i))fs.writeFileSync(path.join(base,'f'+i+'.jpg'),frame);
   if(!ffmpeg.stdin.write(frame))await once(ffmpeg.stdin,'drain');
   if(i%40===0)console.log(i+'/320');
 }
 ffmpeg.stdin.end();const [code]=await once(ffmpeg,'close');if(code!==0)throw Error('ffmpeg exit '+code);
 console.log(JSON.stringify({verification,errors:page.errors,issues:page.issues}));
 if(page.errors.length||verification[43].food<1||!verification[266].micro||verification[184].climate!=='storm')throw Error('Record failed validation');
}finally{if(ffmpeg&&ffmpeg.exitCode===null)ffmpeg.kill();await driver.close();}
function f(s){return Math.round(s*fps);}
