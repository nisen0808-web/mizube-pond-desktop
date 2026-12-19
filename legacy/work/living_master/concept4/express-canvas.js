async function(cfg){
  if(MizubeScene.error)throw Error(MizubeScene.error);
  const load=async url=>{const img=new Image();img.src=url;await img.decode();return img;};
  const grass=await load('mammals/rabbit/grass.png');
  const mattes=await Promise.all(PondRailLayers.map(layer=>Promise.all(layer.occlusion.map(async entry=>({box:entry.box,image:await load(entry.file)})))));
  const lamps=await Promise.all(RailFixtures.lamps.map(async lamp=>({...lamp,image:await load(lamp.file)})));
  const scene=document.getElementById('scene');
  if(scene.width!==7680||scene.height!==2160)throw Error(`Unexpected canvas ${scene.width} × ${scene.height}`);
  PondGrazingHare.draw=ctx=>ctx.drawImage(grass,2856,3298);
  PondFish.draw=()=>{};Turtles.drawWater=()=>{};
  function occlude(ctx,entries,x,y,width,height){
    for(const {box,image} of entries){
      const left=Math.max(x,box[0]),top=Math.max(y,box[1]),right=Math.min(x+width,box[2]),bottom=Math.min(y+height,box[3]);
      if(left<right&&top<bottom)ctx.drawImage(image,left-box[0],top-box[1],right-left,bottom-top,left,top,right-left,bottom-top);
    }
  }
  const results=[];
  for(const shot of cfg.shots){
    const {key,variant,time,direction}=shot;
    const [train,water,koi,turtle]=await Promise.all([
      `/assets/express-${key}.png`,`/assets/express-${key}-water.png`,`/swimmers/koi-${variant}.png`,`/swimmers/turtle-${variant}.png`
    ].map(load));
    const x=shot.bodyX??Math.round(shot.headX-(direction==='right'?train.width-8:8));
    const y=shot.bodyY??Math.round(1110+.00125*(x-6821));
    const wx=shot.waterX??x-36,wy=shot.waterY??3291-y;
    if(x<0||x+train.width>15360||wx<0||wx+water.width>15360)throw Error('Train geometry exceeds gallery bounds');
    // Reuse the four approved fish and turtle poses from the original still study.
    PondFlow.draw=ctx=>{ctx.drawImage(koi,8225,3610);ctx.drawImage(turtle,11525,3440);};
    RailPass.draw=ctx=>{
      ctx.drawImage(train,x,y);
      occlude(ctx,mattes[0],x,y,train.width,train.height);
      ctx.save();ctx.globalAlpha=shot.waterAlpha??1;ctx.drawImage(water,wx,wy);ctx.restore();
      occlude(ctx,mattes[1],wx,wy,water.width,water.height);
      for(const lamp of lamps)if(lamp.side===shot.lamp)ctx.drawImage(lamp.image,lamp.x,lamp.y);
    };
    MizubeScene.renderAt(time);
    const blob=await new Promise(ok=>scene.toBlob(ok,'image/png'));
    const response=await fetch('/save/'+key,{method:'POST',body:blob});
    if(!response.ok)throw Error(await response.text());
    results.push({key,direction,time,train:[x,y,train.width,train.height],water:[wx,wy,water.width,water.height]});
  }
  return results;
}
