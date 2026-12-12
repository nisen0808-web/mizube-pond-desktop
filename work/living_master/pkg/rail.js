(() => {
  'use strict';
  let layers;
  async function load(image) {
    layers = await Promise.all(window.PondRailLayers.map(async part => {
      const [sprite, clear, foreground] = await Promise.all([
        image(part.sprite), image(part.clear),
        Promise.all(part.occlusion.map(async patch => ({box:patch.box, art:await image(patch.file)})))
      ]);
      return {...part, sprite, clear, foreground};
    }));
  }
  function clean(ctx) {
    for (const part of layers) ctx.drawImage(part.clear,part.box[0],part.box[1]);
  }
  function draw(ctx,time,period) {
    const train=layers[0], start=train.box[0], length=train.box[2]-start;
    const left=-length-120, range=15360+120-left;
    const x=((start-left+time/period*range)%range+range)%range+left;
    const dx=x-start;
    for(const part of layers) {
      const dy=dx*.00125*(part.id==='train'?1:-1);
      const [l,t,r,b]=part.box;
      ctx.drawImage(part.sprite,l+dx,t+dy);
      for(const {box,art} of part.foreground) {
        const x0=Math.max(l+dx,box[0]), y0=Math.max(t+dy,box[1]);
        const x1=Math.min(r+dx,box[2]), y1=Math.min(b+dy,box[3]);
        if(x1>x0 && y1>y0)
          ctx.drawImage(art,x0-box[0],y0-box[1],x1-x0,y1-y0,x0,y0,x1-x0,y1-y0);
      }
    }
  }
  window.PondRail={load,clean,draw};
})();
