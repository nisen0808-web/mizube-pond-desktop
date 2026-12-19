import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {pipeline} from 'node:stream/promises';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const dir=path.dirname(fileURLToPath(import.meta.url));
const stage=path.resolve(dir,'../living2/stage');
const output=path.resolve(dir,'../../../outputs/Mizube_Passing_Trains_Study.png');
const files={blue:path.join(dir,'shot-blue.png'),red:path.join(dir,'shot-red.png'),poster:output,small:path.join(dir,'board-check.jpg')};
const mime={'.html':'text/html','.png':'image/png','.js':'text/javascript','.jpg':'image/jpeg'};
const server=http.createServer(async(req,res)=>{
  try {
    const uri=decodeURIComponent(new URL(req.url,'http://x').pathname);
    if(req.method==='POST' && uri.startsWith('/save/') && files[uri.slice(6)]) {
      const name=files[uri.slice(6)];await pipeline(req,fs.createWriteStream(name+'.tmp'));
      fs.renameSync(name+'.tmp',name);res.writeHead(201);res.end();return;
    }
    const base=uri.startsWith('/ref/')?dir:stage;
    const file=path.resolve(base,uri.replace(/^\/(ref\/)?/,'')||'index.html');
    if(!file.startsWith(base+path.sep)||!fs.existsSync(file)){res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type',mime[path.extname(file)]||'application/octet-stream');
    await pipeline(fs.createReadStream(file),res);
  }catch(e){if(!res.headersSent)res.writeHead(500);res.end(String(e));}
});
let browser;
try {
  await new Promise(ok=>server.listen(0,'127.0.0.1',ok));browser=await launch();
  const page=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
  await page.send('Network.disable');
  await waitFor(()=>page.evaluate('window.MizubeScene?.ready || window.MizubeScene?.error'),'scene',65000);
  const script=fs.readFileSync(path.join(dir,'still-canvas.js'),'utf8');
  const info=await page.evaluate(script);
  console.log(JSON.stringify(info));if(page.errors.length||page.issues.length)throw Error(JSON.stringify([page.errors,page.issues]));
}finally{if(browser)await browser.close();server.closeAllConnections();server.close();}
