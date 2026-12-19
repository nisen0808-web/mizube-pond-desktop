/* Each atlas consists of 25 joint-specific wing poses of the original painted swallow. */
(() => {
  'use strict';
  const tau = 2 * Math.PI;
  const pad = 12;
  // Original illustration bounds and the individual flight and wing rhythms.
  const birds = [
    { box:[8196,366,8289,478], a:181, b:81, laps:2, phase:.35, curl:1.7, beats:119, bursts:4, wing:.3 },
    { box:[8495,199,8631,326], a:316, b:73, laps:2, phase:2.68, curl:4.1, beats:107, bursts:3, wing:2.2 },
    { box:[9051,335,9134,385], a:231, b:54, laps:3, phase:.76, curl:2.7, beats:123, bursts:5, wing:4.1 },
    { box:[9238,145,9330,231], a:296, b:42, laps:2, phase:-.29, curl:.1, beats:112, bursts:4, wing:5.4 },
    { box:[8644,509,8683,527], a:128, b:-30, laps:2, phase:2.88, curl:.4, beats:101, bursts:6, wing:1.2 },
    { box:[8855,453,8899,504], a:101, b:26, laps:2, phase:.44, curl:4.3, beats:128, bursts:5, wing:3.2 }
  ];
  let assets;
  const smooth = x => {
    const clamped = Math.max(0,Math.min(1,x));
    return clamped*clamped*(3-2*clamped);
  };
  function pose(bird, f) {
    const {a,b,laps,phase,curl} = bird;
    const theta = f*tau*laps;
    const dx = a*(Math.sin(theta+phase)-Math.sin(phase)
      + .085*(Math.sin(2*theta+curl)-Math.sin(curl)));
    const dy = b*(Math.cos(theta+phase)-Math.cos(phase)
      + .21*(Math.sin(2*theta+curl)-Math.sin(curl)));
    function direction(angle) {
      const along = Math.cos(angle+phase)+.17*Math.cos(2*angle+curl);
      const vertical = -Math.sin(angle+phase)+.42*Math.cos(2*angle+curl);
      const lean = Math.atan2(b*vertical,Math.max(a*.52,a*Math.abs(along)));
      return [along,lean];
    }
    const [along,lean] = direction(theta);
    const [initialAlong,initialLean] = direction(0);
    const facing = Math.tanh(5.2*along)*Math.sign(initialAlong)/Math.abs(Math.tanh(5.2*initialAlong));
    // Short bursts of wingbeats alternate with glides. Every oscillator has
    // an integer cycle count, so all position and motion match at the seam.
    const envelope = smooth((Math.sin(tau*f*bird.bursts+bird.curl)+.4)*1.15);
    const relaxed = smooth(Math.sin(Math.PI*f)*60);
    const beat = Math.sin(tau*f*bird.beats+bird.wing);
    const sweep = beat*(.08+.92*envelope)*relaxed;
    return {
      dx, dy:dy+.055*b*sweep,
      angle:.59*(lean*Math.tanh(4.8*along)-initialLean*Math.tanh(4.8*initialAlong)),
      facing:Math.max(-1,Math.min(1,facing)), frame:Math.round(12+12*sweep)
    };
  }
  async function load(loadImage) {
    const pending = await Promise.all(birds.map(async (b,i) => {
      const [clear,atlas] = await Promise.all([
        loadImage('birds/clear-'+(i+1)+'.png'),
        loadImage('birds/wings-'+(i+1)+'.png')
      ]);
      const [x,y,r,bottom]=b.box, w=r-x+2*pad, h=bottom-y+2*pad;
      if (atlas.width !== 5*w || atlas.height !== 5*h || clear.width!==w || clear.height!==h)
        throw new Error('Unexpected dimensions for painted swallow '+(i+1));
      return {clear,atlas, x:x-pad,y:y-pad, w,h};
    }));
    assets=pending;
  }
  function draw(ctx, seconds, period=32) {
    if (!assets) return;
    const f=((seconds%period)+period)%period/period;
    ctx.save();
    for(const item of assets) ctx.drawImage(item.clear,item.x,item.y);
    // Farther birds pass behind the nearer birds, independent of their phase.
    for (const i of [4,5,2,3,0,1]) {
      const b=birds[i], item=assets[i], p=pose(b,f);
      const sx=(p.frame%5)*item.w, sy=Math.floor(p.frame/5)*item.h;
      if(f===0) {
        ctx.drawImage(item.atlas,sx,sy,item.w,item.h,item.x,item.y,item.w,item.h);
        continue;
      }
      ctx.save();
      ctx.translate(item.x+item.w/2+p.dx,item.y+item.h/2+p.dy);
      ctx.rotate(p.angle);
      ctx.scale(p.facing,1);
      ctx.drawImage(item.atlas,sx,sy,item.w,item.h,-item.w/2,-item.h/2,item.w,item.h);
      ctx.restore();
    }
    ctx.restore();
  }
  window.PondBirds={load,draw};
})();

