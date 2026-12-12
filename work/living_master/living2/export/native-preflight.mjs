import fs from 'node:fs';import path from 'node:path';import http from 'node:http';import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../../pond-qa/cdp.mjs';
const dir=path.dirname(fileURLToPath(import.meta.url)),root=path.resolve(dir,'../../release-test');
const script=fs.readFileSync(path.join(dir,'capture-nv12.js'),'utf8');
let latest,first;
const server=http.createServer(async(q,r)=>{try{const u=new URL(q.url,'http://localhost');
 if(q.method==='POST'){
   let chunks=[];for await(const b of q)chunks.push(b);const data=Buffer.concat(chunks);
   if(u.pathname==='/reference-rgb'){fs.writeFileSync(path.join(dir,'probe-canvas.png'),data);r.writeHead(204);r.end();return;}
   const n=data.readUInt32LE(0);
   if(n===0xffffffff){latest=Buffer.from(data.subarray(4));first=Buffer.from(latest);fs.writeFileSync(path.join(dir,'probe-native.nv12'),first);}
   else {let cur=4+8*n;for(let j=0;j<n;j++){const off=data.readUInt32LE(4+j*8),len=data.readUInt32LE(8+j*8);data.copy(latest,off,cur,cur+len);cur+=len;}if(cur!==data.length)throw Error('truncated');}
   r.writeHead(204);r.end();return;
 }
 const p=path.resolve(root,decodeURIComponent(u.pathname).slice(1)||'index.html');
 if(!p.startsWith(root+path.sep)||!fs.existsSync(p)){r.writeHead(404);r.end();return;}
 r.setHeader('Content-Type',({'.js':'text/javascript','.html':'text/html','.png':'image/png','.jpg':'image/jpeg'})[path.extname(p)]||'application/octet-stream');fs.createReadStream(p).pipe(r);
}catch(e){r.writeHead(500);r.end(e.message)}});
let browser;try{
 await new Promise(ok=>server.listen(0,'127.0.0.1',ok));browser=await launch();const p=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
 await p.send('Network.disable');await waitFor(()=>p.evaluate('MizubeScene.ready'),'old scene for GPU benchmark',45000);
 await p.evaluate(script);console.log('renderer',await p.evaluate("window.cap=initNativeCapture(document.getElementById('scene'));cap.renderer"));
 await p.evaluate("(async()=>{MizubeScene.renderAt(0);const blob=await new Promise(ok=>document.getElementById('scene').toBlob(ok,'image/png'));return (await fetch('/reference-rgb',{method:'POST',body:blob})).ok})()");
 console.log(await p.evaluate(`(async()=>{
   const stats=[];for(let i=0;i<18;i++){
      const a=performance.now();MizubeScene.renderAt(i/120);const b=performance.now();
      const {data,readMs,packMs}=cap.packet();const c=performance.now();const reply=await fetch('/checkpoint',{method:'POST',body:data});
      if(!reply.ok)throw Error(await reply.text());stats.push([i,Math.round(b-a),Math.round(readMs),Math.round(packMs),Math.round(performance.now()-c),Math.round(data.size/1e6*100)/100]);}
   return stats;
 })()`));
}finally{if(browser)await browser.close();server.closeAllConnections();server.close();}
