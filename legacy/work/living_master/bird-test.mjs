import fs from 'node:fs';import path from 'node:path';import http from 'node:http';import {fileURLToPath,pathToFileURL} from 'node:url';import {launch,waitFor} from '../pond-qa/cdp.mjs';
const dir=path.dirname(fileURLToPath(import.meta.url));
const srv=http.createServer((req,res)=>{
 const pathname=new URL(req.url,'http://localhost').pathname; const p=path.join(dir,decodeURIComponent(pathname));
 if(!p.startsWith(dir+path.sep)||!fs.existsSync(p)){res.writeHead(404);res.end();return;}
 res.setHeader('Content-Type',p.endsWith('png')?'image/png':p.endsWith('js')?'text/javascript':'text/html');fs.createReadStream(p).pipe(res);
});
await new Promise(ok=>srv.listen(0,'127.0.0.1',ok));
const browser=await launch();
try{
 const p=await browser.page('http://127.0.0.1:'+srv.address().port+'/bird-test.html');
 const audit=await waitFor(()=>p.evaluate('document.querySelector("pre")?.textContent!=="working" && document.querySelector("pre")?.textContent'));
 console.log('browser test: '+audit);let a=JSON.parse(audit);if(a.loop.n!==0||a.natural.large>300||a.t7.large<2500)process.exitCode=1;
 const file=await browser.page(pathToFileURL(path.join(dir,'bird-test.html')).href);
 const loaded=await file.evaluate('Promise.all([PondBirds.load(url=>new Promise((ok,no)=>{const i=new Image();i.onload=()=>ok(i);i.onerror=no;i.src=url})),Promise.resolve()]).then(()=>true)');
 console.log('file:// sources loaded: '+loaded);
} finally {await browser.close();srv.close();}

