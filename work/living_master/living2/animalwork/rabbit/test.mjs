import { launch } from '../../../../pond-qa/cdp.mjs';
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
const place=name=>fileURLToPath(new URL(name,import.meta.url));
const chrome=await launch();
try{
 const pg=await chrome.page(new URL('qa.html',import.meta.url).href,930,430);
 await pg.evaluate('ready()');
 const report=[];
 for(const [index,t] of [0,.986,2.015,3.15,4.68,9.33,10.4,12.24,14.83,20.64,27.55,32].entries()){
  report.push(await pg.evaluate('drawAt('+t+')'));
  const frame=await pg.send('Page.captureScreenshot',{format:'png',fromSurface:true});
  writeFileSync(place('qa-'+index+'.png'),Buffer.from(frame.data,'base64'));
 }
 if(pg.errors.length||pg.issues.length)throw Error(JSON.stringify([pg.errors,pg.issues]));
 writeFileSync(place('qa-state.json'),JSON.stringify(report,null,2));
 console.log('12 file:// frames, native grass and pose atlases loaded, no frontend errors');
}finally{await chrome.close();}
