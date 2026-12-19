import {launch} from '../../../../pond-qa/cdp.mjs';
import {writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
const browser=await launch();
try{
 const tab=await browser.page(new URL('joint.html',import.meta.url).href,930,710);
 await tab.evaluate('ready()');
 for(const [n,t] of [0,.99,2.01,3.15,4.5,7.65,9.33,12.24,16,32].entries()){
  await tab.evaluate('drawAt('+t+')');const img=await tab.send('Page.captureScreenshot',{format:'png',fromSurface:true});
  writeFileSync(fileURLToPath(new URL('joint-'+n+'.png',import.meta.url)),Buffer.from(img.data,'base64'));
 }
 if(tab.errors.length||tab.issues.length)throw Error(JSON.stringify([tab.errors,tab.issues]));
 console.log('Mammals.load and draw, both native crops, 10 times under file://');
}finally{await browser.close();}
