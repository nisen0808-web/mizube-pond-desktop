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
    float travel(float shape, float frequency) {
      return sin(shape + frequency * phase) - sin(shape);
    }
    void main() {
      float m = texture2D(shore, uv).a;
      if (m < .002) { gl_FragColor = vec4(0.); return; }
      vec2 p = vec2(uv.x * size.x, 193. + uv.y * size.y);
      float z = clamp((p.y - 202.) / 219., 0., 1.);
      // Shorter, slower apparent travel at the distant shore. Broader crests in the near field.
      float q = 102. * log(1. + max(0., p.y - 201.) / 92.);
      float longWave = q*.83 + p.x*.026 + 1.17*sin(p.x*.0106 + q*.081);
      float crossWave = q*1.67 - p.x*.023 + .61*sin(p.x*.032 + q*.066);
      float swell = q*.31 + p.x*.011 + .55*sin(p.x*.015 - q*.045);
      float dx = (.43+.59*z)*travel(longWave, 4.)
               + (.23+.35*z)*travel(crossWave, -5.)
               + (.18+.48*z)*travel(swell, 2.);
      float dy = (.09+.19*z)*travel(longWave+.8, 4.)
               + (.045+.10*z)*travel(crossWave+1.13, -5.)
               + (.055+.13*z)*travel(swell+2.13, 2.);
      vec3 c = texture2D(painting, clamp(uv + m*vec2(dx,dy)/size, 0., 1.)).rgb;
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
    mask = await loadImage("water/shore.png");
    if (!mask || mask.width !== 3072 || mask.height !== 478) {
      throw new Error("The painted pond shoreline mask could not be loaded.");
    }
    sourceBand = canvas();
    sourceContext = sourceBand.getContext("2d",{alpha:false});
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
    const a = q*.83+x*.026+1.17*Math.sin(x*.0106+q*.081);
    const b = q*1.67-x*.023+.61*Math.sin(x*.032+q*.066);
    const c = q*.31+x*.011+.55*Math.sin(x*.015-q*.045);
    return (.43+.59*z)*(Math.sin(a+4*phase)-Math.sin(a))
         + (.23+.35*z)*(Math.sin(b-5*phase)-Math.sin(b))
         + (.18+.48*z)*(Math.sin(c+2*phase)-Math.sin(c));
  }

  function render2D(phase) {
    const w = sourceBand.width, h=sourceBand.height, ctx=fallbackContext;
    // Narrow scanline bands, with shared source coordinates at adjacent tile edges.
    // No copy of the full desktop, pixel readback, or per-frame canvas allocation.
    const rows = Math.min(h,190), columns = Math.min(10,Math.max(4,Math.ceil(w/300)));
    const sxScale=w/artWidth, syScale=h/waterHeight;
    ctx.globalCompositeOperation="source-over";
    for (let j=0;j<rows;j++) {
      const y0=Math.round(j*h/rows), y1=Math.round((j+1)*h/rows);
      const sceneY=waterTop+.5*(y0+y1)/syScale;
      const q=102*Math.log(1+Math.max(0,sceneY-201)/92);
      const z=clamp((sceneY-202)/219,0,1);
      const dy=syScale*((.085+.21*z)*(Math.sin(q*.68+4*phase)-Math.sin(q*.68))
                     +(.05+.12*z)*(Math.sin(q*1.31-5*phase)-Math.sin(q*1.31)));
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
    ctx.restore();
  }

  window.PondWater={load,draw,get renderer(){return mode;}};
})();
