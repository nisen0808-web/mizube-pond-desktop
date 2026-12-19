/* Both koi are extracted from the original painting, down to their individual marking patterns. */
(() => {
  'use strict';
  const tau=2*Math.PI;
  const tracks=[
    {clear:[8220,3620],sprite:[8405,3678,8890,3964],shadow:[8420,3940,8726,4028],forward:[-376,170],a:264,b:149,
     start:.16,rhythm:.54,strokes:29},
    {clear:[9260,3700],sprite:[9344,3825,9810,4099],shadow:[9320,4050,9673,4166],forward:[-360,155],a:228,b:135,
     start:-.84,rhythm:3.15,strokes:24}
  ];
  let loaded;
  async function load(loadImage) {
    const images=await Promise.all(tracks.map(async (track,i)=>{
      const [water,atlas,sand,shade]=await Promise.all(['water','koi','sand','shade'].map(
        name=>loadImage('fish/'+name+'-'+i+'.png')));
      const [x,y,right,bottom]=track.sprite;
      const w=right-x,h=bottom-y;
      if(atlas.width!==8*w || atlas.height!==4*h) throw Error('Invalid koi atlas '+i);
      return {water,atlas,sand,shade,w,h,x:x+w/2,y:y+h/2};
    }));
    loaded=images;
  }
  function sample(track,f) {
    const v=f*tau;
    const clock=v+.19*(Math.sin(v+track.rhythm)-Math.sin(track.rhythm))
                 +.045*(Math.sin(2*v+.6*track.rhythm)-Math.sin(.6*track.rhythm));
    const a0=track.start, a1=a0+clock;
    const initialTangent=Math.atan2(track.b*Math.sin(a0),track.a*Math.cos(a0));
    const tangent=Math.atan2(track.b*Math.sin(a1),track.a*Math.cos(a1));
    const heading=Math.atan2(track.forward[1],track.forward[0]);
    const frame=heading-initialTangent;
    const forward=track.a*(Math.sin(a1)-Math.sin(a0));
    const across=track.b*(Math.cos(a0)-Math.cos(a1));
    const dx=Math.cos(frame)*forward-Math.sin(frame)*across;
    const dy=Math.sin(frame)*forward+Math.cos(frame)*across;
    const turn=tangent-initialTangent;
    // Give the peduncle a short series of strokes, then a glide. This phase
    // always progresses and completes an integer number of strokes over a lap.
    const beat=track.strokes*v+1.65*(Math.sin(4*v+track.rhythm)-Math.sin(track.rhythm))
                +.33*(Math.sin(7*v-track.rhythm)+Math.sin(track.rhythm));
    const step=((Math.round(32*beat/tau)%32)+32)%32;
    return {dx,dy,turn,step};
  }
  function draw(ctx,seconds,period=32) {
    if(!loaded) return;
    const f=((seconds%period)+period)%period/period;
    if(f===0) return;
    ctx.save();
    for(let i=0;i<tracks.length;i++){
      const [x,y]=tracks[i].clear;
      ctx.drawImage(loaded[i].water,x,y);
      const [sx,sy]=tracks[i].shadow;
      ctx.drawImage(loaded[i].sand,sx,sy);
    }
    for(let i=0;i<tracks.length;i++){
      const at=loaded[i],p=sample(tracks[i],f),[sx,sy,ox,oy]=tracks[i].shadow;
      ctx.save();
      ctx.translate(ox+p.dx,oy+p.dy*.88);
      // Pond-floor projection shortens the vertical axis of the shadow as it turns.
      ctx.scale(1,.68);ctx.rotate(p.turn);ctx.scale(1,1/.68);
      ctx.drawImage(at.shade,sx-ox,sy-oy);
      ctx.restore();
    }
    for(let i=0;i<tracks.length;i++){
      const at=loaded[i],p=sample(tracks[i],f);
      ctx.save();
      ctx.translate(at.x+p.dx,at.y+p.dy);
      ctx.rotate(p.turn);
      ctx.drawImage(at.atlas,(p.step%8)*at.w,Math.floor(p.step/8)*at.h,at.w,at.h,
        -at.w/2,-at.h/2,at.w,at.h);
      ctx.restore();
    }
    ctx.restore();
  }
  window.PondFish={load,draw};
})();

