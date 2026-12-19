import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {launch,waitFor} from '../pond-qa/cdp.mjs';
const root=path.dirname(fileURLToPath(import.meta.url)), output=path.join(root,'inspection');
fs.mkdirSync(output,{recursive:true});
const url=pathToFileURL(path.join(root,'pkg','index.html')).href, browser=await launch();
const provisional=process.argv.includes('--draft');
const preload=provisional?'window.PondFish={load:async()=>{},draw(){}};':'';
try {
  const page=await browser.page(url+'?capture=1',1920,540,preload);
  await waitFor(async()=>await page.evaluate('window.MizubeScene?.ready || window.MizubeScene?.error'), 'painting',60000);
  console.log('scene',await page.evaluate('({ready:MizubeScene.ready,error:MizubeScene.error,width:scene.width,height:scene.height,inputs:document.querySelectorAll("input,button,video,a").length})'));
  for(const [i,t] of [0,1/24,4,7.5,12,18,23,27.5,31+23/24,32].entries()) {
    await page.evaluate('MizubeScene.renderAt('+t+')');
    const shot=await page.send('Page.captureScreenshot',{format:'png',fromSurface:true});
    fs.writeFileSync(path.join(output,'f'+i+'.png'),Buffer.from(shot.data,'base64'));
  }
  console.log('renderer',await page.evaluate('PondWater.renderer'),'issues',page.issues,'errors',page.errors);
  if(!provisional) {
    const normal=await browser.page(url,1600,900);
    await waitFor(()=>normal.evaluate('window.MizubeScene?.ready'),'automatic playback',60000);
    const a=await normal.evaluate('MizubeScene.time');
    await new Promise(r=>setTimeout(r,500));
    const b=await normal.evaluate('MizubeScene.time');
    console.log('autoplay',a,b,await normal.evaluate('({ready:document.documentElement.dataset.wallpaperReady,rect:[scene.clientWidth,scene.clientHeight]})'),'errors',normal.errors);
    if(b===a||normal.errors.length||page.errors.length||page.issues.length) throw Error('Playback check failed');
  }
} finally {await browser.close()}
