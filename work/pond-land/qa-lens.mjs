import {launch} from '../interactive-qa/cdp.mjs';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
const root=path.resolve('pond/src');
const shell=fs.readFileSync(path.join(root,'index.html'),'utf8').replace(/<script[^>]*>[\s\S]*?<\/script>/gi,'').replace('</body>',`
  <script src="habitat.js"></script><script src="life.js"></script><script src="fauna.js"></script><script src="microscope.js"></script><script>
  window.world=PondLife.create({seed:123,habitat:PondHabitat}); const H=document.getElementById('chrome');H.hidden=true;
  const local=PondFauna; window.drawn=[];window.PondFauna={...local,micro(...args){local.micro(...args);drawn.push({x:args[2],y:args[3],id:args[7]});}};
  window.lens=PondLens.create(()=>world);lens.open(.50,.47);</script></body>`);
const svc=http.createServer((req,res)=>{if(req.url==='/'){res.setHeader('content-type','text/html;charset=utf-8');return res.end(shell);}
 const file=path.join(root,req.url);if(!fs.existsSync(file)){res.statusCode=404;return res.end();}
 res.setHeader('content-type',file.endsWith('.css')?'text/css':file.endsWith('.js')?'text/javascript':'image/webp');res.end(fs.readFileSync(file));});
await new Promise(done=>svc.listen(0,'127.0.0.1',done));const b=await launch();
try{
 const p=await b.page('http://127.0.0.1:'+svc.address().port,1300,780);
 const data=await p.evaluate(`(()=>{drawn.length=0;lens.draw(3);let item=drawn[0],box=document.getElementById('micro-canvas').getBoundingClientRect();return {n:drawn.length,item,x:box.left+item.x,y:box.top+item.y}})()`);
 await p.click(data.x,data.y);
 const label=await p.evaluate(`document.getElementById('micro-detail').textContent`);
 if(!label.includes('#'+data.item.id))throw Error(label+' did not select '+data.item.id);
 const img=await p.send('Page.captureScreenshot',{format:'jpeg',quality:93,fromSurface:true});fs.writeFileSync('work/pond-land/microscope.jpg',Buffer.from(img.data,'base64'));
 const result=await p.evaluate(`(()=>{const first=document.getElementById('micro-summary').textContent;
 world.setControls({speed:60});for(let i=0;i<200;i++)world.step(.25);lens.draw(5);
 const after=document.getElementById('micro-summary').textContent;world.microbes.splice(0);lens.draw(6);
 const empty=document.getElementById('micro-summary').textContent;document.getElementById('close-micro').click();
 return {first,after,empty,closed:!lens.isOpen};})()`);
 if(!result.closed||!result.empty.includes('暂时没有'))throw Error(JSON.stringify(result));
 console.log(data.n,data.item.id,label,JSON.stringify(result),p.errors);
 if(p.errors.length)throw Error(p.errors.join(' '));
}finally{await b.close();svc.close();}
