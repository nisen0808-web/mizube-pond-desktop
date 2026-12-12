(() => {
  'use strict';
  const canvas=document.getElementById('scene'), ctx=canvas.getContext('2d',{alpha:false});
  const period=32, capture=new URLSearchParams(location.search).has('capture');
  const loadImage=url=>new Promise((resolve,reject)=>{
    const img=new Image();
    img.onload=()=>resolve(img);
    img.onerror=()=>reject(new Error('无法读取 '+url));
    img.src=url;
  });
  let backdrop, reference=[], width=0, height=0, resizeTimer, lastPaint=-100, clockStart, pausedAt=0, revision=0;
  let request=0, modelReady=false;
  const scene=window.MizubeScene={ready:false,period,renderAt};
  function renderAt(seconds) {
    if(!backdrop || !Number.isFinite(seconds)) return;
    const t=((seconds%period)+period)%period;
    ctx.setTransform(1,0,0,1,0,0);
    ctx.drawImage(backdrop,0,0);
    if(t===0) {
      for(const item of reference) ctx.drawImage(item.image,item.x,item.y);
      scene.time=t;
      return;
    }
    ctx.setTransform(width/15360,0,0,height/4320,0,0);
    PondBirds.draw(ctx,t,period);
    PondBreeze.draw(ctx,t,period);
    PondRail.draw(ctx,t,period);
    const distanceToReference=Math.min(t,period-t);
    if(distanceToReference<.022) {
      ctx.save();ctx.setTransform(1,0,0,1,0,0);
      ctx.globalAlpha=1-distanceToReference/.022;
      for(const item of reference) ctx.drawImage(item.image,item.x,item.y);
      ctx.restore();
    }
    PondFish.draw(ctx,t,period);
    PondWater.draw(ctx,t,period,canvas);
    PondShoreLife.draw(ctx,t,period);
    scene.time=t;
  }
  function tick(now) {
    if(document.hidden || capture) return;
    if(now-lastPaint>=1000/30-.5) {
      renderAt((now-clockStart)/1000);
      lastPaint=now;
    }
    request=requestAnimationFrame(tick);
  }
  function dimensions() {
    const cssWidth=Math.min(innerWidth,innerHeight*32/9);
    const scale=Math.max(1,Math.min(720,Math.round(cssWidth*(devicePixelRatio||1)/32)));
    return [scale*32,scale*9];
  }
  async function layout() {
    const generation=++revision, [w,h]=dimensions();
    if(backdrop && width===w && height===h) return;
    const level=PondBackdrop.find(l=>l.width>=w) || PondBackdrop[PondBackdrop.length-1];
    const background=document.createElement('canvas');
    background.width=w; background.height=h;
    const brush=background.getContext('2d',{alpha:false});
    brush.imageSmoothingQuality='high';
    // Round shared tile limits once to keep neighbouring edges coincident at every size.
    for(let k=0;k<level.tiles.length;k+=4) {
      await Promise.all(level.tiles.slice(k,k+4).map(async tile=>{
        const art=await loadImage(tile.file), x=Math.round(tile.x*w/level.width), y=Math.round(tile.y*h/level.height);
        const right=Math.round((tile.x+tile.w)*w/level.width), bottom=Math.round((tile.y+tile.h)*h/level.height);
        brush.drawImage(art,x,y,right-x,bottom-y);
      }));
      if(generation!==revision) return;
    }
    const originals=PondRailLayers.map(({box})=>{
      const x=Math.max(0,Math.floor(box[0]*w/15360)-2),y=Math.max(0,Math.floor(box[1]*h/4320)-2);
      const image=document.createElement('canvas');
      image.width=Math.ceil(box[2]*w/15360)-x+2;image.height=Math.ceil(box[3]*h/4320)-y+2;
      image.getContext('2d').drawImage(background,x,y,image.width,image.height,0,0,image.width,image.height);
      return {x,y,image};
    });
    brush.setTransform(w/15360,0,0,h/4320,0,0);
    PondRail.clean(brush);
    width=canvas.width=w; height=canvas.height=h;
    ctx.imageSmoothingEnabled=true;
    ctx.imageSmoothingQuality='high';
    backdrop=background;reference=originals;
    renderAt(scene.time||0);
    if(!scene.ready) {
      clockStart=performance.now(); scene.ready=true;
      document.documentElement.dataset.wallpaperReady='1';
      if(!capture && !document.hidden) request=requestAnimationFrame(tick);
    }
  }
  function fail(error) {
    scene.error=String(error.message||error);
    const warning=document.getElementById('error');
    warning.textContent='无法载入壁纸。请完整解压动态桌面包，再打开。'+scene.error;
    warning.hidden=false; console.error(error);
  }
  addEventListener('resize',()=>{
    clearTimeout(resizeTimer);
    if(modelReady) resizeTimer=setTimeout(()=>layout().catch(fail),160);
  });
  document.addEventListener('visibilitychange',()=>{
    if(capture || !scene.ready) return;
    cancelAnimationFrame(request);
    if(document.hidden) {pausedAt=scene.time||0;return;}
    clockStart=performance.now()-pausedAt*1000;
    request=requestAnimationFrame(tick);
  });
  (async()=>{
    await Promise.all([PondRail,PondBirds,PondFish,PondWater,PondBreeze,PondShoreLife].map(layer=>layer.load(loadImage)));
    modelReady=true; await layout();
  })().catch(fail);
})();
