import {launch} from '../interactive-qa/cdp.mjs';
import {pathToFileURL} from 'node:url';
import path from 'node:path';
import fs from 'node:fs';
const driver=await launch();
try{
 const page=await driver.page(pathToFileURL(path.resolve('work/pond-fauna/test.html')).href,1920,740);
 console.log(await page.evaluate('testReady'),page.errors);
 let f=await page.send('Page.captureScreenshot',{format:'jpeg',quality:88,fromSurface:true});
 fs.writeFileSync('work/pond-fauna/habitat.jpg',Buffer.from(f.data,'base64'));
 const stats=await page.evaluate(`(() =>{const ctr=scene.getContext('2d');render(1);const a=ctr.getImageData(0,0,1920,540).data;render(1.33);const b=ctr.getImageData(0,0,1920,540).data;let changed=0;for(let i=0;i<a.length;i+=4)if(Math.abs(a[i+3]-b[i+3])>3||Math.abs(a[i]-b[i])>3)changed++;return changed})()`);
 console.log('Animated pixels',stats);
}finally{await driver.close();}
