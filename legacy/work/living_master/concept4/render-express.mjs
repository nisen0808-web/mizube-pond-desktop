// Composite the two stills from the approved artwork and distinct six-car rail sprites.
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import {pipeline} from 'node:stream/promises';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const dir=path.dirname(fileURLToPath(import.meta.url));
const stage=path.resolve(dir,'../living2/stage');
const swimmers=path.resolve(dir,'../concept3/swimmers');
const assets=path.join(dir,'assets');
const media={'.html':'text/html','.js':'text/javascript','.png':'image/png','.webp':'image/webp','.json':'application/json'};
const output=new Map(['blue','red'].map(k=>['/save/'+k,path.join(dir,`shot-express-${k}.png`)]));
const served=[['/swimmers/',swimmers],['/assets/',assets],['/',stage]];
const server=http.createServer(async(req,res)=>{
  try{
    const uri=decodeURIComponent(new URL(req.url,'http://127.0.0.1').pathname);
    if(req.method==='POST'&&output.has(uri)){
      const target=output.get(uri);
      await pipeline(req,fs.createWriteStream(target+'.tmp'));
      fs.renameSync(target+'.tmp',target);res.writeHead(204);res.end();return;
    }
    const [prefix,base]=served.find(([pre])=>uri.startsWith(pre));
    const file=path.resolve(base,uri.slice(prefix.length)||'index.html');
    if(req.method!=='GET'||!file.startsWith(base+path.sep)||!fs.existsSync(file)){res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type',media[path.extname(file)]||'application/octet-stream');
    await pipeline(fs.createReadStream(file),res);
  }catch(err){if(!res.headersSent)res.writeHead(500);res.end(err.message);}
});
let browser;
try{
  for(const k of ['blue','red'])for(const tail of ['','-water']){
    if(!fs.existsSync(path.join(assets,`express-${k}${tail}.png`)))throw Error('Awaiting asset express-'+k+tail+'.png');
  }
  await new Promise(ok=>server.listen(0,'127.0.0.1',ok));
  browser=await launch();
  const page=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',7680,2160);
  await page.send('Network.disable');
  await waitFor(()=>page.evaluate('window.MizubeScene?.ready || window.MizubeScene?.error'),'scene ready',65000);
  const cfg=JSON.parse(fs.readFileSync(path.join(dir,'layout.json'),'utf8'));
  const script=fs.readFileSync(path.join(dir,'express-canvas.js'),'utf8');
  const facts=await page.evaluate(`(${script})(${JSON.stringify(cfg)})`);
  if(page.errors.length||page.issues.length)throw Error(JSON.stringify({errors:page.errors,issues:page.issues}));
  fs.writeFileSync(path.join(dir,'rendered-placements.json'),JSON.stringify(facts,null,2));
  console.log(facts);
}finally{if(browser)await browser.close();server.closeAllConnections();server.close();}
