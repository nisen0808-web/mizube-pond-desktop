(() => {
  'use strict';
  const canvas=document.getElementById('scene'),ctx=canvas.getContext('2d',{alpha:false});
  const scene=window.MizubeScene={ready:false,period:32,renderAt};
  const image=file=>new Promise((ok,bad)=>{const i=new Image();i.onload=()=>ok(i);i.onerror=()=>bad(Error(file));i.src=file;});
  let background,w,h;
  function renderAt(seconds){
    if(!background)return;
    const t=(seconds%32+32)%32;
    ctx.setTransform(1,0,0,1,0,0);ctx.drawImage(background,0,0);
    ctx.setTransform(w/15360,0,0,h/4320,0,0);
    PondBirds.draw(ctx,t,32);PondBreeze.draw(ctx,t,32);RailPass.draw(ctx,t,32);PondFish.draw(ctx,t,32);
    Turtles.drawWater(ctx,t,32);PondFlow.draw(ctx,t,32,canvas);Turtles.drawRock(ctx,t,32);
    Mammals.draw(ctx,t,32);Canopy.draw(ctx,t,32);scene.time=t;
  }
  (async()=>{
    await Promise.all([RailPass,PondBirds,PondBreeze,PondFish,Turtles,Mammals,Canopy,PondFlow].map(f=>f.load(image)));
    w=canvas.width=32*Math.min(240,Math.max(1,Math.round(Math.min(innerWidth,innerHeight*32/9)*(devicePixelRatio||1)/32)));
    h=canvas.height=w/32*9;
    const lev=PondBackdrop.find(l=>l.width>=w),plate=document.createElement('canvas');plate.width=w;plate.height=h;
    const brush=plate.getContext('2d',{alpha:false});brush.imageSmoothingQuality='high';
    for(const tile of lev.tiles){
      const art=await image(tile.file),x=Math.round(tile.x*w/lev.width),y=Math.round(tile.y*h/lev.height);
      brush.drawImage(art,x,y,Math.round((tile.x+tile.w)*w/lev.width)-x,Math.round((tile.y+tile.h)*h/lev.height)-y);
    }
    brush.setTransform(w/15360,0,0,h/4320,0,0);RailPass.clean(brush);
    background=plate;ctx.imageSmoothingQuality='high';renderAt(0);scene.ready=true;
    document.documentElement.dataset.wallpaperReady='1';
    if(!new URLSearchParams(location.search).has('capture')){
      const start=performance.now();const tick=n=>{renderAt((n-start)/1000);requestAnimationFrame(tick);};requestAnimationFrame(tick);
    }
  })().catch(e=>{scene.error=e.message;console.error(e);});
})();
