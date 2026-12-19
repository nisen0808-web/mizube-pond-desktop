import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';
const root=path.dirname(fileURLToPath(import.meta.url)),base=path.join(root,'stage'),out=path.join(root,'inspection');
fs.mkdirSync(out,{recursive:true});
const type={'.html':'text/html','.js':'text/javascript','.png':'image/png','.webp':'image/webp','.json':'application/json'};
const server=http.createServer((req,res)=>{
  const name=path.resolve(base,'.'+decodeURIComponent((req.url||'/').split('?')[0]));
  if(!name.startsWith(base+path.sep)||!fs.existsSync(name)){res.writeHead(404);res.end();return;}
  res.writeHead(200,{'Content-type':type[path.extname(name)]||'application/octet-stream'});fs.createReadStream(name).pipe(res);
});
await new Promise(ok=>server.listen(0,'127.0.0.1',ok));
const browser=await launch();
try{
  const page=await browser.page('http://127.0.0.1:'+server.address().port+'/index.html?capture=1',2560,720);
  await waitFor(()=>page.evaluate('window.MizubeScene?.ready||window.MizubeScene?.error'),'rendered',40000);
  const error=await page.evaluate('MizubeScene.error||null');if(error)throw Error(error);
  for(const [i,t] of [0,1,3,6,9.5,11,13,15.3,17.2,19.2,22.5,26,31+119/120,32].entries()){
    const data=await page.evaluate('(()=>{MizubeScene.renderAt('+t+');return document.getElementById("scene").toDataURL("image/png").split(",")[1]})()');
    fs.writeFileSync(path.join(out,'frame-'+String(i).padStart(2,'0')+'.png'),Buffer.from(data,'base64'));
  }
  console.log('Errors:',page.errors,'assets:',page.issues,'water:',await page.evaluate('PondFlow.renderer'));
  if(page.errors.length||page.issues.length)throw Error('Scene verification failed');
}finally{await browser.close();server.closeAllConnections();server.close();}
