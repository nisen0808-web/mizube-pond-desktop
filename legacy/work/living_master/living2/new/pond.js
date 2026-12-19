/* Distort the scene already composited for this frame, so moving objects keep their own reflections. */
(() => {
  "use strict";

  const artWidth = 1536;
  const artHeight = 432;
  const waterTop = 193;
  const waterHeight = artHeight - waterTop;
  const tau = 2 * Math.PI;
  const canvas = () => document.createElement("canvas");
  const clamp = (value, lo, hi) => Math.min(hi, Math.max(lo, value));
  let mask, sourceBand, sourceContext, gpu, fallback, fallbackContext;
  let brush, wind, windContext;
  const ease = x => { const k=clamp(x,0,1); return k*k*(3-2*k); };
  const packets = [];
  {
    let seed=384761;
    const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
    for(let row=0;row<7;row++) for(let col=0;col<13;col++) {
      const depth=(row+.08+.84*random())/7;
      const g={x:(col+random())*134-88,y:207+223*Math.pow(depth,1.20),depth,
        laps:3+Math.floor(random()*3), start:random(),distance:93+104*depth+46*random(),
        pitch:(random()-.38)*.044, heading:2+7*random(), drift:random()*tau,
        strength:.65+.52*random(), marks:[]};
      const rows=2+Math.floor(random()*3), gap=1.3+4.8*depth+2.3*random();
      for(let j=0;j<rows;j++){
        const count=1+Math.floor(random()*3), bias=(random()-.5)*(26+28*depth);
        for(let n=0;n<count;n++){
          const lane=(n-(count-1)/2)*(14+20*depth+random()*13)+bias;
          g.marks.push({i:Math.floor(random()*48),lane, across:j*gap+lane*g.pitch+(random()-.5)*(.6+depth),
            len:(12+34*random())*(.72+.90*depth),thick:(2.2+2.4*random())*(.53+.94*depth),
            gain:.50+.64*random(),lead:(random()-.5)*.21+j*.051,phase:random()*tau,
            stretch:.77+.37*random()});
        }
      }
      packets.push(g);
    }
  }
  let mode = "pending";
  let deviceWidth = 0, deviceHeight = 0, bandTop = 0, bandHeight = 0;
  let lastSourceWidth = 0, lastSourceHeight = 0;

  const vertex = `
    attribute vec2 pos;
    varying vec2 uv;
    void main() {
      uv = vec2(pos.x * .5 + .5, .5 - pos.y * .5);
      gl_Position = vec4(pos, 0., 1.);
    }`;

  const fragment = `
    precision highp float;
    varying vec2 uv;
    uniform sampler2D painting;
    uniform sampler2D shore;
    uniform float phase;
    const vec2 size = vec2(1536., 239.);
    vec3 waves(vec2 p, float q, float s) {
      float gust=.84+.16*sin(p.x*.009-q*.022-s*2.);
      float a=q*.61-p.x*.036+1.20*sin(p.x*.012+q*.064-s)+s*4.;
      float b=q*1.32-p.x*.055+.73*sin(p.x*.025-q*.088+s*2.)+s*6.;
      float c=q*.275+p.x*.008+.76*sin(p.x*.008+s)-s*2.;
      return vec3(sin(a)+.13*sin(2.*a+.5),sin(b),sin(c))*gust;
    }
    void main() {
      float m = texture2D(shore, uv).a;
      if (m < .002) { gl_FragColor = vec4(0.); return; }
      vec2 p = vec2(uv.x * size.x, 193. + uv.y * size.y);
      float z = clamp((p.y - 202.) / 219., 0., 1.);
      // Shorter, slower apparent travel at the distant shore. Broader crests in the near field.
      float q=112.*log(1.+max(0.,p.y-202.)/88.);
      vec3 d=waves(p,q,phase)-waves(p,q,0.);
      float dx=dot(d,vec3(1.03+1.29*z,.42+.54*z,.63+.93*z));
      float dy=dot(d,vec3(.27+.43*z,-.115-.19*z,.14+.30*z));
      vec3 c = texture2D(painting, clamp(uv + m*vec2(dx,dy)/size, 0., 1.)).rgb;
      float face=dot(d,vec3(.47,.29,.22))*(.043+.015*z)*m;
      c=clamp(c+face*(.25+.75*(vec3(1.)-c))*vec3(.34,.70,.79),0.,1.);
      float coverage = smoothstep(.002, .37, m);
      gl_FragColor = vec4(c * coverage, coverage);
    }`;

  function compile(gl, type, src) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, src);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) {
      throw new Error(gl.getShaderInfoLog(shader));
    }
    return shader;
  }

  function texture(gl, unit) {
    const tex = gl.createTexture();
    gl.activeTexture(unit);
    gl.bindTexture(gl.TEXTURE_2D, tex);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    return tex;
  }

  function initGPU() {
    const view = canvas();
    const gl = view.getContext("webgl", {alpha:true, premultipliedAlpha:true,
      antialias:false, depth:false, stencil:false, preserveDrawingBuffer:false});
    if (!gl) return null;
    const program = gl.createProgram();
    gl.attachShader(program, compile(gl, gl.VERTEX_SHADER, vertex));
    gl.attachShader(program, compile(gl, gl.FRAGMENT_SHADER, fragment));
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program));
    gl.useProgram(program);
    const vertices = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, vertices);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1,-1, 1,-1, -1,1, 1,1]), gl.STATIC_DRAW);
    const pos = gl.getAttribLocation(program,"pos");
    gl.enableVertexAttribArray(pos);
    gl.vertexAttribPointer(pos,2,gl.FLOAT,false,0,0);
    const art = texture(gl,gl.TEXTURE0);
    texture(gl,gl.TEXTURE1);
    gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
    gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,mask);
    gl.uniform1i(gl.getUniformLocation(program,"painting"),0);
    gl.uniform1i(gl.getUniformLocation(program,"shore"),1);
    gl.disable(gl.BLEND);
    view.addEventListener("webglcontextlost", event => {
      event.preventDefault();
      startFallback();
    });
    return {gl, view, art, phase:gl.getUniformLocation(program,"phase"),
      maximum:Math.min(gl.getParameter(gl.MAX_TEXTURE_SIZE),gl.getParameter(gl.MAX_VIEWPORT_DIMS)[0]),
      width:0, height:0};
  }

  function startFallback() {
    gpu = null;
    mode = "2d";
    if (!fallback) {
      fallback = canvas();
      fallbackContext = fallback.getContext("2d",{alpha:true});
    }
    lastSourceWidth = 0;
  }

  async function load(loadImage) {
    [mask,brush] = await Promise.all([loadImage("pond/shore.png"),loadImage("pond/brushwater.png")]);
    if (!mask || mask.width !== 3072 || mask.height !== 478) {
      throw new Error("The painted pond shoreline mask could not be loaded.");
    }
    sourceBand = canvas();
    sourceContext = sourceBand.getContext("2d",{alpha:false});
    wind=canvas();windContext=wind.getContext("2d",{alpha:true});
    try { gpu = initGPU(); } catch (_) { gpu = null; }
    if (gpu) mode = "webgl";
    else startFallback();
  }

  function resize(w,h) {
    if (w === lastSourceWidth && h === lastSourceHeight) return;
    lastSourceWidth = w;
    lastSourceHeight = h;
    deviceWidth = w;
    deviceHeight = h;
    bandTop = Math.floor(h * waterTop / artHeight);
    bandHeight = h - bandTop;
    const limit = gpu ? Math.min(7680,gpu.maximum) : 3840;
    const sampleWidth = Math.max(1,Math.min(limit,w));
    const sampleHeight = Math.max(1,Math.round(bandHeight * sampleWidth / w));
    sourceBand.width = sampleWidth;
    sourceBand.height = sampleHeight;
    sourceContext.imageSmoothingEnabled = true;
    wind.width=Math.min(3840,w);
    wind.height=Math.max(1,Math.round(wind.width*bandHeight/w));
    if (!gpu) {
      fallback.width = sampleWidth;
      fallback.height = sampleHeight;
      return;
    }
    const {gl,view,art} = gpu;
    view.width = sampleWidth;
    view.height = sampleHeight;
    gl.viewport(0,0,sampleWidth,sampleHeight);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D,art);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,sampleWidth,sampleHeight,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
  }

  function renderGPU(phase) {
    const {gl,view,art} = gpu;
    if (gl.isContextLost()) throw new Error("Water graphics context was lost.");
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D,art);
    gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,gl.RGBA,gl.UNSIGNED_BYTE,sourceBand);
    gl.uniform1f(gpu.phase,phase);
    gl.drawArrays(gl.TRIANGLE_STRIP,0,4);
    return view;
  }

  function field(x,q,z,phase) {
    const evalAt=s=>{
      const a=q*.61-x*.036+1.2*Math.sin(x*.012+q*.064-s)+s*4;
      const b=q*1.32-x*.055+.73*Math.sin(x*.025-q*.088+s*2)+s*6;
      const c=q*.275+x*.008+.76*Math.sin(x*.008+s)-s*2;
      return (.84+.16*Math.sin(x*.009-q*.022-s*2))*(
        (1.03+1.29*z)*(Math.sin(a)+.13*Math.sin(2*a+.5))+(.42+.54*z)*Math.sin(b)+(.63+.93*z)*Math.sin(c));
    };
    return evalAt(phase)-evalAt(0);
  }

  function render2D(phase) {
    const w = sourceBand.width, h=sourceBand.height, ctx=fallbackContext;
    // Narrow scanline bands, with shared source coordinates at adjacent tile edges.
    // No copy of the full desktop, pixel readback, or per-frame canvas allocation.
    const rows = Math.min(h,182), columns = Math.min(18,Math.max(9,Math.ceil(w/185)));
    const sxScale=w/artWidth, syScale=h/waterHeight;
    ctx.globalCompositeOperation="source-over";
    for (let j=0;j<rows;j++) {
      const y0=Math.round(j*h/rows), y1=Math.round((j+1)*h/rows);
      const sceneY=waterTop+.5*(y0+y1)/syScale;
      const q=112*Math.log(1+Math.max(0,sceneY-202)/88);
      const z=clamp((sceneY-202)/219,0,1);
      const dy=syScale*((.32+.45*z)*(Math.sin(q*.61+4*phase)-Math.sin(q*.61))
                     +(.12+.23*z)*(Math.sin(q*1.32+6*phase)-Math.sin(q*1.32)));
      const srcY=clamp(y0+dy,0,h-(y1-y0));
      let x0=0, srcX0=0;
      for (let i=1;i<=columns;i++) {
        const x1=Math.round(i*w/columns);
        const dx=field(x1/sxScale,q,z,phase)*sxScale;
        const srcX1=i===columns?w:clamp(x1+dx,srcX0+1,w);
        ctx.drawImage(sourceBand,srcX0,srcY,srcX1-srcX0,y1-y0,x0,y0,x1-x0,y1-y0);
        x0=x1;
        srcX0=srcX1;
      }
    }
    ctx.globalCompositeOperation="destination-in";
    ctx.drawImage(mask,0,0,w,h);
    ctx.globalCompositeOperation="source-over";
    return fallback;
  }

  function draw(ctx,seconds,period=32,source=ctx.canvas) {
    if (!mask || !ctx || !Number.isFinite(seconds) || !(period>0)) return;
    const part=((seconds%period)+period)%period/period;
    if (part<1e-9 || 1-part<1e-9) return;
    const w=ctx.canvas.width, h=ctx.canvas.height;
    if (!w || !h) return;
    resize(w,h);
    const capture=() => sourceContext.drawImage(source,0,source.height*bandTop/deviceHeight,
      source.width,source.height*bandHeight/deviceHeight,0,0,sourceBand.width,sourceBand.height);
    capture();
    let overlay;
    if (gpu) {
      try { overlay = renderGPU(tau*part); }
      catch (_) {
        // Some file:// hosts allow 2D painting but prohibit WebGL uploads of local image pixels.
        startFallback();
        resize(w,h);
        capture();
      }
    }
    if (!overlay) overlay=render2D(tau*part);
    ctx.save();
    ctx.setTransform(1,0,0,1,0,0);
    ctx.globalAlpha=1;
    ctx.globalCompositeOperation="source-over";
    ctx.drawImage(overlay,0,bandTop,deviceWidth,bandHeight);
    ctx.drawImage(paintCrests(part),0,bandTop,deviceWidth,bandHeight);
    ctx.restore();
  }

  // Source brush strokes rise and disperse in a diagonal gust. Each broken front
  // shares motion with its neighbours and changes its length over the packet's life.
  function paintCrests(f){
    const t=f*tau, visible=ease(Math.min(f,1-f)*32/.82), c=windContext;
    c.setTransform(1,0,0,1,0,0);c.clearRect(0,0,wind.width,wind.height);
    c.setTransform(wind.width/artWidth,0,0,wind.height/waterHeight,0,-waterTop*wind.height/waterHeight);
    for(const g of packets){
      const phase=f*g.laps+g.start, p=phase-Math.floor(phase), life=Math.sin(Math.PI*p);
      const pulses=.75+.25*Math.sin(t*2+g.drift+.009*g.x);
      const gx=g.x+(p-.5)*g.distance+17*Math.sin(t+g.drift);
      const gy=g.y+(p-.5)*g.heading+1.7*Math.sin(t+g.drift*.65);
      for(const r of g.marks){
        const local=(p-r.lead+.14)/1.09;
        if(local<=0||local>=1)continue;
        const swell=Math.sin(Math.PI*local);
        const env=ease(swell*1.23)*life*pulses*g.strength*visible;
        if(env<.018)continue;
        const x=gx+r.lane*(.78+.36*local)+2.6*Math.sin(t*3+r.phase);
        const y=gy+r.across+.6*Math.sin(t*2+r.phase+p*1.9);
        const len=r.len*(.66+.39*swell)*r.stretch, thick=r.thick*(.72+.39*swell);
        c.globalAlpha=Math.min(.83,(.32+.30*g.depth)*env*r.gain);
        c.drawImage(brush,(r.i%8)*144,Math.floor(r.i/8)*36,144,36,x-len/2,y-thick/2,len,thick);
      }
    }
    c.globalAlpha=1;c.setTransform(1,0,0,1,0,0);
    c.globalCompositeOperation="destination-in";c.drawImage(mask,0,0,wind.width,wind.height);
    c.globalCompositeOperation="source-over";return wind;
  }

  window.PondFlow={load,draw,get renderer(){return mode;}};
})();
