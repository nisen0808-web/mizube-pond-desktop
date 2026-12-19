import fs from 'node:fs';
import http from 'node:http';
import crypto from 'node:crypto';
import path from 'node:path';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const here=path.dirname(fileURLToPath(import.meta.url));
const scene=path.resolve(here,'../release-test');
const target=path.resolve(here,'../../../outputs/Mizube_Smooth_7680x2160_60fps.mp4');
const working=path.join(here,'render.working.mp4');
const ffmpeg='ffmpeg.exe';
const fps=60,frames=32*fps,chunk=120,batch=3;
const formats={'.html':'text/html; charset=utf-8','.js':'application/javascript','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp','.css':'text/css','.json':'application/json'};
const sourceKey=crypto.createHash('sha256').update('native-60fps-32s-1920frames-q94-v1');
function identify(dir) {
  for(const f of fs.readdirSync(dir,{withFileTypes:true}).sort((a,b)=>a.name.localeCompare(b.name))){
    const p=path.join(dir,f.name);
    if(f.isDirectory())identify(p);else if(formats[path.extname(p)]){sourceKey.update(path.relative(scene,p));sourceKey.update(fs.readFileSync(p));}
  }
}
identify(scene);
const store=path.join(here,'frames-'+sourceKey.digest('hex').slice(0,16));
fs.mkdirSync(store,{recursive:true});
const name=n=>path.join(store,String(n).padStart(4,'0')+'.jpg');
const delay=ms=>new Promise(ok=>setTimeout(ok,ms));
function commit(n,data){
  if(data.length<4096||data.readUInt16BE(0)!==0xffd8||data.readUInt16BE(data.length-2)!==0xffd9)throw Error('Invalid JPEG '+n);
  fs.writeFileSync(name(n)+'.tmp',data);fs.renameSync(name(n)+'.tmp',name(n));
}
const server=http.createServer(async(req,res)=>{
  try{
    const u=new URL(req.url,'http://localhost');
    if(req.method==='POST'&&u.pathname==='/frame'){
      const n=Number(u.searchParams.get('n'));
      if(!Number.isInteger(n)||n<0||n>=frames)throw Error('Bad index');
      const parts=[];let len=0;
      for await(const b of req){len+=b.length;if(len>32e6)throw Error('Frame too big');parts.push(b);}
      if(!fs.existsSync(name(n)))commit(n,Buffer.concat(parts,len));
      res.writeHead(204);res.end();return;
    }
    const p=path.resolve(scene,decodeURIComponent(u.pathname).slice(1)||'index.html');
    if(req.method!=='GET'||!p.startsWith(scene+path.sep)||!fs.existsSync(p)||!fs.statSync(p).isFile()){res.writeHead(404);res.end();return;}
    res.writeHead(200,{'Content-Type':formats[path.extname(p)]||'application/octet-stream','Content-Length':fs.statSync(p).size});
    fs.createReadStream(p).pipe(res);
  }catch(e){try{res.writeHead(500);res.end(e.message);}catch{}}
});
let browser, encoder, abort=false;
async function open(){
  browser=await launch();
  const page=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
  await page.send('Network.disable');
  await waitFor(()=>page.evaluate('window.MizubeScene?.ready===true && document.getElementById("scene").width===7680 && document.getElementById("scene").height===2160'),'native frame',45000);
  return page;
}
async function render() {
  let n=0,errors=0;
  while(n<frames){
    if(abort)throw Error('Capture cancelled');
    if(fs.existsSync(name(n))){n++;continue;}
    try{
      const page=await open(), limit=Math.min(n+chunk,frames);
      for(;n<limit;){
        if(abort)throw Error('Capture cancelled');
        let indices=[];for(let x=n;x<Math.min(n+batch,limit);x++)if(!fs.existsSync(name(x)))indices.push(x);
        if(indices.length) {
          try {
            await page.evaluate(`(async()=>{const c=document.getElementById('scene'),writes=[];for(const i of ${JSON.stringify(indices)}){MizubeScene.renderAt(i/60);writes.push(new Promise(ok=>c.toBlob(ok,'image/jpeg',.94)).then(async b=>{if(!b)throw Error('Null JPEG');const r=await fetch('/frame?n='+i,{method:'POST',body:b});if(!r.ok)throw Error(await r.text());}));}await Promise.all(writes);return true;})()`);
          } catch(e) {
            for(const i of indices)if(!fs.existsSync(name(i))){
              await delay(80);
              const data=await page.evaluate(`(()=>{MizubeScene.renderAt(${i}/60);return document.getElementById('scene').toDataURL('image/jpeg',.94)})()`);
              commit(i,Buffer.from(data.split(',')[1],'base64'));
            }
          }
        }
        n=Math.min(limit,n+batch);errors=0;
        if(n%60===0||n===frames)console.log(new Date().toISOString(),n,'/'+frames,'frames drawn at i/60');
      }
    }catch(e){if(++errors>=3||abort)throw e;console.log('Resuming capture at',n,e.message);await delay(errors*400);}
    finally{if(browser){await browser.close().catch(()=>{});browser=null;}}
  }
}
async function encode(){
  const args=['-y','-nostdin','-hide_banner','-v','error','-f','image2pipe','-framerate','60','-c:v','mjpeg','-i','pipe:0','-frames:v',String(frames),'-an',
    '-vf','scale=in_range=pc:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709:flags=bicubic,format=yuv420p,setsar=1','-c:v','hevc_nvenc','-preset','p5','-tune','hq','-rc','vbr','-b:v','30M','-maxrate','43M','-bufsize','32M','-g','120','-bf','3',
    '-color_range','tv','-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709','-tag:v','hvc1','-movflags','+faststart',working];
  encoder=spawn(ffmpeg,args,{stdio:['pipe','ignore','inherit'],windowsHide:true});
  let fault;
  encoder.stdin.on('error',e=>fault=e);
  const done=new Promise((ok,bad)=>{encoder.on('error',e=>{fault=e;bad(e)});encoder.on('close',code=>code===0?ok():bad(fault=Error('FFmpeg exit '+code)));});
  done.catch(()=>{});
  for(let n=0;n<frames;n++){
    while(!fs.existsSync(name(n))){
      if(abort||fault)throw fault||Error('Encoder cancelled');
      await delay(85);
    }
    if(fault)throw fault;
    const frame=await fs.promises.readFile(name(n));
    await new Promise((ok,bad)=>encoder.stdin.write(frame,e=>e?bad(e):ok()));
  }
  encoder.stdin.end();await done;fs.renameSync(working,target);
}
try{
  if(fs.existsSync(target))throw Error('Final target already exists.');
  await new Promise(ok=>server.listen(0,'127.0.0.1',ok));
  await Promise.all([render(),encode()]);
  console.log('FINAL',target,fs.statSync(target).size);
}finally{
  abort=true;server.closeAllConnections();server.close();
  if(browser)await browser.close().catch(()=>{});
  if(encoder&&encoder.exitCode===null)encoder.kill();
}
