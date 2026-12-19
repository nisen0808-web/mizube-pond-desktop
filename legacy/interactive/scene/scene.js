/* Tidal Observatory. Coordinates inside this module are normalized from top left. */
(() => {
  'use strict';
  const artRoot = new URL('assets/', document.currentScript.src);
  const ART_ASPECT = 2172 / 611;
  const defaults = {waves: .54, stars: .52, warmth: .5, mist: .19};
  const clamp = (x, lo = 0, hi = 1) => Math.max(lo, Math.min(hi, x));
  const imageFrom = url => new Promise((resolve, reject) => {
    const image = new Image();
    image.onload = () => resolve(image);
    image.onerror = () => reject(new Error('Scene image unavailable'));
    image.src = url;
  });
  let artwork;
  function loadArtwork() {
    if (artwork) return artwork;
    // A vanilla file:// document cannot always upload local images as GL textures.
    // A bundled, local script supplies the same compressed bytes in that case.
    artwork = (async () => {
      if (location.protocol !== 'file:') {
        return Promise.all([imageFrom(new URL('sea.webp', artRoot)), imageFrom(new URL('zones.png', artRoot))]);
      }
      if (!window.TidalLocalArt) await new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.onload = resolve;
        script.onerror = reject;
        script.src = new URL('local-art.js', artRoot);
        document.head.append(script);
      });
      return Promise.all([imageFrom(window.TidalLocalArt.sea), imageFrom(window.TidalLocalArt.zones)]);
    })();
    return artwork;
  }

  const vertex = `
    attribute vec2 corner;
    varying vec2 uv;
    void main() { gl_Position = vec4(corner,0.,1.); uv=vec2(corner.x,-corner.y)*.5+.5; }
  `;
  const fragment = `
    precision highp float;
    varying vec2 uv;
    uniform sampler2D photograph;
    uniform sampler2D zones;
    uniform vec2 crop;
    uniform vec2 pointer;
    uniform vec4 mood;
    uniform float clock;
    uniform vec4 splashes[5];
    uniform vec4 meteors[3];
    const float ASPECT=3.55483;
    const vec2 units=vec2(ASPECT,1.);
    float hash(vec2 p){
      vec3 q=fract(vec3(p.xyx)*vec3(.1031,.11369,.13787));
      q+=dot(q,q.yzx+19.19);
      return fract((q.x+q.y)*q.z);
    }
    float starField(vec2 p,float t) {
      vec2 grid=p*vec2(125.,35.);
      vec2 cell=floor(grid);
      float seed=hash(cell);
      vec2 q=fract(grid)-(.13+.74*vec2(hash(cell+4.12),hash(cell-7.49)));
      float strength=.60+.40*sin(t*(.4+seed)+seed*53.);
      float r=dot(q,q);
      return step(.907,seed)*strength*(.11*exp(-r*310.)+.52*exp(-r*2600.));
    }
    float streak(vec2 p, vec4 event) {
      float age=clock-event.z;
      if(age<0. || age>1.35) return 0.;
      float t=age/1.35;
      vec2 dir=normalize(vec2(event.w,.39));
      vec2 head=event.xy*units+dir*(.31*t+.29*t*t);
      vec2 q=p*units-head;
      float behind=-dot(q,dir);
      float side=abs(q.x*dir.y-q.y*dir.x);
      float fade=smoothstep(0.,.08,t)*(1.-smoothstep(.60,1.,t));
      float line=exp(-side*side/.0000016)*exp(-max(0.,behind)/(.026+.050*t))
                  *smoothstep(-.0015,.001,behind);
      return fade*(.90*line+.95*exp(-dot(q,q)/.000006));
    }
    void main() {
      vec2 p=.5+(uv-.5)*crop;
      p=.5+(p-.5)*.996;
      vec2 z=texture2D(zones,p).rg; // R = open water, G = unobstructed sky
      float depth=clamp((p.y-.704)/.296,0.,1.);
      float parallax=mix(.00035,.0016,depth);
      p+=pointer*vec2(parallax/ASPECT,parallax);
      vec2 delta=vec2(0.);
      float crest=0., light=0., splash=0.;
      if(z.r>.001 && depth>0.) {
        float y=log(1.+3.7*depth);
        float w1=sin(78.*y+3.3*sin(11.*p.x)+5.5*p.x-.57*clock);
        float w2=sin(144.*y-17.2*p.x+1.4*sin(6.2*p.x+20.*y)+.81*clock);
        float w3=sin(226.*y+25.*p.x-1.7*sin(5.8*p.x+8.*y)-1.04*clock);
        float swell=sin(32.*y+6.*p.x+2.2*sin(9.*p.x)-.30*clock);
        float amp=2.9*mood.x;
        float proximity=mix(.12,1.,sqrt(depth));
        delta=z.r*amp*vec2((.0004*w2+.00039*swell)*(1.+depth),
                (.0024*w1+.00145*w2+.00055*w3+.00155*swell)*proximity);
        crest=pow(max(0.,.70*w1+.22*w2+.08*w3),4.)*proximity*amp;
        light=(.032*w1+.020*w2+.012*swell)*amp;
        for(int i=0;i<5;i++) {
          vec4 drop=splashes[i];
          float age=clock-drop.z;
          if(age>=0. && age<3.4) {
            vec2 q=(p-drop.xy)*units;
            // Elliptical wave-fronts recede on the plane of the water.
            q.y*=mix(3.8,2.1,depth);
            float d=length(q)+.00001;
            float radius=.062*age+.025*sqrt(age);
            float offset=d-radius;
            float band=exp(-offset*offset/(.00020+.00014*age));
            float fade=exp(-.68*age)*smoothstep(0.,.08,age)*(1.-smoothstep(2.6,3.4,age));
            float ripple=sin(370.*offset)*band*fade;
            delta+=z.r*vec2(q.x/ASPECT,q.y*.55)/d*.0046*ripple;
            splash+=band*fade*(.22+.78*max(0.,cos(370.*offset)))*drop.w;
          }
        }
      }
      vec2 cirrus=z.g*.00065*vec2(sin(14.*p.y+.19*clock),.49*sin(9.*p.x+.37*clock));
      vec3 c=texture2D(photograph,clamp(p+delta+cirrus,.0001,.9999)).rgb;
      float luma=dot(c,vec3(.213,.715,.072));
      c*=1.+z.r*light;
      c+=z.r*(crest*(.10+.70*smoothstep(.05,.5,luma))*vec3(.014,.045,.059)
             +splash*vec3(.12,.29,.34));
      if(z.g>.001) {
        float sky=(1.-smoothstep(.42,.685,p.y))*(1.-smoothstep(.15,.54,luma));
        float sprinkles=starField(p,clock)*mood.y*1.85*sky;
        c+=z.g*sprinkles*vec3(.64,.84,1.);
      }
      if(p.y<.693) {
        float trail=0.;
        for(int i=0;i<3;i++) trail+=streak(p,meteors[i]);
        // Close meteors can cross the distant planet, but disappear behind the shore.
        float skyPlane=max(z.g,smoothstep(.45,.54,p.x)*(1.-smoothstep(.60,.675,p.y)));
        c+=trail*skyPlane*vec3(.76,.89,1.);
      }
      float veil=exp(-pow((p.y-.698)/.108,2.));
      float fogPattern=.63+.21*sin(12.8*p.x+3.8*depth+.19*clock)+.16*sin(18.*p.x-.32*clock);
      c=mix(c,vec3(.49,.58,.65),mood.w*.56*veil*fogPattern);
      float warmth=mood.z-.5;
      c*=vec3(1.+.38*warmth,1.+.07*warmth,1.-.37*warmth);
      c+=vec3(.050,.012,-.026)*warmth*(.34+.66*luma);
      gl_FragColor=vec4(clamp(c,0.,1.),1.);
    }
  `;

  function buildRenderer(gl, images) {
    const owned = [];
    function own(handle, cleanup) { owned.push(() => gl[cleanup](handle)); return handle; }
    const release=() => { while(owned.length) owned.pop()(); };
    try {
      function compile(kind, code) {
        const shader=own(gl.createShader(kind),'deleteShader');
        gl.shaderSource(shader, code); gl.compileShader(shader);
        if (!gl.getShaderParameter(shader,gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
        return shader;
      }
      const program=own(gl.createProgram(),'deleteProgram');
      gl.attachShader(program,compile(gl.VERTEX_SHADER,vertex));
      gl.attachShader(program,compile(gl.FRAGMENT_SHADER,fragment));
      gl.linkProgram(program);
      if (!gl.getProgramParameter(program,gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
      gl.useProgram(program);
      const quad=own(gl.createBuffer(),'deleteBuffer');
      gl.bindBuffer(gl.ARRAY_BUFFER,quad);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,3,-1,-1,3]),gl.STATIC_DRAW);
      const corner=gl.getAttribLocation(program,'corner');
      gl.enableVertexAttribArray(corner); gl.vertexAttribPointer(corner,2,gl.FLOAT,false,0,0);
      const u={};
      for (const key of ['photograph','zones','crop','pointer','mood','clock','splashes[0]','meteors[0]']) {
        u[key]=gl.getUniformLocation(program,key);
      }
      images.forEach((im,i) => {
        const tex=own(gl.createTexture(),'deleteTexture');
        gl.activeTexture(gl.TEXTURE0+i); gl.bindTexture(gl.TEXTURE_2D,tex);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,im);
        gl.uniform1i(i ? u.zones : u.photograph, i);
      });
      return {
        release,
        draw(frame) {
          gl.viewport(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight);
          gl.uniform2fv(u.crop,frame.crop); gl.uniform2fv(u.pointer,frame.pointer);
          gl.uniform4fv(u.mood,frame.mood); gl.uniform1f(u.clock,frame.clock);
          gl.uniform4fv(u['splashes[0]'],frame.splashes);
          gl.uniform4fv(u['meteors[0]'],frame.meteors);
          gl.drawArrays(gl.TRIANGLES,0,3);
        }
      };
    } catch (e) { release(); throw e; }
  }

  function mount(canvas, initial={}) {
    if (!(canvas instanceof HTMLCanvasElement)) throw Error('TidalScene expects a canvas');
    let state={...defaults};
    const frame={
      crop:[1,1], pointer:[0,0], mood:new Float32Array(4), clock:0,
      splashes:new Float32Array(20), meteors:new Float32Array(12)
    };
    for(const arr of [frame.splashes,frame.meteors]) for(let i=2;i<arr.length;i+=4) arr[i]=-10000;
    const target=[0,0];
    const motion=window.matchMedia('(prefers-reduced-motion: reduce)');
    const listeners=[];
    let renderer=null, gl=null, alternate=null, dead=false, active=false, suspended=false;
    let pending=0, lastTime=0, nextFrame=0, manualUntil=0, nextShootingStar=17;
    let rippleIndex=0, meteorIndex=0, scale=1, slowFrames=0, lastAdaptive=0, currentImages=null;
    let rect=canvas.getBoundingClientRect();
    let viewportLimit=[8192,8192];
    const oldBackground=canvas.style.background;
    canvas.style.background='center/cover no-repeat url("'+ new URL('sea.webp',artRoot).href +'")';

    function listen(obj,event,func,opts) {
      obj.addEventListener(event,func,opts); listeners.push(() => obj.removeEventListener(event,func,opts));
    }
    function setState(obj={}) {
      for(const key of Object.keys(defaults)) {
        if(typeof obj[key]==='number' && Number.isFinite(obj[key])) state[key]=clamp(obj[key]);
      }
      if(motion.matches) updateMood(1);
      requestFrame();
      return {...state};
    }
    function updateMood(mix) {
      Object.keys(defaults).forEach((key,i)=>frame.mood[i]+=(state[key]-frame.mood[i])*mix);
    }
    function cameraPoint(x,y) {
      return [.5+(x-.5)*frame.crop[0]*.996+frame.pointer[0]*.0001,
              .5+(y-.5)*frame.crop[1]*.996+frame.pointer[1]*.00035];
    }
    function trigger(kind,x,y) {
      if(dead || !['ripple','meteor'].includes(kind)) return false;
      const userPoint=Number.isFinite(x) && Number.isFinite(y);
      const p=userPoint ? cameraPoint(clamp(x),clamp(y)) :
        kind==='ripple' ? [ .31+Math.random()*.49,.815+Math.random()*.13 ] :
                          [ .24+Math.random()*.27,.075+Math.random()*.16 ];
      if(kind==='ripple') {
        p[1]=Math.max(p[1], .715+.028*Math.max(0,1-p[0]/.34));
        frame.splashes.set([p[0],p[1],frame.clock,1.],4*(rippleIndex++%5));
        manualUntil=frame.clock+3.5;
      } else {
        const direction=p[0]>.65 ? -1 : 1;
        // Keep direct clicks near the bright horizon visible against clear sky.
        p[1]=Math.min(p[1],.56);
        frame.meteors.set([p[0],p[1],frame.clock,direction],4*(meteorIndex++%3));
        manualUntil=Math.max(manualUntil,frame.clock+1.45);
      }
      requestFrame();
      return true;
    }
    function resize() {
      rect=canvas.getBoundingClientRect();
      const aspect=Math.max(1,rect.width)/Math.max(1,rect.height);
      frame.crop=[Math.min(1,aspect/ART_ASPECT),Math.min(1,ART_ASPECT/aspect)];
      const dpr=window.devicePixelRatio || 1;
      const limit=gl && !alternate ? 7680*2160 : 3840*1080;
      const density=Math.min(dpr*scale,Math.sqrt(limit/Math.max(1,rect.width*rect.height)),
        viewportLimit[0]/Math.max(1,rect.width),viewportLimit[1]/Math.max(1,rect.height));
      const surface=alternate || canvas;
      const w=Math.max(1,Math.round(rect.width*density)),h=Math.max(1,Math.round(rect.height*density));
      if(surface.width!==w) surface.width=w;
      if(surface.height!==h) surface.height=h;
      if(alternate) Object.assign(alternate.style,{
        left:rect.left+'px',top:rect.top+'px',width:rect.width+'px',height:rect.height+'px'
      });
      requestFrame();
    }
    function fallback(images) {
      // Some machines disable WebGL entirely. Keep the same scene controls and pointer input.
      let surface=canvas, ctx;
      if(!gl) ctx=surface.getContext('2d',{alpha:false});
      if(!ctx) {
        alternate=document.createElement('canvas');
        Object.assign(alternate.style,{position:'fixed',pointerEvents:'none',zIndex:getComputedStyle(canvas).zIndex});
        alternate.setAttribute('aria-hidden','true'); canvas.after(alternate);
        surface=alternate; ctx=surface.getContext('2d',{alpha:false});
      }
      if(!ctx) return;
      const photo=images[0];
      const stars=Array.from({length:86},(_,i)=>[(i*.61803398875)%1,.025+.36*((i*.41421356)%1),i*2.31]);
      renderer={release(){}, draw(f) {
        const w=surface.width,h=surface.height,a=f.mood;
        const sw=photo.width*f.crop[0],sh=photo.height*f.crop[1];
        const sx=(photo.width-sw)/2,sy=(photo.height-sh)/2;
        const px=u=>((u-.5)/f.crop[0]+.5)*w;
        const py=v=>((v-.5)/f.crop[1]+.5)*h;
        ctx.globalAlpha=1; ctx.globalCompositeOperation='source-over';
        ctx.drawImage(photo,sx,sy,sw,sh,0,0,w,h);
        const waterStart=Math.max(0,Math.ceil(py(.742)));
        const strip=Math.max(3,Math.floor(h/135));
        for(let row=waterStart;row<h;row+=strip) {
          const d=(row-waterStart)/Math.max(1,h-waterStart);
          const shift=Math.sin(45*d-1.03*f.clock+1.4*Math.sin(15*d))*.0032*sh*a[0]*d;
          ctx.drawImage(photo,sx,sy+row/h*sh+shift,sw,strip/h*sh,0,row,w,strip+.6);
        }
        ctx.save(); ctx.globalCompositeOperation='screen';
        for(const [x,y,phase] of stars) {
          if(x>.59 && x<.95) continue;
          ctx.fillStyle='rgba(185,218,249,'+(a[1]*(.34+.18*Math.sin(f.clock*.61+phase)))+')';
          ctx.beginPath();ctx.arc(px(x),py(y),Math.max(.65,h/1000),0,Math.PI*2);ctx.fill();
        }
        for(let i=0;i<20;i+=4) {
          const age=f.clock-f.splashes[i+2]; if(age<0 || age>3.4) continue;
          for(let j=0;j<3;j++){
            const r=(age*.067+.012*j)*h/f.crop[1];
            ctx.beginPath();ctx.ellipse(px(f.splashes[i]),py(f.splashes[i+1]),r,r*.35,0,0,Math.PI*2);
            ctx.strokeStyle='rgba(137,217,232,'+(.38*Math.exp(-age)*Math.min(1,age*7)*(1-j*.2))+')';
            ctx.lineWidth=Math.max(1,h/720);ctx.stroke();
          }
        }
        for(let i=0;i<12;i+=4) {
          const t=(f.clock-f.meteors[i+2])/1.35; if(t<=0 || t>=1) continue;
          const dir=f.meteors[i+3],ft=.18*t+.27*t*t;
          const x=px(f.meteors[i])+dir*ft*h/f.crop[1],y=py(f.meteors[i+1])+ft*.39*h/f.crop[1];
          const ex=x-dir*h*.075,ey=y-h*.029;
          const grad=ctx.createLinearGradient(ex,ey,x,y);
          grad.addColorStop(0,'rgba(187,227,255,0)');grad.addColorStop(1,'rgba(215,235,251,'+Math.sin(Math.PI*t)+')');
          ctx.strokeStyle=grad;ctx.lineWidth=Math.max(1.2,h/640);ctx.beginPath();ctx.moveTo(ex,ey);ctx.lineTo(x,y);ctx.stroke();
        }
        ctx.restore();
        if(a[3]>.001) {
          const g=ctx.createLinearGradient(0,py(.54),0,py(.85));
          g.addColorStop(0,'rgba(153,174,191,0)');g.addColorStop(.53,'rgba(153,174,191,'+(a[3]*.40)+')');
          g.addColorStop(1,'rgba(153,174,191,0)');ctx.fillStyle=g;ctx.fillRect(0,0,w,h);
        }
        const warmth=a[2]-.5;
        if(Math.abs(warmth)>.001) {
          ctx.fillStyle=warmth>0?'rgba(253,148,53,'+(warmth*.29)+')':'rgba(49,128,242,'+(-warmth*.29)+')';
          ctx.fillRect(0,0,w,h);
        }
      }};
      canvas.dataset.tidalRenderer='canvas2d';
    }
    function requestFrame() {
      if(!dead && active && !suspended && !document.hidden && !pending) pending=requestAnimationFrame(render);
    }
    function render(now) {
      pending=0;
      if(dead || document.hidden || !renderer || suspended) return;
      const reduced=motion.matches;
      const actionRunning=frame.clock<manualUntil;
      const fps=reduced ? 20 : (alternate || !gl ? 24 : 30);
      if(now<nextFrame-.75) {requestFrame();return;}
      const elapsed=lastTime?Math.min(.12,(now-lastTime)*.001):0;
      if(!reduced || actionRunning) frame.clock+=elapsed;
      if(!reduced && gl && !alternate && elapsed>.068 && now-lastAdaptive>2500) {
        if(++slowFrames>=18 && scale>.56) {scale*=.82;lastAdaptive=now;slowFrames=0;resize();}
      } else slowFrames=Math.max(0,slowFrames-1);
      lastTime=now;
      nextFrame=Math.max(nextFrame+1000/fps,now+1000/fps*.5);
      updateMood(reduced?1:Math.min(1,elapsed*6.5));
      for(let i=0;i<2;i++) frame.pointer[i]+=(target[i]-frame.pointer[i])*Math.min(1,elapsed*4);
      if(!reduced && frame.clock>=nextShootingStar) {
        if(state.stars>.42) trigger('meteor');
        nextShootingStar=frame.clock+24+Math.random()*21;
      }
      renderer.draw(frame);
      if(!reduced || frame.clock<manualUntil) requestFrame(); else lastTime=0;
    }
    function wake() {lastTime=0;nextFrame=0;requestFrame();}
    function position(event) {return [clamp((event.clientX-rect.left)/Math.max(1,rect.width)),clamp((event.clientY-rect.top)/Math.max(1,rect.height))];}
    listen(canvas,'pointermove',event=>{
      if(motion.matches) return;
      const p=position(event);target[0]=2*p[0]-1;target[1]=2*p[1]-1;
    },{passive:true});
    listen(canvas,'pointerleave',()=>{target[0]=0;target[1]=0;});
    listen(canvas,'pointerdown',event=>{
      if(event.button!==0) return;
      const p=position(event),source=cameraPoint(...p);
      const coast=.711+.028*Math.max(0,1-source[0]/.34);
      trigger(source[1]>=coast?'ripple':'meteor',...p);
    },{passive:true});
    listen(document,'visibilitychange',()=>{
      if(document.hidden){cancelAnimationFrame(pending);pending=0;}else wake();
    });
    listen(motion,'change',wake);
    listen(window,'resize',resize,{passive:true});
    const observer=typeof ResizeObserver!=='undefined'?new ResizeObserver(resize):null;
    if(observer) observer.observe(canvas);
    listen(canvas,'webglcontextlost',e=>{
      e.preventDefault(); suspended=true;cancelAnimationFrame(pending);pending=0;
      canvas.dataset.tidalRenderer='restoring';
    });
    listen(canvas,'webglcontextrestored',()=>{
      suspended=false;
      if(!currentImages || dead)return;
      try{renderer=buildRenderer(gl,currentImages);canvas.dataset.tidalRenderer='webgl';}
      catch{fallback(currentImages);}
      resize();wake();
    });
    setState(initial);updateMood(1);
    loadArtwork().then(images=>{
      if(dead)return;
      currentImages=images;
      try{
        gl=canvas.getContext('webgl',{alpha:false,antialias:false,depth:false,stencil:false,preserveDrawingBuffer:false,powerPreference:'default'});
        if(!gl) throw Error('WebGL unavailable');
        viewportLimit=gl.getParameter(gl.MAX_VIEWPORT_DIMS);
        renderer=buildRenderer(gl,images);
        canvas.dataset.tidalRenderer='webgl';
      } catch {fallback(images);}
      active=!!renderer;
      resize();wake();
    }).catch(()=>{canvas.dataset.tidalRenderer='image';});
    return {
      getState:()=>({...state}),setState,trigger,
      destroy() {
        dead=true;cancelAnimationFrame(pending);if(observer)observer.disconnect();
        listeners.forEach(remove=>remove());if(renderer)renderer.release();
        if(alternate)alternate.remove();canvas.style.background=oldBackground;delete canvas.dataset.tidalRenderer;
      }
    };
  }
  window.TidalScene=Object.freeze({mount});
})();
