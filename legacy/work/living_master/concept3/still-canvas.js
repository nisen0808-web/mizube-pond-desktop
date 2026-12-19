(async()=>{
  if(MizubeScene.error)throw Error(MizubeScene.error);
  const load=async url=>{const i=new Image();i.src=url;await i.decode();return i;};
  const make=(w,h)=>{const c=document.createElement('canvas');c.width=w;c.height=h;return c;};
  const save=async (c,n,type='image/png')=>{
    const b=await new Promise(ok=>c.toBlob(ok,type,.91));
    const r=await fetch('/save/'+n,{method:'POST',body:b});if(!r.ok)throw Error(await r.text());
  };
  const [blue,red,grass,koiA,koiB,turtleA,turtleB]=await Promise.all([
    '/ref/trains/blue-right-four.png','/ref/trains/vermilion-left-four.png','mammals/rabbit/grass.png',
    ...['koi-a','koi-b','turtle-a','turtle-b'].map(n=>'/ref/swimmers/'+n+'.png')].map(load));
  const refs=await Promise.all(PondRailLayers.map(async p=>Promise.all(p.occlusion.map(async h=>({...h,im:await load(h.file)})))));
  const lamps=await Promise.all(RailFixtures.lamps.map(async l=>({...l,im:await load(l.file)})));
  const f=Object.fromEntries([['blue',blue],['red',red]]);
  const [blueReflection,redReflection]=await Promise.all(['blue-right','vermilion-left'].map(s=>load('/ref/trains/'+s+'-reflection.png')));
  const reflections={blue:blueReflection,red:redReflection};
  const fish={blue:koiA,red:koiB},turtle={blue:turtleA,red:turtleB};
  const xs={blue:6330,red:6900};
  let selected='blue';
  PondGrazingHare.draw=ctx=>ctx.drawImage(grass,2856,3298);
  PondFish.draw=()=>{};Turtles.drawWater=()=>{};
  PondFlow.draw=ctx=>{ctx.drawImage(fish[selected],8225,3610);ctx.drawImage(turtle[selected],11525,3440);};
  function overlay(ctx,layer,left,top,right,bottom){
    for(const {im,box} of refs[layer]){
      const x=Math.max(box[0],left),y=Math.max(box[1],top),r=Math.min(box[2],right),b=Math.min(box[3],bottom);
      if(r>x && b>y)ctx.drawImage(im,x-box[0],y-box[1],r-x,b-y,x,y,r-x,b-y);
    }
  }
  function reflection(ctx,im,x,y){
    const reflected=reflections[selected],left=x+16,top=3308-y;
    ctx.save();ctx.globalAlpha=.74;ctx.drawImage(reflected,left,top);ctx.restore();
    overlay(ctx,1,left,top,left+im.width,top+reflected.height);
  }
  RailPass.draw=ctx=>{
    const x=xs[selected],im=f[selected],y=Math.round(1110+.00125*(x-6821));
    ctx.drawImage(im,x,y);overlay(ctx,0,x,y,x+im.width,y+im.height);
    reflection(ctx,im,x,y);
    for(const lamp of lamps)if(lamp.side===(selected==='blue'?1:0))ctx.drawImage(lamp.im,lamp.x,lamp.y);
  };
  const scene=document.querySelector('#scene');
  const w=7680,h=2160,head=140,detailHeading=150,detailTile=1050,bottom=108;
  const board=make(w,2*(h+head)+detailHeading+detailTile+bottom),g=board.getContext('2d',{alpha:false});
  const paper='#f7f5ed',ink='#182f31';g.fillStyle=paper;g.fillRect(0,0,w,board.height);
  const font=(size,weight=500)=>weight+' '+size+'px "Microsoft YaHei","Noto Sans CJK SC",sans-serif';
  function text(str,x,y,size,col=ink,weight=500){g.fillStyle=col;g.font=font(size,weight);g.fillText(str,x,y);}
  function header(y,left,right,color){
    g.fillStyle=color;g.fillRect(0,y,23,head);
    text(left,73,y+94,72,ink,700);
    g.textAlign='right';text(right,w-72,y+93,64,color,650);g.textAlign='left';
  }
  header(0,'首班车  ·  四节编组','由左向右  →','#286780');
  header(head+h,'随后经过  ·  四节编组','←  由右向左','#a04733');
  for(const [i,k,t] of [[0,'blue',7.4],[1,'red',14.0]]){
    selected=k;MizubeScene.renderAt(t);g.drawImage(scene,0,i*(head+h)+head);
    await save(scene,k);
  }
  const y=2*(head+h),mid=w/2;
  text('锦鲤摆尾',72,y+102,74,ink,700);text('水龟划水',mid+72,y+102,74,ink,700);
  const gap=16,outer=32,tile=(w-2*outer-3*gap)/4;
  for(const [i,img] of [koiA,koiB,turtleA,turtleB].entries()){
    const x=outer+i*(tile+gap);
    g.save();g.beginPath();g.rect(x,y+detailHeading,tile,detailTile);g.clip();
    const scale=Math.max(tile/img.width,detailTile/img.height);
    g.imageSmoothingQuality='high';
    g.drawImage(img,x+(tile-img.width*scale)/2,y+detailHeading+(detailTile-img.height*scale)/2,img.width*scale,img.height*scale);g.restore();
  }
  const labels=['尾梢外摆','尾梢回摆','前足伸出','前足回划'];
  labels.forEach((s,i)=>text(s,outer+i*(tile+gap)+23,board.height-28,57,'#465754',550));
  await save(board,'poster');
  const small=make(1344,Math.round(board.height*1344/w)),sg=small.getContext('2d');
  sg.imageSmoothingQuality='high';sg.drawImage(board,0,0,small.width,small.height);await save(small,'small','image/jpeg');
  return {size:[board.width,board.height],scene:[scene.width,scene.height],assets:Array.from(Object.values(f),i=>[i.width,i.height])};
})()
