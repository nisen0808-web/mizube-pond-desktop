/* Brief rotations of the rabbit's upright ear; its head and the second ear are fixed. */
(() => {
  'use strict';
  const width = 130, height = 207, gutter = 2, columns = 7;
  let sheet;
  const flicks = [
    [[5.65,0],[5.83,-.12],[5.99,.93],[6.23,.76],[6.68,.19],[6.96,-.055],[7.24,0]],
    [[23.8,0],[24.02,.1],[24.28,-.80],[24.69,-.63],[25.12,-.14],[25.38,.03],[25.57,0]]
  ];

  async function load(loadImage) {
    const resource = await loadImage('shorelife/ear.webp');
    if (resource.width !== columns * (width + 2*gutter) ||
        resource.height !== columns * (height + 2*gutter)) {
      throw new Error('Unexpected dimensions for the rabbit ear atlas.');
    }
    sheet = resource;
  }

  function pose(seconds) {
    for (const action of flicks) {
      if (seconds <= action[0][0] || seconds >= action[action.length-1][0]) continue;
      for (let i = 1; i < action.length; i++) {
        const [end, next] = action[i];
        if (seconds > end) continue;
        const [start, previous] = action[i-1];
        const t = (seconds-start)/(end-start);
        return previous + (next-previous)*t*t*(3-2*t);
      }
    }
    return 0;
  }

  function paint(ctx, frame) {
    const sx = (frame % columns) * (width + 2*gutter) + gutter;
    const sy = Math.floor(frame/columns) * (height + 2*gutter) + gutter;
    ctx.drawImage(sheet,sx,sy,width,height,3309,3335,width,height);
  }

  function draw(ctx, time, period = 32) {
    if (!sheet || !Number.isFinite(time) || !Number.isFinite(period) || period<=0) return;
    const t = ((time%period)+period)%period/period*32;
    const lean = pose(t);
    if (Math.abs(lean) < .00001) return;
    const index = 24 + 24*lean;
    const frame = Math.floor(index);
    const blend = index-frame;
    const opacity = ctx.globalAlpha;
    ctx.save();
    paint(ctx,frame);
    if (blend > 0) {
      ctx.globalAlpha = opacity*blend;
      paint(ctx,frame+1);
    }
    ctx.restore();
  }

  window.PondShoreLife = { load, draw };
})();
