/* The two cloth atlases are local deformations of the painted house, including its transparent hems. */
(() => {
  'use strict';
  const frames = 256;
  const columns = 16;
  const gutter = 2;
  const details = [
    { name: 'upstairs', x: 13599, y: 938, w: 124, h: 80 },
    { name: 'downstairs', x: 13304, y: 1476, w: 66, h: 150 }
  ];
  let curtains;

  async function load(loadImage) {
    curtains = await Promise.all(details.map(async part => {
      const atlas = await loadImage('breeze/' + part.name + '.webp');
      const tileWidth = part.w + 2 * gutter;
      const tileHeight = part.h + 2 * gutter;
      if (atlas.width !== columns * tileWidth || atlas.height !== frames / columns * tileHeight) {
        throw new Error('Unexpected dimensions in the ' + part.name + ' curtain atlas.');
      }
      return { ...part, atlas, tileWidth, tileHeight };
    }));
  }

  function paint(ctx, part, frame) {
    const x = frame % columns * part.tileWidth + gutter;
    const y = Math.floor(frame / columns) * part.tileHeight + gutter;
    ctx.drawImage(part.atlas, x, y, part.w, part.h, part.x, part.y, part.w, part.h);
  }

  function draw(ctx, t, period = 32) {
    if (!curtains || !Number.isFinite(t) || !Number.isFinite(period) || period <= 0) return;
    const elapsed = ((t % period) + period) % period;
    if (elapsed === 0) return;
    const position = elapsed / period * frames;
    const frame = Math.floor(position);
    const blend = position - frame;
    const opacity = ctx.globalAlpha;
    ctx.save();
    for (const part of curtains) {
      ctx.globalAlpha = opacity;
      paint(ctx, part, frame);
      if (blend > 0) {
        ctx.globalAlpha = opacity * blend;
        paint(ctx, part, (frame + 1) % frames);
      }
    }
    ctx.restore();
  }

  window.PondBreeze = { load, draw };
})();
