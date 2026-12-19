/* Four registered colour scripts for the painted plate. Never re-sample a previous season. */
(() => {
  'use strict';
  const seasons = ['spring', 'summer', 'autumn', 'winter'];
  const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
  function smooth(a, b, x) {
    const t = clamp((x - a) / (b - a));
    return t * t * (3 - 2 * t);
  }
  const mix = (x, y, t) => x + (y - x) * t;
  function canvas(w, h) {
    const c = document.createElement('canvas');
    c.width = w; c.height = h;
    return c;
  }
  function noise(x, y, seed) {
    const ix = Math.floor(x), iy = Math.floor(y);
    function knot(i, j) {
      let n = Math.imul(i, 374761393) + Math.imul(j, 668265263) + seed * 131;
      n = Math.imul(n ^ (n >>> 13), 1274126177);
      return ((n ^ (n >>> 16)) >>> 0) / 4294967295;
    }
    const tx = smooth(0, 1, x - ix), ty = smooth(0, 1, y - iy);
    return mix(mix(knot(ix, iy), knot(ix + 1, iy), tx),
               mix(knot(ix, iy + 1), knot(ix + 1, iy + 1), tx), ty);
  }

  // Paint ramps are deliberately monotone in brightness, including their dark ink end.
  function ramp(stops) {
    const table = new Float32Array(256 * 3);
    for (let i = 0, j = 1; i < 256; i++) {
      while (j < stops.length - 1 && i > stops[j][0]) j++;
      const lo = stops[j - 1], hi = stops[j], t = clamp((i - lo[0]) / (hi[0] - lo[0]));
      for (let c = 0; c < 3; c++) table[i * 3 + c] = mix(lo[c + 1], hi[c + 1], t);
    }
    return table;
  }
  const pigment = {
    summer: [
      ramp([[0,15,28,32],[50,30,62,65],[92,41,94,76],[143,76,137,87],[185,124,169,102],[223,181,203,130],[255,229,234,175]]),
      ramp([[0,22,34,30],[50,47,66,61],[92,62,101,73],[143,92,142,77],[185,148,181,87],[223,202,216,115],[255,239,238,168]])
    ],
    autumn: [
      ramp([[0,35,36,49],[48,79,53,58],[86,132,67,57],[132,189,87,54],[173,222,114,63],[210,240,155,80],[240,249,199,121],[255,255,226,166]]),
      ramp([[0,35,39,47],[48,75,65,54],[86,112,96,56],[132,158,122,54],[173,201,151,57],[210,234,184,79],[240,249,213,122],[255,252,232,167]])
    ],
    winter: [
      ramp([[0,30,38,54],[48,63,74,89],[92,87,100,113],[140,118,133,146],[185,151,163,170],[224,178,189,196],[255,206,213,211]]),
      ramp([[0,35,40,57],[48,72,74,89],[92,102,100,112],[140,134,129,138],[185,159,154,157],[224,184,178,176],[255,211,205,196]])
    ],
    snow: ramp([[0,72,89,119],[54,118,138,164],[100,157,178,197],[145,192,208,219],[184,219,229,232],[224,243,244,236],[255,252,251,239]])
  };
  function create(source, geometry = {}) {
    if (!source) throw new Error('PondPaint requires the painted landscape.');
    const srcWidth = source.naturalWidth || source.width, srcHeight = source.naturalHeight || source.height;
    if (!srcWidth || !srcHeight) throw new Error('The landscape must be loaded before PondPaint.create().');
    const width = Math.min(3840, srcWidth);
    const height = Math.max(1, Math.round(srcHeight * width / srcWidth));
    const cache = new Map([['spring', source]]);
    let sourcePixels, values, greens, dryGreens, map, hasPixels = true, warmToken = 0;
    const mapW = 401, mapH = 115;
    const waterAt = typeof geometry.water === 'function'
      ? (x,y) => geometry.water(x,y)
      : (x,y) => y > (typeof geometry.waterY === 'function' ? geometry.waterY(x) : 197) && y < 418;

    // Coarse masks have soft boundaries across a few painted pixels; the pigment
    // mask below still follows the exact line work at leaf and shoreline edges.
    function makeMasks() {
      if (map) return;
      map = new Float32Array(mapW * mapH * 3);
      for (let j = 0, k = 0; j < mapH; j++) {
        const v = j / (mapH - 1);
        for (let i = 0; i < mapW; i++, k += 3) {
          const u = i / (mapW - 1), x = u * 1600, y = v * 450;
          map[k] = waterAt(x, y) ? 1 : 0;
          const clump = .52 * noise(u * 12.8, v * 4.1, 701) +
                        .32 * noise(u * 34 + 3, v * 11.2, 297) + .16 * noise(u * 71, v * 24, 13);
          map[k+1] = smooth(.22, .76, clump);
          map[k+2] = .58 * noise(u * 25 + 29, v * 8.9, 81) + .42 * noise(u * 68, v * 21.8 + 3, 953);
        }
      }
      // The interactive bank defines where the animals can travel. Its outline
      // may sit a few pixels inside the painted reeds: soften only that mask.
      const blurred=new Float32Array(mapW*mapH);
      for(let y=0;y<mapH;y++) for(let x=0;x<mapW;x++){
        let sum=0;
        for(let dx=-3;dx<=3;dx++)sum+=map[(y*mapW+clamp(x+dx,0,mapW-1))*3]*(4-Math.abs(dx));
        blurred[y*mapW+x]=sum/16;
      }
      for(let y=0;y<mapH;y++) for(let x=0;x<mapW;x++){
        let sum=0;
        for(let dy=-3;dy<=3;dy++)sum+=blurred[clamp(y+dy,0,mapH-1)*mapW+x]*(4-Math.abs(dy));
        map[(y*mapW+x)*3]=sum/16;
      }
    }
    function readPaper() {
      if (sourcePixels || !hasPixels) return;
      const temp = canvas(width, height), ctx = temp.getContext('2d', {willReadFrequently:true});
      ctx.drawImage(source, 0, 0, width, height);
      try { sourcePixels = ctx.getImageData(0,0,width,height).data; }
      catch (e) { if (e.name !== 'SecurityError') throw e; hasPixels = false; }
      temp.width = temp.height = 1;
      if (!hasPixels) return;
      const size = width * height;
      values = new Uint8Array(size); greens = new Uint8Array(size); dryGreens = new Uint8Array(size);
      for (let p = 0, k = 0; p < size; p++, k += 4) {
        const r = sourcePixels[k], g = sourcePixels[k+1], b = sourcePixels[k+2];
        const y = values[p] = Math.round(.239*r + .647*g + .114*b);
        const ink = smooth(25, 75, y) * (1 - .55 * smooth(226, 252, y));
        // Sunlit golden grass is intentionally included; a red bridge or pink flower is not.
        const leaf = smooth(-11, 22, g - b) * smooth(-29, 1, g - r) * smooth(5, 34, Math.max(r,g)-b);
        const warmGrass = smooth(13, 49, r - b) * smooth(6, 35, g - b) * (1 - smooth(18,66,r - g));
        greens[p] = Math.round(255 * leaf * ink);
        dryGreens[p] = Math.round(255 * Math.max(leaf, warmGrass * .86) * ink);
      }
    }
    // File viewers that mark a local image opaque still get spatially separate
    // paper washes; no attempt to read or override the browser's origin policy.
    function localFallback(season) {
      const out = canvas(width,height), ctx = out.getContext('2d');
      ctx.drawImage(source,0,0,width,height);
      const wash = canvas(mapW,mapH), wc = wash.getContext('2d'), pixels = wc.createImageData(mapW,mapH);
      for (let j = 0, p = 0; j < mapH; j++) for(let i=0;i<mapW;i++,p++) {
        const water=map[p*3], clump=map[p*3+1], v=j/(mapH-1);
        let col, strength;
        if (water) {
          col=season==='winter'?[130,164,191]:season==='autumn'?[179,151,108]:[40,144,151];
          strength=season==='autumn'?.14:.23;
        } else {
          col=season==='winter'?[177,192,210]:season==='autumn'?[219,115+50*clump,51]:[62,129,84];
          strength=(season==='winter'?.37:season==='autumn'?.52:.23)*smooth(.04,.4,v);
        }
        for(let d=0;d<3;d++)pixels.data[p*4+d]=col[d];
        pixels.data[p*4+3]=Math.round(strength*255);
      }
      wc.putImageData(pixels,0,0);ctx.globalCompositeOperation='color';ctx.drawImage(wash,0,0,width,height);
      if(season==='winter') {ctx.globalCompositeOperation='screen';ctx.globalAlpha=.22;ctx.drawImage(wash,0,0,width,height);}
      wash.width=wash.height=1;
      return out;
    }

    function render(season) {
      makeMasks(); readPaper();
      if(!hasPixels) return localFallback(season);
      const out=canvas(width,height), ctx=out.getContext('2d'), result=ctx.createImageData(width,height);
      const rgb=result.data, data=sourcePixels, primary=pigment[season][0], secondary=pigment[season][1];
      const winter=season==='winter', autumn=season==='autumn';
      // Precompute interpolation positions so the same coarse map can drive
      // both the canopy and its reflected warm/cool patches.
      const mapX=new Uint16Array(width), xWeight=new Float32Array(width);
      for(let x=0;x<width;x++) {
        const m=x/Math.max(1,width-1)*(mapW-1);mapX[x]=Math.min(mapW-2,Math.floor(m));xWeight[x]=m-mapX[x];
      }
      const stride=Math.max(1,Math.round(width/1100))*width;
      for(let y=0,p=0,k=0;y<height;y++) {
        const v=y/Math.max(1,height-1), my=v*(mapH-1), j=Math.min(mapH-2,Math.floor(my)), dy=my-j;
        const groundBand=smooth(.34,.65,v), distance=1-.25*(1-smooth(.21,.49,v));
        const flowerBank=smooth(.54,.76,v);
        for(let x=0;x<width;x++,p++,k+=4) {
          const a=(j*mapW+mapX[x])*3, b=a+mapW*3, f=xWeight[x];
          const wetRegion=mix(mix(map[a],map[a+3],f),mix(map[b],map[b+3],f),dy);
          const copse=mix(mix(map[a+1],map[a+4],f),mix(map[b+1],map[b+4],f),dy);
          const broken=mix(mix(map[a+2],map[a+5],f),mix(map[b+2],map[b+5],f),dy);
          let r=data[k], g=data[k+1], blue=data[k+2];
          // Clear blue/aqua reflections can be trusted. Even inside a coarse
          // water polygon, ochre grasses or bright green lily leaves keep their
          // dry pigment and don't acquire a rectangular water glaze.
          const water=wetRegion*(.12+.88*smooth(-42,52,blue-Math.min(r,g)));
          const tone=values[p], z=tone*3;
          const green=mix(dryGreens[p],greens[p],water)/255;
          // Green objects painted inside the water include reflections and lily pads.
          // They retain a transparent, cooler glaze than nearby dry foliage.
          const warmWeight=autumn?clamp(.16+.70*copse+.12*groundBand):.17+.56*copse;
          const paintWeight=green*(winter?.96:autumn?.95:.76)*distance*(1-water*(winter?.64:.73));
          let rr=mix(r,mix(primary[z],secondary[z],warmWeight),paintWeight);
          let gg=mix(g,mix(primary[z+1],secondary[z+1],warmWeight),paintWeight);
          let bb=mix(blue,mix(primary[z+2],secondary[z+2],warmWeight),paintWeight);
          const air=(1-water)*smooth(10,80,Math.min(g,blue)-r)*smooth(75,180,tone);
          const light=smooth(30,170,tone);
          if(winter) {
            const sat=Math.max(r,g,blue)-Math.min(r,g,blue);
            const stone=(1-smooth(27,72,sat))*groundBand*(1-smooth(18,62,blue-r));
            const dry=(1-water)*Math.max(green,stone*.75);
            const localRelief=values[Math.min(values.length-1,p+stride)]-tone;
            const top=clamp((tone-(117+34*broken+16*copse))*.025 + .39 - clamp(localRelief/85,-.38,.47));
            const snow=clamp(dry*top*(.90+.13*broken));
            rr=mix(rr,pigment.snow[z],snow);gg=mix(gg,pigment.snow[z+1],snow);bb=mix(bb,pigment.snow[z+2],snow);
            // Cold water remains open, with paper whites and pen outlines distinct.
            const glaze=water*(.22+.18*light);
            rr=mix(rr,tone*.80+18,glaze)+air*6;
            gg=mix(gg,tone*.92+15,glaze)+air*3;
            bb=mix(bb,tone*1.02+23,glaze)+air*7;
          } else if(autumn) {
            const reflection=water*smooth(5,37,g-blue)*light;
            rr+=reflection*(7+14*copse)+air*7;gg+=reflection*2+air*2;bb-=reflection*(4+2*copse);
          } else {
            rr-=water*light*7+air*2;gg+=water*light*2;bb+=water*light*8+air*3;
          }
          if((winter||autumn)&&flowerBank>0&&(x<width*.42||x>width*.85)){
            const violet=smooth(14,58,blue-g)*smooth(-24,17,r-g);
            const orange=smooth(12,45,r-g)*smooth(26,72,g-blue);
            const flower=flowerBank*(1-water*.42)*Math.max(violet,orange)*smooth(35,104,tone);
            if(winter){
              rr=mix(rr,91+tone*.55,flower*.92);
              gg=mix(gg,101+tone*.54,flower*.92);
              bb=mix(bb,109+tone*.55,flower*.92);
            }else{
              rr=mix(rr,64+tone*.84,flower*.74);
              gg=mix(gg,45+tone*.58,flower*.74);
              bb=mix(bb,49+tone*.41,flower*.74);
            }
          }
          rgb[k]=rr;rgb[k+1]=gg;rgb[k+2]=bb;rgb[k+3]=data[k+3];
        }
      }
      ctx.putImageData(result,0,0);
      return out;
    }
    function get(season) {
      if(!seasons.includes(season))season='spring';
      if(!cache.has(season))cache.set(season,render(season));
      return cache.get(season);
    }
    function warm(sequence=seasons.slice(1)) {
      const serial=++warmToken, todo=sequence.filter(q=>seasons.includes(q)&&!cache.has(q));
      function next() {
        if(serial!==warmToken||!todo.length)return;
        get(todo.shift());
        if(todo.length)schedule(next);
      }
      function schedule(fn) {
        if(typeof window.requestIdleCallback==='function')window.requestIdleCallback(fn,{timeout:1400});
        else window.setTimeout(fn,90);
      }
      if(todo.length)schedule(next);
    }
    function dispose() {
      warmToken++;
      for(const plate of cache.values())if(plate!==source){plate.width=1;plate.height=1;}
      cache.clear();cache.set('spring',source);sourcePixels=values=greens=dryGreens=map=null;
    }
    return {get,warm,dispose};
  }
  window.PondPaint=Object.freeze({create});
})();
