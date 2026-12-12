import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';
import {launch, waitFor} from '../pond-qa/cdp.mjs';

const input=path.resolve(process.argv[2]);
const file=path.join(path.dirname(input),'inline-host.html');
const child=fs.readFileSync(input,'utf8').replace('</body>',`<script>
const notify=(value)=>parent.postMessage({pondEmbedQA:value},'*');
const check=()=>{
 if(!window.PondScene?.ready){setTimeout(check,100);return;}
 try {
 document.querySelector('#menuToggle').click();
 const panel=!document.querySelector('#notebook').hidden;
 const totalBefore=PondScene.state.food;
 document.querySelector('#feed').click();
 const localResponse=PondScene.state.food>totalBefore;
 document.querySelector('#train').click();
 const rail=PondScene.state.rail;
 document.querySelector('#close').click();
 const values=performance.getEntriesByType('resource').map(e=>e.name).filter(x=>!x.startsWith('data:')&&!x.startsWith('blob:'));
 notify({panel,localResponse,cars:rail.carCount,unbundled:values,title:document.title,ui:document.querySelector('#feed').textContent,modelDisabled:document.querySelector('#model').disabled});
 }catch(e){notify({error:String(e)})}
};
setTimeout(check,120);
</script></body>`);
const raw=Buffer.from(child).toString('base64');
fs.writeFileSync(file,`<!doctype html><html><head><meta charset="utf-8"><style>*{box-sizing:border-box}body{margin:0}iframe{border:0;width:100vw;height:100vh}</style></head><body><iframe sandbox="allow-scripts"></iframe><script>addEventListener('message',e=>{if(e.data?.pondEmbedQA)window.recd=e.data.pondEmbedQA});const buf=Uint8Array.from(atob('${raw}'),c=>c.charCodeAt(0));document.querySelector('iframe').srcdoc=new TextDecoder().decode(buf)</script></body></html>`);
const browser=await launch();
try {
 const page=await browser.page(pathToFileURL(file).href,1600,450);
 const res=await waitFor(()=>page.evaluate('window.recd'),'sandbox game',20000);
 assert.equal(res.error,undefined);assert.ok(res.panel&&res.localResponse&&res.cars>0&&res.modelDisabled);
 console.log(JSON.stringify(res));
 const speculative=process.argv.includes('--draft')?res.unbundled.filter(p=>!/train-(?:blue|green|red)\.png$/.test(p)):res.unbundled;
 assert.equal(speculative.length,0,'network-free');
}finally{await browser.close();}
