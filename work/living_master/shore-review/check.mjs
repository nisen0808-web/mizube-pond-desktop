import { launch } from '../../pond-qa/cdp.mjs';
import { fileURLToPath } from 'node:url';
import { writeFileSync } from 'node:fs';
const chrome=await launch();
try {
  const page=await chrome.page(new URL('test.html',import.meta.url).href,260,350);
  await page.evaluate('ready()');
  for (const [name,time] of [['neutral',0],['still',15],['right',5.99],['left',24.28],['seam',32]]) {
    await page.evaluate('drawAt('+time+')');
    const frame=await page.send('Page.captureScreenshot',{format:'png',fromSurface:true});
    writeFileSync(fileURLToPath(new URL('screen-'+name+'.png',import.meta.url)),Buffer.from(frame.data,'base64'));
  }
  if (page.errors.length||page.issues.length) throw Error(JSON.stringify([page.errors,page.issues]));
  console.log('Chrome file:// loaded painted ear. No errors.');
} finally {
  await chrome.close();
}
