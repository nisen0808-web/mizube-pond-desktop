import fs from 'node:fs';import path from 'node:path';import http from 'node:http';import {fileURLToPath,pathToFileURL} from 'node:url';import {launch} from '../../pond-qa/cdp.mjs';
const qa=path.dirname(fileURLToPath(import.meta.url)),dir=path.dirname(qa);
const srv=http.createServer((req,res)=>{const u=new URL(req.url,'http://localhost').pathname;const p=path.join(dir,decodeURIComponent(u)); if(!p.startsWith(dir+path.sep)||!fs.existsSync(p)){res.writeHead(404);res.end();return;}res.setHeader('Content-Type',p.endsWith('png')?'image/png':p.endsWith('jpg')?'image/jpeg':p.endsWith('js')?'text/javascript':'text/html');fs.createReadStream(p).pipe(res);});
await new Promise(ok=>srv.listen(0,'127.0.0.1',ok));const browser=await launch();
try{const p=await browser.page('http://127.0.0.1:'+srv.address().port+'/fishqa/test.html');const a=await p.evaluate('run()');console.log('browser: ',a.metrics);for(let i=0;i<a.frames.length;i++)fs.writeFileSync(path.join(qa,'movement-'+i+'.jpg'),Buffer.from(a.frames[i],'base64'));if(a.metrics[32].n!==0||a.metrics[7].n<5000)throw new Error('Invalid loop');
const file=await browser.page(pathToFileURL(path.join(qa,'test.html')).href); console.log('file:// load: '+await file.evaluate('PondFish.load(read).then(()=>true)'));
} finally{await browser.close();srv.close();}

