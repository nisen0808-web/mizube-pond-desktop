(function () {
  'use strict';
  const TAU = 2 * Math.PI;
  const groups = [
    ['alderWest', 0,400,443,1020], ['alderEast', 456,390,1113,1050],
    ['underbough', 3730,719,4454,1150], ['sunlit', 4360,333,5520,987],
    ['hangingWest', 5555,30,6275,536], ['hangingEast', 6259,0,7020,635],
    ['farTip', 7135,0,8150,455],
  ];
  const assets = {};
  let blendSurface, blend;
  const clamp = x => Math.max(0, Math.min(1, x));
  function smooth(x) { x=clamp(x); return x*x*(3-2*x); }
  function bump(t,a,b,c,d) { return smooth((t-a)/(b-a))*(1-smooth((t-c)/(d-c))); }
  function pulse(t,a,b) { return Math.sin(Math.PI*clamp((t-a)/(b-a)))**2; }
  function wind(t,period,x,i) {
    const p=t/period;
    const delay=x/15360*.26;
    const gust=.63+.37*Math.sin(TAU*(2*p-delay-.18));
    const wave=.41*Math.sin(TAU*(3*p-delay-.23))+.32*Math.sin(TAU*(5*p-2.1*delay+.05*i))
      +.19*Math.sin(TAU*(7*p-4.4*delay-.07*i))+.08*Math.sin(TAU*(12*p-i*.07));
    return Math.max(-1,Math.min(1,1.34*gust*wave*smooth(t/1.05)*smooth((period-t)/1.05)));
  }
  function tile(ctx,atlas,n,cols,rows,x,y,w,h) {
    const sw=atlas.width/cols, sh=atlas.height/rows;
    const pad=cols===5?2:0;
    ctx.drawImage(atlas,n%cols*sw+pad,Math.floor(n/cols)*sh+pad,sw-2*pad,sh-2*pad,x,y,w,h);
  }
  function paintLeaves(ctx,time,period) {
    for(let i=0;i<groups.length;i++) {
      const [name,x,y,r,b]=groups[i];
      const amplitude=wind(time,period,(x+r)/2,i);
      if (Math.abs(amplitude)<.009) continue;
      const pos=7+7*amplitude, n=Math.floor(pos), f=pos-n;
      const atlas=assets[name];
      tile(ctx,atlas,n,5,3,x,y,r-x,b-y);
      if(f>.01 && n<14) {
        const a=ctx.globalAlpha; ctx.globalAlpha=a*f;
        tile(ctx,atlas,n+1,5,3,x,y,r-x,b-y);ctx.globalAlpha=a;
      }
    }
  }
  const footX=1313, footY=2759, leftX=831, leftY=2924;
  const frameX=1020-footX,frameY=2400-footY;
  function birdState(t) {
    const outbound=clamp((t-7.05)/.76);
    const inbound=clamp((t-23.15)/.80);
    const outArc=4*outbound*(1-outbound),inArc=4*inbound*(1-inbound);
    const along=outbound-inbound;
    const facing=smooth((t-6.52)/.24)-smooth((t-22.64)/.24);
    const turn=Math.sin(Math.PI*facing);
    const wingBeat=(a,level)=>Math.sin(Math.PI*a)**.82*(.30+.70*(.5+.5*Math.cos(TAU*(1.8*a-.10))))*level;
    const wing=Math.max(wingBeat(outbound,.98),wingBeat(inbound,1),bump(t,16.6,17.3,17.74,18.48)*.81);
    const look=Math.min(1,.54*bump(t,2.22,2.51,2.83,3.3)+.36*bump(t,5.28,5.55,5.75,6.02)+
      .86*bump(t,9.12,9.50,9.79,10.23)+.42*bump(t,10.31,10.50,10.71,10.99)+
      .95*bump(t,14.08,14.47,14.90,15.31)+.52*bump(t,20.09,20.44,20.66,20.98)+
      .64*bump(t,26.25,26.68,27.06,27.52));
    const squash=.088*(pulse(t,6.78,7.06)+pulse(t,7.77,8.12)+pulse(t,22.87,23.16)+pulse(t,23.93,24.31));
    const breath=.009*Math.sin(TAU*(t/32*12))*smooth(t/1.1)*smooth((32-t)/1.1);
    return {x:footX+(leftX-footX)*along, y:footY+(leftY-footY)*along-147*outArc-150*inArc-10*turn,
      height:1-squash+breath,width:1+.42*squash-.30*turn,facing,wing,look,
      angle:-.052*along+.095*outArc-.09*inArc, inAir:Math.max(outArc,inArc)};
  }
  function drawFacing(ctx,s,orientation) {
    ctx.save(); ctx.scale(orientation*s.width,s.height);
    const pose=s.look*8, lo=Math.floor(pose), f=pose-lo;
    if(f<.025 || lo===8) tile(ctx,assets['sparrow-look'],lo,3,3,frameX,frameY,440,390);
    else {
      blend.clearRect(0,0,440,390);blend.globalCompositeOperation='source-over';blend.globalAlpha=1-f;
      tile(blend,assets['sparrow-look'],lo,3,3,0,0,440,390);
      blend.globalCompositeOperation='lighter';blend.globalAlpha=f;
      tile(blend,assets['sparrow-look'],lo+1,3,3,0,0,440,390);
      blend.globalAlpha=1;blend.globalCompositeOperation='source-over';
      ctx.drawImage(blendSurface,frameX,frameY);
    }
    if (s.wing>.008) {
      const opacity=ctx.globalAlpha;
      ctx.globalAlpha*=smooth((s.wing-.03)/.6);
      ctx.drawImage(assets.flank,frameX,frameY,440,390);ctx.globalAlpha=opacity;
      const shoulderX=1296.92-footX, shoulderY=2609.23-footY;
      ctx.translate(shoulderX,shoulderY);ctx.rotate(1.12*s.wing);
      ctx.scale(1+.24*s.wing,1+.53*s.wing);
      ctx.drawImage(assets.pinion,frameX-shoulderX,frameY-shoulderY,440,390);
    }
    ctx.restore();
  }
  function bird(ctx,time) {
    const s=birdState(time);
    if(time<.004 || 32-time<.004) return;
    const entryAlpha=ctx.globalAlpha;
    ctx.globalAlpha*=smooth(time/.44)*smooth((32-time)/.44);
    ctx.drawImage(assets.perch,1020,2400,440,390);
    ctx.save();ctx.translate(s.x,s.y);ctx.rotate(s.angle);
    const contact=1-s.inAir;
    if(contact>.08) {
      ctx.save();ctx.scale(1,.085);
      const g=ctx.createRadialGradient(0,-9,2,0,-9,62);g.addColorStop(0,'rgba(46,35,24,0.35)');g.addColorStop(1,'rgba(46,35,24,0)');
      ctx.globalAlpha*=contact;ctx.fillStyle=g;ctx.fillRect(-64,-74,128,128);ctx.restore();
    }
    if(s.facing<=.01) drawFacing(ctx,s,1);
    else if(s.facing>=.99) drawFacing(ctx,s,-1);
    else {
      const a=ctx.globalAlpha;
      ctx.globalAlpha=a*(1-s.facing);drawFacing(ctx,s,1);
      ctx.globalAlpha=a*s.facing;drawFacing(ctx,s,-1);ctx.globalAlpha=a;
    }
    ctx.restore();ctx.globalAlpha=entryAlpha;
  }
  window.Canopy={
    async load(loadImage) {
      blendSurface=typeof OffscreenCanvas==='undefined'?document.createElement('canvas'):new OffscreenCanvas(440,390);
      blendSurface.width=440;blendSurface.height=390;blend=blendSurface.getContext('2d');
      const names=[...groups.map(g=>g[0]),'perch','sparrow-look','pinion','flank'];
      await Promise.all(names.map(async name=>{assets[name]=await loadImage('canopy/'+name+'.webp');}));
    },
    draw(ctx,t,period=32) {
      const time=((t%period)+period)%period;
      ctx.save();paintLeaves(ctx,time,period);bird(ctx,time*32/period);ctx.restore();
    }
  };
}());
