import { launch } from '../../pond-qa/cdp.mjs';
import { fileURLToPath } from 'node:url';
import { writeFileSync } from 'node:fs';
const chrome=await launch();
try {
  const page=await chrome.page(new URL('test.html',import.meta.url).href,710,310);
  await page.evaluate('testLoad()');
  for (const [tag,t] of [['rest',0],['gust',1.625],['hem',14.375],['seam',32]]) {
    await page.evaluate('plot('+t+')');
    const frame=await page.send('Page.captureScreenshot',{format:'png',fromSurface:true});
    writeFileSync(fileURLToPath(new URL('screen-'+tag+'.png',import.meta.url)),Buffer.from(frame.data,'base64'));
  }
  if (page.errors.length || page.issues.length) throw Error(JSON.stringify([page.errors,page.issues]));
  console.log('Chromium file:// decoded both local atlases; zero page errors');
} finally {
  await chrome.close();
}
