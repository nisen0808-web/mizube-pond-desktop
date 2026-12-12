import {launch, waitFor} from '../pond-qa/cdp.mjs';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';

const src = path.resolve(process.argv[2] || 'art_day');
const label = process.argv[3] || 'daytime';
const folder = path.resolve('work/art_day_qa');
const browser = await launch();
try {
  const target=fs.statSync(src).isFile()?src:path.join(src,'index.html');
  const probe=`window.__qaImages=[];window.Image=new Proxy(window.Image,{construct(target,args,newTarget){const im=Reflect.construct(target,args,newTarget);window.__qaImages.push(im);return im;}});`;
  const page = await browser.page(pathToFileURL(target).href, 2560,720,probe);
  await waitFor(() => page.evaluate('window.PondScene?.ready'), 'scene ready',25000);
  const call = expression => page.evaluate(expression);
  await call('PondScene.freezeForCapture();PondScene.captureStep(.28);true');
  await call('Promise.allSettled(__qaImages.filter(i=>i.src).map(i=>i.decode()))');
  await call('PondScene.captureStep(.01);true');
  const shot = async name => {
    const {data} = await page.send('Page.captureScreenshot',{format:'jpeg',quality:96,fromSurface:true});
    fs.writeFileSync(path.join(folder,label+'-'+name+'.jpg'),Buffer.from(data,'base64'));
  };
  const initial = await call('PondScene.state');
  const images = await call("__qaImages.filter(i=>i.src).map(i=>[(i.src.startsWith('data:')?'embedded':new URL(i.src).pathname.split('/').pop()),i.naturalWidth,i.naturalHeight])");
  if(!process.argv.includes('--interim'))assert.ok(images.every(([,width,height])=>width>0&&height>0),'every sprite image decoded: '+JSON.stringify(images));
  await shot('spring');
  const seasons = await call(`(()=>{
    const result={},samples={};
    const canvas=document.createElement('canvas');canvas.width=96;canvas.height=27;
    const pen=canvas.getContext('2d',{willReadFrequently:true});
    for(const s of ['spring','summer','autumn','winter']){
      PondScene.season(s);
      pen.drawImage(document.getElementById('paper'),0,0,canvas.width,canvas.height);
      samples[s]=pen.getImageData(0,0,canvas.width,canvas.height).data;
    }
    for(const s of ['summer','autumn','winter']){
      let sum=0;for(let n=0;n<samples[s].length;n++)if(n%4!==3)sum+=Math.abs(samples[s][n]-samples.spring[n]);
      result[s]=Number((sum/(96*27*3)).toFixed(2));
    }
    PondScene.season('spring');return result;
  })()`);
  assert.ok(Object.values(seasons).every(v=>v>0),'different seasonal pigments');
  if(process.argv.includes('--full-jpeg')){
    await page.send('Emulation.setDeviceMetricsOverride',{width:5120,height:1440,deviceScaleFactor:1.5,mobile:false});
    await waitFor(()=>call('document.querySelector("#living").width===7680'),'full physical width');
    await waitFor(()=>call('PondScene.state.hdReady===true'),'native-size finished backdrop',30000);
    const polePose=await call(`(()=>{
      const rearPole=1134;
      for(let i=0;i<180;i++){
        const rail=PondScene.state.rail;
        if(rail.kind==='blue' && rail.cars.some(car=>Math.abs(car.x-rearPole)<3.3))return rail;
        PondScene.captureStep(.075);
      }
      return null;
    })()`);
    assert.ok(polePose,'full still depicts train covering rear utility pole');
    const full = await page.send('Page.captureScreenshot',{format:'jpeg',quality:97,fromSurface:true});
    fs.writeFileSync(path.resolve('outputs','Mizube_Daylight_7680x2160.jpg'),Buffer.from(full.data,'base64'));
    await page.send('Emulation.setDeviceMetricsOverride',{width:2560,height:720,deviceScaleFactor:1,mobile:false});
    await waitFor(()=>call('document.querySelector("#living").width===2560'),'normal test viewport');
  }
  const turtle = (await call('PondScene.state')).fauna.turtles[0];
  await page.click(turtle.x*1.6,turtle.y*1.6);
  const tucked = await call('PondScene.state.fauna.turtles.some(t=>t.tucked)');
  assert.ok(tucked,'clickable turtle');
  await call('PondScene.captureStep(3)');
  assert.ok(!await call('PondScene.state.fauna.turtles[0].tucked'),'turtle emerged');
  const sourceDirectory=fs.statSync(src).isFile()?path.resolve('art_day'):src;
  const srcScene=fs.readFileSync(path.join(sourceDirectory,'scene.js'),'utf8');
  const roomEntry=srcScene.match(/villageMap\s*=\s*\{window:\[([\d.,]+)\]/);
  if(roomEntry){
    const [rx,ry,rw,rh]=roomEntry[1].split(',').map(Number);
    await page.click((rx+rw*.55)*1.6,(ry+rh*.56)*1.6);
    assert.ok(await call('PondScene.state.village.windowWave'),'inside window greets on real mouse input');
  }
  await call('PondScene.command("下雪了，去扫雪");');
  const stock = new Set([initial.rail.name]);
  let snowSnap = false;
  for(let i=0;i<94;i++) {
    const state = await call('PondScene.captureStep(2);PondScene.state');
    stock.add(state.rail.name);
    if(!snowSnap&&state.village.shovelCycles>=1&&state.village.yardActivity==='shovel'){
      snowSnap=true;await shot('snow');
    }
  }
  if(!snowSnap)await shot('snow');
  const winter = await call('PondScene.state');
  assert.equal(stock.size,3,'three rolling stock types');
  assert.ok(winter.village.shovelCycles>0&&winter.village.clearedSnow>0&&winter.village.snowPiles>0,'snow physically cleared');
  await page.send('Emulation.setDeviceMetricsOverride',{width:5120,height:1440,deviceScaleFactor:1.5,mobile:false});
  await waitFor(()=>call('document.querySelector("#living").width===7680'),'full physical width');
  const [width,height]=await call('[(document.querySelector("#living").width),(document.querySelector("#living").height)]');
  assert.equal(height,2160);
  await call('Promise.allSettled(__qaImages.filter(i=>i.src).map(i=>i.decode()))');
  const allImages=await call(`(()=>{
     const lookup=new Map();
     for(const [key,value] of Object.entries(window.PondSpriteURLs||{}))
       if(key.endsWith('.png'))lookup.set(value,key.split('/').pop());
     return __qaImages.filter(i=>i.src).map(i=>[lookup.get(i.src)||(i.src.startsWith('data:')?'embedded':new URL(i.src).pathname.split('/').pop()),i.naturalWidth,i.naturalHeight]);
  })()`);
  if(!process.argv.includes('--interim')){
    assert.ok(allImages.every(([,w,h])=>w>0&&h>0),'all poses and vehicles decoded: '+JSON.stringify(allImages));
    for(const kind of ['blue','red','green'])assert.ok(allImages.some(([name,w])=>name==='train-'+kind+'.png'&&w>0), 'illustrated train '+kind+' actually decoded and used');
  }
  const sprites=fs.readdirSync(path.join(sourceDirectory,'sprites')).filter(name=>name.endsWith('.png'));
  const assetAudit=await call(`(async()=>{
    const result={};
    for(const name of ${JSON.stringify(sprites)}){
      const im=new Image();
      im.src=window.PondSpriteURLs?.['sprites/'+name]||'sprites/'+name;
      await im.decode();result[name]=[im.naturalWidth,im.naturalHeight];
    }
    const remote=performance.getEntriesByType('resource').map(e=>e.name).filter(n=>/^https?:/i.test(n));
    return {images:result,remote,hdReady:PondScene.state.hdReady};
  })()`);
  if(!process.argv.includes('--interim')){
    assert.equal(Object.keys(assetAudit.images).length,25);
    assert.deepEqual(assetAudit.remote,[]);
    assert.equal(assetAudit.hdReady,true);
  }
  assert.deepEqual(page.errors,[]);assert.deepEqual(page.issues,[]);
  const result={initial,images:allImages,assetAudit,seasons,stock:[...stock],snow:{shovelCycles:winter.village.shovelCycles,piles:winter.village.snowPiles,clearedSnow:winter.village.clearedSnow},width,height,pageErrors:page.errors,issues:page.issues};
  fs.writeFileSync(path.join(folder,label+'.json'),JSON.stringify(result,null,2));
  console.log(JSON.stringify({stock:result.stock,snow:result.snow,width,height,clickableTurtle:tucked,assets:page.issues,errors:page.errors}));
}finally{await browser.close();}
