import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import {fileURLToPath} from 'node:url';
import {launch} from '../../../pond-qa/cdp.mjs';
const here=path.dirname(fileURLToPath(import.meta.url));
const root=path.dirname(here);
const mime={'.webp':'image/webp','.jpg':'image/jpeg','.png':'image/png','.js':'text/javascript','.html':'text/html'};
const server=http.createServer((req,res)=>{
 const file=path.join(root,decodeURIComponent(new URL(req.url,'http://localhost').pathname));
 if(!file.startsWith(root)||!fs.existsSync(file)){res.writeHead(404);res.end();return;}
 res.writeHead(200,{'Content-Type':mime[path.extname(file)]||'application/octet-stream'});fs.createReadStream(file).pipe(res);
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));
const browser=await launch();
try {
 const page=await browser.page('http://127.0.0.1:'+server.address().port+'/canopyqa/check.html',1200,680);
 await page.evaluate('window.qaReady');
 for(const [name,time,close] of [['overview-a',0,false],['overview-b',5.5,false],['overview-c',17.6,false],['loop',32,false],['initial',0,true],['jump',7.40,true],['land',9.64,true],['wings',17.57,true],['back',25,true]]){
   const jpeg=await page.evaluate('shot('+time+','+close+')');
   fs.writeFileSync(path.join(here,name+'.jpg'),Buffer.from(jpeg.split(',')[1],'base64'));
 }
 console.log(JSON.stringify({errors:page.errors,missing:page.issues,sameLoop:fs.readFileSync(path.join(here,'overview-a.jpg')).equals(fs.readFileSync(path.join(here,'loop.jpg')))}));
} finally {await browser.close();server.close();}
