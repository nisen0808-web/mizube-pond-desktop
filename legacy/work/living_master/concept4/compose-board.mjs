import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {pipeline} from 'node:stream/promises';
import {fileURLToPath} from 'node:url';
import {launch} from '../../pond-qa/cdp.mjs';

const dir=path.dirname(fileURLToPath(import.meta.url));
const prev=path.resolve(dir,'../concept3');
const routes=new Map([
  ['/local-blue',path.join(prev,'shot-blue.png')],
  ['/local-red',path.join(prev,'shot-red.png')],
  ['/express-blue',path.join(dir,'shot-express-blue.png')],
  ['/express-red',path.join(dir,'shot-express-red.png')]
]);
const outputs=new Map([
  ['/final',path.resolve(dir,'../../../outputs/Mizube_Four_Trains_Storyboard.png')],
  ['/preview',path.join(dir,'board-preview.jpg')]
]);
const layoutCheck=process.argv.includes('--check-layout');
if(layoutCheck){
  routes.set('/express-blue',path.join(prev,'meadow-0550.png'));
  routes.set('/express-red',path.join(prev,'meadow-1025.png'));
  outputs.set('/preview',path.join(dir,'layout-check.jpg'));
}
const s=http.createServer(async(req,res)=>{
  try {
    if(req.method==='POST'&&outputs.has(req.url)){
      const dest=outputs.get(req.url);await pipeline(req,fs.createWriteStream(dest+'.partial'));
      fs.renameSync(dest+'.partial',dest);res.writeHead(201);res.end();return;
    }
    if(req.url==='/'){
      res.writeHead(200,{'Content-Type':'text/html; charset=utf-8'});res.end('<!doctype html><meta charset="UTF-8"><link rel="icon" href="data:,"><title>池畔列车</title>');return;
    }
    const f=routes.get(req.url);
    if(!f||!fs.existsSync(f)){res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type','image/png');await pipeline(fs.createReadStream(f),res);
  }catch(e){if(!res.headersSent)res.writeHead(500);res.end(String(e));}
});
let browser;
try{
  await new Promise(ok=>s.listen(0,'127.0.0.1',ok));browser=await launch();
  const page=await browser.page('http://127.0.0.1:'+s.address().port+'/',1200,675);
  await page.send('Network.disable');
  await page.evaluate('window.layoutCheck='+JSON.stringify(layoutCheck));
  const out=await page.evaluate(fs.readFileSync(path.join(dir,'board-canvas.js'),'utf8'));
  if(page.errors.length||page.issues.length)throw Error(JSON.stringify([page.errors,page.issues]));console.log(JSON.stringify(out));
}finally{if(browser)await browser.close();s.closeAllConnections();s.close();}
