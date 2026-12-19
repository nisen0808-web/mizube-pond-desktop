import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const base=path.dirname(fileURLToPath(import.meta.url));
const smoke=process.argv.includes('--smoke');
const probe=process.argv.includes('--probe-scene');
const root=path.resolve(base,smoke?'video-fixture':'../pkg');
const outputs=path.resolve(base,'../../../outputs');
const output=smoke||probe?path.join(base,probe?'scene-probe.mp4':'video-smoke.mp4'):path.join(outputs,'Mizube_Autoplay_7680x2160.mp4');
const part=output.replace(/\.mp4$/,'.working.mp4');
const duration=32,fps=24,frames=smoke||probe?4:duration*fps;
const ffmpeg='ffmpeg.exe';
const types={'.html':'text/html; charset=utf-8','.js':'application/javascript; charset=utf-8','.css':'text/css','.json':'application/json','.jpg':'image/jpeg','.jpeg':'image/jpeg','.webp':'image/webp','.png':'image/png','.gif':'image/gif','.svg':'image/svg+xml','.woff2':'font/woff2'};
if(!fs.existsSync(path.join(root,'index.html')))throw Error('Scene is not staged');
if(!smoke&&!probe&&fs.existsSync(output))throw Error('Final output already exists, preserving it.');
fs.mkdirSync(outputs,{recursive:true});
const encoder=spawn(ffmpeg,['-nostdin','-hide_banner','-loglevel','error','-y',
  '-f','image2pipe','-framerate',String(fps),'-c:v','mjpeg','-i','pipe:0','-an',
  '-vf','scale=in_range=pc:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709:flags=bicubic,format=yuv420p,setsar=1',
  '-c:v','hevc_nvenc','-preset','p5','-tune','hq','-rc','vbr','-cq','18','-b:v','0','-g','96',
  '-tag:v','hvc1','-color_range','tv','-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709',
  '-movflags','+faststart',part],{windowsHide:true,stdio:['pipe','ignore','pipe']});
let encLog='',encFailed=null;
encoder.stderr.on('data',d=>{encLog=(encLog+d).slice(-5000);});
encoder.stdin.on('error',e=>encFailed=e);
const encDone=new Promise((resolve,reject)=>{encoder.on('error',e=>{encFailed=e;reject(e);});encoder.on('close',c=>{if(c===0)resolve();else {encFailed=Error('FFmpeg exit '+c+' '+encLog);reject(encFailed);}})});
encDone.catch(()=>{});
let next=0;
const server=http.createServer(async (req,res)=>{
  try {
    const url=new URL(req.url,'http://localhost');
    if(req.method==='POST'&&url.pathname==='/output-frame'){
      if(encFailed||encoder.stdin.destroyed)throw Error('Encoder closed '+encLog);
      if(Number(url.searchParams.get('n'))!==next||next>=frames)throw Error('Unordered frame '+url.search);
      const chunks=[];let len=0;for await(const b of req){len+=b.length;if(len>30_000_000)throw Error('Invalid frame size');chunks.push(b);}
      const buf=Buffer.concat(chunks,len);
      if(buf.length<2048||buf.readUInt16BE(0)!==0xffd8||buf.readUInt16BE(buf.length-2)!==0xffd9)throw Error('Corrupt JPEG frame');
      await new Promise((ok,bad)=>encoder.stdin.write(buf,e=>e?bad(e):ok()));
      next++;res.writeHead(204);res.end();return;
    }
    if(req.method!=='GET')throw Error('Unexpected request');
    const rel=decodeURIComponent(url.pathname).slice(1)||'index.html';
    const p=path.resolve(root,rel);
    if(!p.startsWith(root+path.sep)||!fs.existsSync(p)||!fs.statSync(p).isFile()){res.writeHead(404);res.end();return;}
    res.writeHead(200,{'Content-Type':types[path.extname(p).toLowerCase()]||'application/octet-stream','Content-Length':fs.statSync(p).size});
    fs.createReadStream(p).pipe(res);
  } catch(e){res.writeHead(500);res.end(e.message);}
});
let browser;
try {
  await new Promise((ok,bad)=>{server.once('error',bad);server.listen(0,'127.0.0.1',ok);});
  browser=await launch();
  const page=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
  await waitFor(()=>page.evaluate('window.MizubeScene?.ready === true'), 'first rendered scene '+root,50000);
  const info=await page.evaluate("(()=>{const c=document.getElementById('scene');return {w:c.width,h:c.height,dpr:devicePixelRatio,fn:typeof MizubeScene.renderAt}})()");
  if(info.w!==7680||info.h!==2160||info.fn!=='function')throw Error('Unexpected capture layout '+JSON.stringify(info));
  console.log('Starting verified capture',JSON.stringify(info),'total',frames);
  const t0=Date.now();
  for(let start=0;start<frames;start+=12){
    const stop=Math.min(start+12,frames);
    const value=await page.evaluate(`(async()=>{
      const canvas=document.getElementById('scene');
      for(let i=${start};i<${stop};i++){
        await window.MizubeScene.renderAt(i/${fps});
        const jpg=await new Promise(ok=>canvas.toBlob(ok,'image/jpeg',.94));
        if(!jpg)throw Error('Browser failed to capture frame '+i);
        const res=await fetch('/output-frame?n='+i,{method:'POST',headers:{'Content-Type':'image/jpeg'},body:jpg});
        if(!res.ok)throw Error(await res.text());
      }
      return ${stop};
    })()`);
    if(value!==next)throw Error('Encoder acknowledgment mismatch.');
    const secs=(Date.now()-t0)/1000;
    console.log(next+'/'+frames+' frames; '+secs.toFixed(1)+'s elapsed; '+(next/secs).toFixed(1)+' frames/s');
  }
  if(page.errors.length)throw Error('Scene error '+page.errors.join('; '));
  const issues=page.issues.filter(([_,url])=>!url.endsWith('/favicon.ico'));
  if(issues.length)throw Error('Asset errors '+JSON.stringify(issues));
  encoder.stdin.end();await encDone;
  if(next!==frames)throw Error('Incomplete render');
  fs.renameSync(part,output);
  console.log('Complete',output,fs.statSync(output).size);
} finally {
  if(browser)await browser.close();
  server.close();server.closeAllConnections();
  if(encoder.exitCode===null)encoder.kill();
}
