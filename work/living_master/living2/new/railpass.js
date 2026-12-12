(() => {
  'use strict';
  let parts, lamps, boom, clear, pivot, gear;
  const smooth=x=>{x=Math.max(0,Math.min(1,x));return x*x*(3-2*x);};
  async function load(image) {
    [parts,lamps,boom,clear,pivot,gear]=await Promise.all([
      Promise.all(PondRailLayers.map(async p=>({...p,sprite:await image(p.sprite),clear:await image(p.clear),
        foreground:await Promise.all(p.occlusion.map(async h=>({...h,image:await image(h.file)})))}))),
      Promise.all(RailFixtures.lamps.map(async p=>({...p,image:await image(p.file)}))),
      ...['boom.png','boom-clear.png','pivot.png','gear.png'].map(n=>image('railpass/'+n))
    ]);
  }
  function prepare(ctx){for(const p of parts)ctx.drawImage(p.clear,p.box[0],p.box[1]);}
  function motion(time){
    const t=(time%32+32)%32, x=-3760+756*t+2.6*t*t, dx=x-6725;
    return {t,x,dx,scale:1+.014*dx/7680,trackHeight:1642+.00125*dx,
      gate:1-smooth((t-9.1)/2.95)+smooth((t-20.55)/3.1),
      warning:smooth((t-7.6)/.22)*(1-smooth((t-23.6)/.3))};
  }
  function draw(ctx,time){
    const {t,x,dx,scale,trackHeight,gate,warning}=motion(time);
    if(x<15400&&x+3100>0)for(const part of parts){
      const [l,top,r,b]=part.box,reflected=part.id==='trainReflection';
      const base=reflected?2470:1642,y=reflected?2470-(trackHeight-1642):trackHeight;
      const sx=x+(l-6725)*scale,sy=y+(top-base)*scale;
      ctx.save();ctx.translate(sx,sy);ctx.scale(scale,scale);ctx.drawImage(part.sprite,0,0);
      if(!reflected){
        const f=Math.floor((x+3760)/(Math.PI*2*43)*32)%32;
        RailFixtures.centres.forEach(([cx,cy],i)=>ctx.drawImage(gear,i*47,f*47,47,47,cx-23,cy-23,47,47));
      }
      ctx.restore();
      for(const {box,image} of part.foreground){
        const ax=Math.max(sx,box[0]),ay=Math.max(sy,box[1]),bx=Math.min(sx+(r-l)*scale,box[2]),by=Math.min(sy+(b-top)*scale,box[3]);
        if(bx>ax&&by>ay)ctx.drawImage(image,ax-box[0],ay-box[1],bx-ax,by-ay,ax,ay,bx-ax,by-ay);
      }
    }
    if(gate>.00001){
      const a=RailFixtures.arm,c=RailFixtures.pivot,hx=11461,hy=1641;
      ctx.drawImage(clear,a[0],a[1]);ctx.save();ctx.translate(hx,hy);ctx.rotate(-gate*1.36);ctx.drawImage(boom,a[0]-hx,a[1]-hy);ctx.restore();
      ctx.drawImage(pivot,c[0],c[1]);
    }
    ctx.save();for(const lamp of lamps){
      const v=Math.cos(2*Math.PI*(t-7.6)/1.12)*(lamp.side?-1:1);
      ctx.globalAlpha=1-warning*smooth((v+.55)/1.1);ctx.drawImage(lamp.image,lamp.x,lamp.y);
    }ctx.restore();
  }
  window.RailPass={load,clean:prepare,draw,motion};
})();
