import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {launch,waitFor} from '../pond-qa/cdp.mjs';

const root=path.resolve('work/art_day_qa/frames');
fs.mkdirSync(root,{recursive:true});
const browser=await launch();
try{
  const p=await browser.page(pathToFileURL(path.resolve('art_day/index.html')).href,1280,360,
    'window.__framesArt=[];window.Image=new Proxy(Image,{construct(t,a,n){const i=Reflect.construct(t,a,n);__framesArt.push(i);return i;}})');
  await waitFor(()=>p.evaluate('window.PondScene?.ready'),'day scene',27000);
  await p.evaluate('PondScene.freezeForCapture();PondScene.captureStep(.05);Promise.allSettled(__framesArt.filter(i=>i.src).map(i=>i.decode()))');
  const frames=37;
  for(let i=0;i<frames;i++){
    await p.evaluate('PondScene.captureStep(.15);true');
    const shot=await p.send('Page.captureScreenshot',{format:'jpeg',quality:95,fromSurface:true});
    fs.writeFileSync(path.join(root,String(i).padStart(3,'0')+'.jpg'),Buffer.from(shot.data,'base64'));
  }
  if(p.errors.length||p.issues.length)throw Error(JSON.stringify({errors:p.errors,issues:p.issues}));
}finally{await browser.close();}
