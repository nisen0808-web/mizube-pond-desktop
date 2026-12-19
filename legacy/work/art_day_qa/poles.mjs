import {launch,waitFor} from '../pond-qa/cdp.mjs';
import fs from 'node:fs';import path from 'node:path';import {pathToFileURL} from 'node:url';
const pts=process.argv.slice(2).map(p=>Number(p)).filter(x=>x>=0&&x<=1600);
const root=path.resolve('art_day'),qa=path.resolve('work/art_day_qa');
const browser=await launch();
try {
 const probe="window._imgs=[];window.Image=new Proxy(window.Image,{construct(T,a,N){const i=Reflect.construct(T,a,N);_imgs.push(i);return i}});Object.defineProperty(window,'PondRail',{configurable:true,set(api){Object.defineProperty(window,'PondRail',{value:{...api,create(o){const live=api.create(o);return {...live,step(dt,world){window._trackWorld=world;return live.step(dt,world);}};}}});}})";
 const page=await browser.page(pathToFileURL(path.join(root,'index.html')).href,1210,780,probe);
 await waitFor(()=>page.evaluate('PondScene.ready&&!!_trackWorld'),'world registration',25000);
 await page.evaluate('PondScene.freezeForCapture();PondScene.captureStep(.1);true');
 await page.evaluate('Promise.allSettled(_imgs.map(i=>i.decode()))');
 const info=await page.evaluate('({art: _imgs.filter(i=>i.src.includes("train-")).map(i=>[i.src.split("/").pop(),i.naturalWidth,i.naturalHeight]),first:PondScene.state.rail,season:PondScene.state.season,rail:_trackWorld.rail.path,scale:_trackWorld.rail.scale,axis:_trackWorld.rail.reflection?.axis})');
 await page.evaluate(`(()=>{const registeredWorld=_trackWorld;window.printTrain=(px,sample,unmasked=false)=>{
   const w=registeredWorld, cfg=w.rail, route=cfg.path;const target={...w,rail:{...cfg,occluders:unmasked?[]:cfg.occluders}};
   let closest=route.reduce((a,p)=>Math.abs(p[0]-px)<Math.abs(a[0]-px)?p:a), railY=closest[1];
   const span=87*cfg.scale,lead=sample==='before'?px-24:sample==='after'?px+span*2+29:px+span*.5;
   const moving=PondRail.create({seed:612095,saved:{version:1,active:true,trip:0,passes:0,direction:1,distance:lead,time:6}});
   moving.step(.0001,target);
   let cv=document.getElementById('railProbe');if(!cv){cv=document.createElement('canvas');cv.id='railProbe';cv.width=904;cv.height=560;cv.style.cssText='position:fixed;z-index:999999;left:0;top:0;width:904px;height:560px;';document.body.append(cv);}
   const c=cv.getContext('2d'),zoom=3.45,x=px-132,y=railY-72,source=w.plate;
   c.setTransform(zoom,0,0,zoom,-x*zoom,-y*zoom);c.drawImage(source,0,0,1600,450);moving.draw(c,target);
   return {x,y,zoom,px,railY,front:moving.summary().front.x,count:moving.summary().carCount,displays:moving.summary().visible};
 };return true})()`);
 const records=[];
 for(const px of pts){for(const label of ['before','cross','unmasked','after']){
    const result=await page.evaluate('printTrain('+px+',"'+(label==='unmasked'?'cross':label)+'",'+(label==='unmasked')+')');
    const shot=await page.send('Page.captureScreenshot',{format:'png',fromSurface:true,clip:{x:0,y:0,width:904,height:560,scale:1}});
    fs.writeFileSync(path.join(qa,'rail-'+px+'-'+label+'.png'),Buffer.from(shot.data,'base64'));records.push({label,...result});
 }}
 fs.writeFileSync(path.join(qa,'day-pole-settings.json'),JSON.stringify({info,records},null,2));
 console.log(JSON.stringify({info:info.art,first:info.first.carCount,direction:info.first.direction,route:info.rail,scale:info.scale,axis:info.axis,frames:records.length,errors:page.errors,issues:page.issues}));
} finally {await browser.close();}
