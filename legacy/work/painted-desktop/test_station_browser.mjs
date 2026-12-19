import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import path from 'node:path';
import {launch,waitFor} from '../pond-qa/cdp.mjs';
const [folder, endpoint, key]=process.argv.slice(2);
const browser=await launch();
try {
  const page=await browser.page(pathToFileURL(path.join(folder,'index.html')).href,1024,380);
  const initial=await page.evaluate("PondAssistant.connected");
  if (initial!==false) throw Error("Bridge automatically connected");
  const direct=await page.evaluate("PondAssistant.ask('让季节变成秋天',{turtles:2}).then(x=>x.action+':'+x.value).catch(e=>'BLOCKED '+e.message)");
  console.log('DIRECT FILE ORIGIN:',direct);
  await page.evaluate("window.got=[]; PondAssistant.connect(x=>got.push(x)).then(()=>true)");
  const response=await fetch(endpoint+'/api/ask',{method:'POST',headers:{'Content-Type':'application/json','X-Pond-Key':key},
     body:JSON.stringify({message:'换成秋天',broadcast:true})});
  if(!response.ok) throw Error('relay failed '+response.status);
  await waitFor(()=>page.evaluate("got.length===1 && got[0].value==='autumn'"),'desktop got station command',7000);
  await new Promise(resolve=>setTimeout(resolve,1700));
  if(!await page.evaluate("got.length===1")) throw Error('duplicate command');
  await page.evaluate("PondAssistant.disconnect()");
  if(await page.evaluate("PondAssistant.connected"))throw Error('disconnect failed');
  console.log("PASS regular Chrome file:// station relay received once, disconnect and idle opt-in");
} finally { await browser.close(); }
