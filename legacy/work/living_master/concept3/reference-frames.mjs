import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {pipeline} from 'node:stream/promises';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const dir=path.dirname(fileURLToPath(import.meta.url));
const stage=path.resolve(dir,'../living2/stage');
const frames=new Map([['meadow-0550',5.5],['meadow-1025',10.25]]);
const media={'.html':'text/html','.js':'text/javascript','.png':'image/png','.webp':'image/webp'};
const server=http.createServer(async(req,res)=>{
  try{
    const url=new URL(req.url,'http://localhost');
    if(req.method==='POST'&&url.pathname==='/reference'){
      const name=url.searchParams.get('name');
      if(!frames.has(name))throw Error('Unknown reference');
      const file=path.join(dir,name+'.png');
      await pipeline(req,fs.createWriteStream(file+'.tmp'));
      fs.renameSync(file+'.tmp',file);res.writeHead(204);res.end();return;
    }
    const file=path.resolve(stage,decodeURIComponent(url.pathname).slice(1)||'index.html');
    if(!file.startsWith(stage+path.sep)||!fs.existsSync(file)){res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type',media[path.extname(file)]||'application/octet-stream');
    await pipeline(fs.createReadStream(file),res);
  }catch(e){if(!res.headersSent)res.writeHead(500);res.end(e.message);}
});
let browser;
try{
  await new Promise(ok=>server.listen(0,'127.0.0.1',ok));
  browser=await launch();
  const p=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
  await p.send('Network.disable');
  await waitFor(()=>p.evaluate('MizubeScene.ready && document.getElementById("scene").width===7680'),'original art',65000);
  await p.evaluate(`(async()=>{
    const meadow=new Image();meadow.src='mammals/rabbit/grass.png';await meadow.decode();
    PondGrazingHare.draw=(ctx)=>ctx.drawImage(meadow,2856,3298);
    const drawRail=RailPass.draw;
    // At 28.0s the train, its reflection and warning lights have cleared the scene; the gate is up.
    RailPass.draw=(ctx)=>drawRail(ctx,28.0);
  })()`);
  for(const [name,time] of frames){
    await p.evaluate(`(async()=>{
      MizubeScene.renderAt(${time});
      const c=document.getElementById('scene');
      const b=await new Promise(ok=>c.toBlob(ok,'image/png'));
      const out=await fetch('/reference?name=${name}',{method:'POST',body:b});
      if(!out.ok)throw Error(await out.text());
    })()`);
    console.log(name, time, fs.statSync(path.join(dir,name+'.png')).size);
  }
  if(p.errors.length||p.issues.length)throw Error(JSON.stringify({errors:p.errors,issues:p.issues}));
}finally{if(browser)await browser.close();server.closeAllConnections();server.close();}
