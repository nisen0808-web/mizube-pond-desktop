/* Seasonal background, plant motion, water, and weather for the pond. */
(() => {
  'use strict';
  const seasons = ['spring', 'summer', 'autumn', 'winter'];
  const clamp = (v, a=0, b=1) => Math.max(a, Math.min(b,v));
  const frac = v => v - Math.floor(v);
  const TAU = Math.PI * 2;
  function rng(seed) {
    return () => {seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
  }
  function lightning(t, storm=1) {
    if (!(storm>0) || !Number.isFinite(t)) return 0;
    const cycle=Math.floor(t/13.7);
    const at=3+frac(Math.sin(cycle*13.19+5.17)*4523.1)*6;
    const age=t-cycle*13.7-at;
    if (age<0 || age>1.2) return 0;
    const pulse=(start,width)=>{const p=(age-start)/width;return p>0 && p<1 ? Math.sin(Math.PI*p)**2 : 0;};
    return storm*(pulse(0,.19)+.40*pulse(.30,.24)+.12*pulse(.51,.62));
  }
  const DIM={w:768,h:216};
  function waterMap(hab) {
    const m=document.createElement('canvas');m.width=DIM.w;m.height=DIM.h;
    const ctx=m.getContext('2d',{willReadFrequently:true});
    const pts=hab?.outline;
    const w=m.width,h=m.height,im=ctx.createImageData(w,h),out=im.data;
    const d=new Float32Array(w*h), zone=new Uint8Array(w*h);
    const polygon=Array.isArray(pts)&&pts.length>2;
    if (polygon) {
      ctx.fillStyle='#fff'; ctx.beginPath();
      for(let i=0;i<pts.length;i++){const q=pts[i];i?ctx.lineTo(q.x*w,q.y*h):ctx.moveTo(q.x*w,q.y*h);}
      ctx.closePath();ctx.fill();
      const s=ctx.getImageData(0,0,w,h).data;
      for(let i=0;i<zone.length;i++)zone[i]=s[i*4+3]>127;
    } else {
      for(let y=0;y<h;y++)for(let x=0;x<w;x++){
        const u=(x+.5)/w,v=(y+.5)/h;
        zone[y*w+x]=hab?.isWater?!!hab.isWater(u,v):(((u-.5)/.42)**2+((v-.55)/.35)**2<1);
      }
    }
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      const i=y*w+x,z=zone[i];
      d[i]=((x>0&&zone[i-1]!==z)||(y>0&&zone[i-w]!==z)||(x<w-1&&zone[i+1]!==z)||(y<h-1&&zone[i+w]!==z))?.5:999;
    }
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      const i=y*w+x;let v=d[i];
      if(x>0)v=Math.min(v,d[i-1]+1);
      if(y>0){v=Math.min(v,d[i-w]+1);if(x>0)v=Math.min(v,d[i-w-1]+1.414);if(x<w-1)v=Math.min(v,d[i-w+1]+1.414);}
      d[i]=v;
    }
    for(let y=h-1;y>=0;y--)for(let x=w-1;x>=0;x--){
      const i=y*w+x;let v=d[i];
      if(x<w-1)v=Math.min(v,d[i+1]+1);
      if(y<h-1){v=Math.min(v,d[i+w]+1);if(x>0)v=Math.min(v,d[i+w-1]+1.414);if(x<w-1)v=Math.min(v,d[i+w+1]+1.414);}
      d[i]=v;const k=i*4;
      out[k]=Math.round(255*clamp(.5+(zone[i]?1:-1)*v/2));
      out[k+1]=Math.round(255*clamp(v/36));
      out[k+2]=zone[i]?255:0;out[k+3]=255;
    }
    ctx.putImageData(im,0,0);return m;
  }
  function textureNoise() {
    const noise=document.createElement('canvas');noise.width=noise.height=256;
    const ctx=noise.getContext('2d'),img=ctx.createImageData(256,256),random=rng(3128);
    for(let i=0;i<img.data.length;i+=4){
      img.data[i]=random()*256;img.data[i+1]=random()*256;img.data[i+2]=random()*256;img.data[i+3]=255;
    }
    ctx.putImageData(img,0,0);return noise;
  }
  function loadArt(src) {
    if(typeof src==='string'){const i=new Image();i.src=src;return i;}
    return src;
  }
  const fullVertex=`
    attribute vec2 aPos;
    varying vec2 vScreen;
    void main(){gl_Position=vec4(aPos,0.,1.);vScreen=vec2(.5+.5*aPos.x,.5-.5*aPos.y);}
  `;
  const fullFragment=`
    precision highp float;
    uniform sampler2D uArt,uWater,uNoise;
    uniform vec4 uView,uSeason,uWeather;
    uniform vec2 uScreen;
    uniform float uTime,uFlash,uStill;
    uniform vec3 uRings[5];
    varying vec2 vScreen;
    float field(vec2 p) {
      vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f);
      return texture2D(uNoise,(i+f+.5)/256.).r;
    }
    void main(){
      vec2 p=(vScreen*uScreen-uView.xy)/uView.zw;
      if(any(lessThan(p,vec2(0.)))||any(greaterThan(p,vec2(1.)))){gl_FragColor=vec4(.054,.076,.066,1.);return;}
      vec2 q=p*vec2(uView.z/uView.w,1.);
      vec3 mask=texture2D(uWater,p).rgb;
      float water=mask.r,depth=mask.g,land=1.-water;
      float wind=uWeather.x,rain=uWeather.y,storm=uWeather.z,snowfall=uWeather.w;
      float t=uTime;
      float breadth=field(q*4.2+vec2(-t*.15,t*.027)), mid=field(q*13.4+vec2(.8+t*.10,t*.035));
      float wave=sin(q.y*197.+q.x*6.4+7.*breadth-2.*t);
      float wave2=sin(q.y*348.-q.x*25.+3.2*mid-3.3*t);
      float swell=sin(q.y*78.-q.x*11.+5.*breadth-1.15*t);
      float winter=uSeason.w, autumn=uSeason.z, summer=uSeason.y, spring=uSeason.x;
      float ice=water*winter*(1.-smoothstep(.025,.36,depth+.19*(breadth-.5)));
      vec2 deflect=vec2((.00044*wave+.00030*swell)/3.55,.0007*wave+.00045*wave2+.0011*swell);
      deflect*=water*smoothstep(.01,.35,depth)*(1.-ice)*(.59+1.9*wind+.38*rain);
      vec2 breeze=vec2(.0018,.00088)*land*(.16+wind)*(.3+mid)*(sin(q.y*28.+t*1.38+6.*breadth)+.52*sin(q.x*16.-t*2.1));
      vec3 raw=texture2D(uArt,clamp(p+(deflect+breeze)*(1.-uStill),.00001,.99999)).rgb;
      float luma=dot(raw,vec3(.26,.60,.14));
      float green=smoothstep(-.025,.105,raw.g-raw.b*.67-raw.r*.27)*smoothstep(.043,.22,luma);
      float plants=land*green;
      vec3 c=raw;
      c*=vec3(1.)+summer*(vec3(-.025,.052,-.087)*plants+vec3(.020,.002,-.009));
      c=mix(c,vec3(raw.r*.89+.026,raw.g*1.075+.008,raw.b*1.10+.022),spring*(.55+.40*land));
      float crown=field(q*3.5+.36)+.35*field(q*13.5);
      vec3 rust=mix(vec3(1.38,1.03,.36),vec3(1.38,.73,.30),smoothstep(.50,.87,crown))*luma;
      c=mix(c,rust,autumn*plants*(.66+.28*mid));
      float reflected=water*(1.-smoothstep(.37,.84,p.y))*smoothstep(.009,.10,raw.g-raw.b*.71-raw.r*.27);
      c=mix(c,vec3(.99,.84,.47)*luma,autumn*reflected*.43);
      c+=autumn*vec3(.055,.012,-.018)*(.3+.7*land);
      vec3 cold=mix(vec3(luma),raw,.40)*vec3(.78,.90,1.01)+vec3(.020,.033,.041);
      c=mix(c,cold,winter*(.60+.31*land+.20*reflected));
      float high=smoothstep(.10,.57,luma+.19*crown);
      float blanket=land*winter*(.14+.75*high)*(.82+.18*field(q*79.));
      vec3 drift=vec3(.75,.82,.85)*(.72+.33*luma)+vec3(.035,.035,.027)*crown;
      c=mix(c,drift,blanket);
      c=mix(c,vec3(.52,.68,.71)*(.69+.36*luma)+.032*mid,ice*.80);
      float glitter=pow(max(0.,wave*.63+wave2*.24+swell*.13),6.);
      c+=vec3(.057,.086,.079)*glitter*water*(1.-ice)*(.30+.70*smoothstep(.08,.43,luma))*(.6+wind);
      c*=1.+water*(1.-ice)*(.016*wave+.008*wave2);
      float shadow=field(q*2.9+vec2(-t*.042,t*.018));
      c*=1.+(.05+wind*.055+rain*.06)*(shadow-.5);
      float overcast=clamp(.43*rain+.31*storm+.12*snowfall,0.,1.);
      c=mix(c,vec3(dot(c,vec3(.28,.59,.13)))*vec3(.76,.88,.95)+.22*c,overcast*.64);
      c*=1.-.24*overcast;
      float ripple=0.;
      for(int i=0;i<5;i++){
        vec3 ring=uRings[i];float age=ring.z;
        if(age>=0.&&age<3.8){
          float d=length((p-ring.xy)*vec2(uView.z/uView.w,1.));
          float r=age*.047,tail=r-d;
          float shell=exp(-pow((d-r)/.0026,2.))+.55*exp(-pow((d-r+.009)/.0025,2.))+.23*exp(-pow((d-r+.018)/.002,2.));
          ripple+=shell*smoothstep(0.,.15,age)*(1.-smoothstep(.35,3.8,age));
        }
      }
      c+=vec3(.25,.32,.29)*ripple*water;
      if(rain>.012&&water>.01){
        vec2 grid=q*30.,cell=floor(grid);vec3 seed=texture2D(uNoise,(cell+.5)/256.).rgb;
        vec2 local=(fract(grid)-(.26+.48*seed.rg))*vec2(1.,1.23);
        float phase=fract(t*(.60+.50*seed.b)+seed.r*5.49);
        float line=1.-smoothstep(.011,.045,abs(length(local)-phase*.39));
        c+=vec3(.10,.15,.15)*line*(1.-phase)*smoothstep(0.,.05,phase)*water*rain*step(seed.g,.85*rain)*(1.-ice);
      }
      c+=uFlash*(.25+.75*smoothstep(-.1,.9,p.x+p.y*.25))*vec3(.14,.18,.24);
      gl_FragColor=vec4(clamp(c,0.,1.),1.);
    }
  `;
  const moteVertex=`
    precision highp float;
    attribute vec4 aSeed;
    uniform vec4 uView;
    uniform vec2 uScreen;
    uniform float uTime,uLayer,uWind,uScale,uGain;
    varying vec4 vMote;
    varying vec2 vPos;
    void main(){
      float n=aSeed.z,s=aSeed.w,t=uTime;
      vec2 p=aSeed.xy;float size;
      if(uLayer<.5){
        float fall=fract(aSeed.y+t*(.40+.71*n));
        p.x=fract(aSeed.x+(fall-.5)*(.01+.11*uWind));p.y=fall;
        size=.012+.025*n;vMote=vec4(n,s,uWind,uGain);
      }else if(uLayer<1.5){
        p.y=fract(aSeed.y+t*(.020+.045*n));
        p.x=fract(aSeed.x+t*(.001+.004*uWind)+.012*sin(t*(.38+s*.15)+aSeed.y*56.));
        size=.002+.0055*n;vMote=vec4(n,s,0.,uGain);
      }else if(uLayer<2.5){
        p.y=fract(aSeed.y+t*(.013+.029*n));
        p.x=fract(aSeed.x+.012*sin(t*(.65+s*.35)+aSeed.y*57.)+(.001+.004*uWind)*t);
        size=.007+.013*n;vMote=vec4(n,s,2.*sin(t*.77+aSeed.x*35.)+s*5.,uGain);
      }else{
        p.x+=.00025*uWind*sin(t*1.5+12.*p.y);size=.0035+.007*s;
        vMote=vec4(n,s,0.,uGain);
      }
      vPos=p;
      vec2 screen=(uView.xy+p*uView.zw)/uScreen;
      gl_Position=vec4(screen.x*2.-1.,1.-screen.y*2.,0.,1.);
      gl_PointSize=max(1.,size*uView.w*uScale);
    }
  `;
  const moteFragment=`
    precision highp float;
    uniform float uLayer;
    uniform sampler2D uWater;
    varying vec4 vMote;
    varying vec2 vPos;
    void main(){
      vec2 p=gl_PointCoord-.5;float n=vMote.x,s=vMote.y,alpha=0.;vec3 color;
      if(uLayer<.5){
        float edge=abs(p.x+.28*vMote.z*p.y);
        alpha=(1.-smoothstep(.012,.074,edge))*(1.-smoothstep(.20,.50,abs(p.y)))*(.15+.25*n)*vMote.w;
        color=vec3(.72,.82,.86);
      }else if(uLayer<1.5){
        float r=length(p);alpha=(1.-smoothstep(.06,.49,r))*(.38+.40*n)*vMote.w;
        color=mix(vec3(.72,.82,.85),vec3(.96,.98,.96),s);
      }else if(uLayer<2.5){
        float a=vMote.z;
        vec2 k=mat2(cos(a),-sin(a),sin(a),cos(a))*p;
        float blade=abs(k.y-.06*sin(k.x*5.))*(2.2+.8*s)+abs(k.x)*.77;
        alpha=(1.-smoothstep(.36,.48,blade))*.85*vMote.w;
        color=mix(vec3(.47,.18,.06),vec3(.84,.56,.18),s)*(.85+.25*step(k.y,0.));
      }else{
        if(texture2D(uWater,vPos).r>.48)discard;
        float angle=atan(p.y,p.x);
        float reach=.28+.115*cos(5.*angle+6.*s);
        float r=length(p);alpha=(1.-smoothstep(reach-.08,reach+.04,r))*(.47+.42*s)*vMote.w;
        color=mix(mix(vec3(.79,.62,.73),vec3(.96,.90,.75),smoothstep(.32,.62,n)),vec3(.77,.58,.19),1.-smoothstep(.02,.12,r));
      }
      if(alpha<.012)discard;
      gl_FragColor=vec4(color,alpha);
    }
  `;
  function pointSeeds(habitat) {
    const rand=rng(0x76b69), count=1200, motes=new Float32Array(count*4), blossoms=[];
    for(let i=0;i<motes.length;i++)motes[i]=rand();
    for(let i=0;i<118;i++){
      let x=rand(),y=rand(),step=0;
      while((habitat?.isWater?.(x,y)||(habitat?.isLand&&!habitat.isLand(x,y)))&&step++<35){x=rand();y=rand();}
      const n=rand();
      for(let j=0;j<3+Math.floor(6*n);j++){
        const dx=(rand()+rand()-1)*.010,dy=(rand()+rand()-1)*.032;
        if(x+dx>0&&x+dx<1&&y+dy>0&&y+dy<1&&!habitat?.isWater?.(x+dx,y+dy))
          blossoms.push(x+dx,y+dy,n,rand());
      }
    }
    return {motes,blossoms:new Float32Array(blossoms)};
  }
  function program(gl,vs,fs) {
    const sh=(type,src)=>{
      const shader=gl.createShader(type);gl.shaderSource(shader,src);gl.compileShader(shader);
      if(!gl.getShaderParameter(shader,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(shader));
      return shader;
    };
    const vert=sh(gl.VERTEX_SHADER,vs),frag=sh(gl.FRAGMENT_SHADER,fs),pr=gl.createProgram();
    gl.attachShader(pr,vert);gl.attachShader(pr,frag);gl.linkProgram(pr);
    gl.deleteShader(vert);gl.deleteShader(frag);
    if(!gl.getProgramParameter(pr,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(pr));
    return pr;
  }
  function gpu(gl,art,mask,seeds) {
    const full=program(gl,fullVertex,fullFragment),mote=program(gl,moteVertex,moteFragment);
    const keyList=(pr,names)=>Object.fromEntries(names.split(' ').map(n=>[n,gl.getUniformLocation(pr,n)]));
    const f=keyList(full,'uArt uWater uNoise uView uSeason uWeather uScreen uTime uFlash uStill uRings[0]');
    const m=keyList(mote,'uWater uView uScreen uTime uLayer uWind uScale uGain');
    const buf=arr=>{const b=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,b);gl.bufferData(gl.ARRAY_BUFFER,arr,gl.STATIC_DRAW);return b;};
    const meshes=[buf(new Float32Array([-1,-1,1,-1,-1,1,1,1])),buf(seeds.motes),buf(seeds.blossoms)];
    const attributes=[gl.getAttribLocation(full,'aPos'),gl.getAttribLocation(mote,'aSeed')];
    const textures=[];
    function tex(src,index,repeat=false) {
      const obj=gl.createTexture();textures.push(obj);
      gl.activeTexture(gl.TEXTURE0+index);gl.bindTexture(gl.TEXTURE_2D,obj);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,repeat?gl.REPEAT:gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,repeat?gl.REPEAT:gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,src);
    }
    tex(art,0);tex(mask,1);tex(textureNoise(),2,true);
    gl.useProgram(full);gl.uniform1i(f.uArt,0);gl.uniform1i(f.uWater,1);gl.uniform1i(f.uNoise,2);
    gl.useProgram(mote);gl.uniform1i(m.uWater,1);
    const ringData=new Float32Array(15);
    return {
      draw(cw,ch,v,t,c,rings,dpr,still){
        gl.viewport(0,0,gl.canvas.width,gl.canvas.height);
        const rect=(u)=>{gl.uniform2f(u.uScreen,cw,ch);gl.uniform4f(u.uView,v.x,v.y,v.w,v.h);gl.uniform1f(u.uTime,t);};
        gl.disable(gl.BLEND);gl.useProgram(full);rect(f);
        gl.uniform4fv(f.uSeason,c.s);gl.uniform4f(f.uWeather,c.wind,c.rain,c.storm,c.snow);
        gl.uniform1f(f.uFlash,still?0:lightning(t,c.storm));gl.uniform1f(f.uStill,still?1:0);
        for(let i=0;i<5;i++){
          const r=rings[rings.length-1-i],offset=i*3;
          ringData[offset]=r?.x??0;ringData[offset+1]=r?.y??0;ringData[offset+2]=r?t-r.t:-1;
        }
        gl.uniform3fv(f['uRings[0]'],ringData);
        gl.bindBuffer(gl.ARRAY_BUFFER,meshes[0]);gl.enableVertexAttribArray(attributes[0]);gl.vertexAttribPointer(attributes[0],2,gl.FLOAT,false,0,0);
        gl.drawArrays(gl.TRIANGLE_STRIP,0,4);gl.disableVertexAttribArray(attributes[0]);
        gl.enable(gl.BLEND);gl.blendFunc(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA);gl.useProgram(mote);rect(m);
        gl.uniform1f(m.uWind,c.wind);gl.uniform1f(m.uScale,dpr);
        gl.enableVertexAttribArray(attributes[1]);
        const layer=(kind,count,gain)=>{
          if(!count||gain<.02)return;
          gl.bindBuffer(gl.ARRAY_BUFFER,meshes[kind===3?2:1]);
          gl.vertexAttribPointer(attributes[1],4,gl.FLOAT,false,0,0);
          gl.uniform1f(m.uLayer,kind);gl.uniform1f(m.uGain,gain);gl.drawArrays(gl.POINTS,0,count);
        };
        layer(3,seeds.blossoms.length/4,c.s[0]*.90+c.s[1]*.11);
        if(!still){
          layer(2,Math.ceil(11+39*c.wind),c.s[2]);
          layer(0,Math.round(120+1080*c.rain),c.rain);
          layer(1,Math.round(110+930*c.snow),c.snow);
        }
        gl.disableVertexAttribArray(attributes[1]);gl.disable(gl.BLEND);
      },
      destroy(){
        for(const b of meshes)gl.deleteBuffer(b);
        for(const tx of textures)gl.deleteTexture(tx);
        gl.deleteProgram(full);gl.deleteProgram(mote);
      }
    };
  }
  function flat(ctx,art,mask,seeds,hab) {
    const cache=[];
    const W=1536,H=Math.round(W*art.height/art.width);
    const copy=()=>Object.assign(document.createElement('canvas'),{width:W,height:H});
    const raw=copy(),rc=raw.getContext('2d',{willReadFrequently:true});rc.drawImage(art,0,0,W,H);
    const matte=copy(),mc=matte.getContext('2d',{willReadFrequently:true});mc.drawImage(mask,0,0,W,H);
    let original=null,masked=null;
    try {original=rc.getImageData(0,0,W,H).data;masked=mc.getImageData(0,0,W,H).data;} catch {}
    const tint=['#659546','#d39c3b','#cb782f','#d5e4eb'];
    const waterPath=new Path2D(),outline=hab?.outline;
    if(outline?.length){
      outline.forEach((p,i)=>i?waterPath.lineTo(p.x,p.y):waterPath.moveTo(p.x,p.y));waterPath.closePath();
    } else waterPath.ellipse(.51,.55,.39,.34,0,0,TAU);
    function grade(season) {
      if(cache[season])return cache[season];
      const result=copy(),c=result.getContext('2d'),img=c.createImageData(W,H);
      if(!original){
        c.drawImage(art,0,0,W,H);c.fillStyle=tint[season];c.globalAlpha=season===3?.45:.15;c.fillRect(0,0,W,H);
      } else {
        const src=original,dst=img.data,ms=masked;
        for(let k=0;k<src.length;k+=4){
          const r=src[k],g=src[k+1],b=src[k+2],y=.26*r+.60*g+.14*b,w=ms[k]/255,land=1-w;
          const veg=land*clamp((g-.66*b-.27*r+5)/23)*clamp((y-10)/45);
          let a=r,d=g,e=b;
          if(season===0){a*=.973;d*=1.035;e=e*1.035+2;}
          else if(season===1){a*=1+.06*veg;d*=1+.05*veg;e*=1-.04*veg;}
          else if(season===2){
            const shape=(.54+.15*Math.sin((k/4%W)*.014)+.12*Math.cos(Math.floor(k/4/W)*.035));
            const f=veg*.85;
            a=a*(1-f)+1.39*y*f+7;d=d*(1-f)+(.62+.42*shape)*y*f+2;e=e*(1-f)+.38*y*f-3;
          }else{
            a=(r*.37+y*.63)*.84+5;d=(g*.37+y*.63)*.91+7;e=(b*.37+y*.63)*1.02+8;
            const blanket=land*(.13+.70*clamp((y-14)/97)), ice=w*.75*clamp((.33-ms[k+1]/255)/.30);
            a=a*(1-blanket)+(158+y*.24)*blanket;d=d*(1-blanket)+(173+y*.23)*blanket;e=e*(1-blanket)+(179+y*.23)*blanket;
            a=a*(1-ice)+(101+.20*y)*ice;d=d*(1-ice)+(139+.23*y)*ice;e=e*(1-ice)+(148+.24*y)*ice;
          }
          dst[k]=a;dst[k+1]=d;dst[k+2]=e;dst[k+3]=255;
        }
        c.putImageData(img,0,0);
      }
      cache[season]=result;return result;
    }
    return {
      draw(cw,ch,v,t,c,rings,dpr,still){
        ctx.setTransform(dpr,0,0,dpr,0,0);ctx.fillStyle='#14201b';ctx.fillRect(0,0,cw,ch);
        const ix=c.s.map((n,i)=>[n,i]).sort((a,b)=>b[0]-a[0]),base=grade(ix[0][1]);
        ctx.drawImage(base,v.x,v.y,v.w,v.h);
        if(ix[1][0]>.012){ctx.globalAlpha=ix[1][0];ctx.drawImage(grade(ix[1][1]),v.x,v.y,v.w,v.h);ctx.globalAlpha=1;}
        ctx.save();ctx.translate(v.x,v.y);ctx.scale(v.w,v.h);ctx.clip(waterPath);
        ctx.setTransform(dpr,0,0,dpr,0,0);
        if(!still){
          const rows=30;
          for(let i=0;i<rows;i++){
            const y=i/rows,dy=(Math.sin(t*1.5+37*y)+.50*Math.sin(t*2.5+73*y))*v.h*.0014*(.45+c.wind);
            ctx.drawImage(base,0,Math.max(0,y*H+dy*H/v.h),W,H/rows,v.x,v.y+y*v.h,v.w,v.h/rows+.4);
          }
        }
        for(const point of rings.slice(-5)) {
          const age=t-point.t;
          if(age<0||age>3.7)continue;
          ctx.strokeStyle='rgba(213,235,217,'+(0.47*(1-age/3.7))+')';ctx.lineWidth=Math.max(.8,v.h*.0019);
          for(let j=0;j<2;j++){const r=(age*.047-j*.008)*v.h;if(r>0){ctx.beginPath();ctx.ellipse(v.x+point.x*v.w,v.y+point.y*v.h,r,r*.94,0,0,TAU);ctx.stroke();}}
        }
        if(!still && c.rain>.04){
          const n=seeds.motes;
          ctx.lineWidth=Math.max(.65,v.h*.0011);
          for(let i=0;i<Math.floor(125*c.rain);i++){
            const k=i*4,age=frac(t*(.53+.47*n[k+2])+n[k+3]),r=(.002+.008*age)*v.h;
            ctx.strokeStyle='rgba(195,220,221,'+(.30*c.rain*(1-age))+')';ctx.beginPath();
            ctx.ellipse(v.x+n[k]*v.w,v.y+n[k+1]*v.h,r,r*.65,0,0,TAU);ctx.stroke();
          }
        }
        ctx.restore();
        const veil=.07*c.rain+.15*c.storm+.10*c.snow;
        if(veil>.005){ctx.fillStyle='rgba(20,42,53,'+veil+')';ctx.fillRect(v.x,v.y,v.w,v.h);}
        const flowers=c.s[0]*.9+c.s[1]*.11,fl=seeds.blossoms;
        if(flowers>.03) for(let k=0;k<fl.length;k+=4){
          const r=v.h*(.00065+.0018*fl[k+3]);ctx.globalAlpha=flowers*.78;ctx.fillStyle=fl[k+2]>.52?'#ede0b4':'#d6a5c2';
          ctx.beginPath();ctx.ellipse(v.x+fl[k]*v.w,v.y+fl[k+1]*v.h,r,r*.83,.4,0,TAU);ctx.fill();
        }
        ctx.globalAlpha=1;
        if(still)return;
        const motes=seeds.motes;
        if(c.rain>.025){
          ctx.strokeStyle='rgba(202,222,228,'+(.22*c.rain)+')';ctx.lineWidth=Math.max(.65,v.h*.0014);ctx.beginPath();
          for(let i=0;i<Math.floor(450*c.rain);i++){
            const k=i*4,n=motes[k+2],fall=frac(motes[k+1]+t*(.40+.71*n)),x=frac(motes[k]+(fall-.5)*(.01+.11*c.wind)),
              len=(.009+.022*n)*v.h,px=v.x+x*v.w,py=v.y+fall*v.h;
            ctx.moveTo(px,py);ctx.lineTo(px+len*c.wind*.28,py+len);
          }
          ctx.stroke();
        }
        for(const [count,isSnow] of [[Math.floor(380*c.snow),true],[Math.floor((8+30*c.wind)*c.s[2]),false]]){
          for(let i=0;i<count;i++){
            const k=i*4,n=motes[k+2],s=motes[k+3],fall=frac(motes[k+1]+t*((isSnow?.020:.013)+(isSnow?.045:.029)*n)),
              x=frac(motes[k]+.012*Math.sin(t*(.5+s*.2)+motes[k+1]*56)+(.001+.004*c.wind)*t),
              r=v.h*(isSnow?.0014+.0022*n:.003+.004*n);
            ctx.fillStyle=isSnow?'rgba(230,239,239,.73)':s>.49?'#a96a30':'#ba8c3d';
            ctx.beginPath();ctx.ellipse(v.x+x*v.w,v.y+fall*v.h,r,r*(isSnow?.90:.38),isSnow?0:2*Math.sin(t*.77+36*motes[k])+s*5,0,TAU);ctx.fill();
          }
        }
        const flash=lightning(t,c.storm);
        if(flash>.02){ctx.fillStyle='rgba(183,210,253,'+flash*.20+')';ctx.fillRect(0,0,cw,ch);}
      },destroy(){cache.length=0;}
    };
  }
  function mount(canvas,artImage,habitat) {
    const art=loadArt(artImage),mask=waterMap(habitat),seeds=pointSeeds(habitat);
    const stillQuery=window.matchMedia?.('(prefers-reduced-motion: reduce)');
    let backend=null,kind='loading',surface=canvas,gl=null,cachedPayload=null,stage=null,dead=false,last=-1,lastFrame=-1,slow=0,quality=1, lost=false;
    let originalOpacity=canvas.style.opacity;
    const climate={s:[1,0,0,0],wind:.15,rain:0,storm:0,snow:0};
    function init(){
      if(dead||backend||!art||!(art.naturalWidth||art.width))return;
      if(art instanceof HTMLImageElement&&(!art.complete||!art.naturalWidth))return;
      try{
        gl=canvas.getContext('webgl',{alpha:false,antialias:false,powerPreference:'low-power',depth:false,stencil:false});
        if(gl){backend=gpu(gl,art,mask,seeds);kind='webgl';return;}
      }catch {}
      fallback();
    }
    function fallback(){
      if(backend&&kind==='webgl'&&!lost){backend.destroy();backend=null;}
      if(gl){
        const alt=document.createElement('canvas');
        alt.setAttribute('aria-hidden','true');
        const style=getComputedStyle(canvas);
        Object.assign(alt.style,{position:'absolute',inset:'0',width:'100%',height:'100%',display:'block',pointerEvents:'none',zIndex:style.zIndex});
        canvas.insertAdjacentElement('afterend',alt);canvas.style.opacity='0';surface=alt;
      }
      const ctx=surface.getContext('2d',{alpha:false});if(!ctx)return;
      backend=flat(ctx,art,mask,seeds,habitat);kind='canvas2d';
    }
    function loss(ev){ev.preventDefault();if(dead||lost)return;lost=true;backend=null;fallback();}
    canvas.addEventListener('webglcontextlost',loss);
    function loaded(){if(!dead){init();if(cachedPayload)draw(...cachedPayload);}}
    if(art?.addEventListener)art.addEventListener('load',loaded,{once:true});
    function draw(world,view,t,interactions=[]) {
      if(dead||!view||view.w<=0||view.h<=0)return;
      cachedPayload=[world,view,t,interactions];
      if(!backend){init();if(!backend)return;}
      const now=performance.now(),dt=last<0?0:Math.max(0,Math.min(.25,(now-last)/1000));
      const targeted=world?.climate||{},ix=Math.max(0,seasons.indexOf(targeted.season)),sg=stage===null?1:1-Math.exp(-dt*1.65);
      const wg=stage===null?1:1-Math.exp(-dt*2.65);
      stage=ix;last=now;
      for(let i=0;i<4;i++)climate.s[i]+=((i===ix?1:0)-climate.s[i])*sg;
      for(const key of ['wind','rain','storm','snow'])climate[key]+=(clamp(Number(targeted[key])||0)-climate[key])*wg;
      const cw=canvas.clientWidth||view.w,ch=canvas.clientHeight||view.h;
      if(cw*ch>4000000&&quality>.65){
        const elapsed=lastFrame<0?0:now-lastFrame;
        if(elapsed>75&&elapsed<220&&!document.hidden)slow++;else slow=Math.max(0,slow-1);
        if(slow>55){quality*=.84;slow=0;}
      }
      lastFrame=now;
      const cap=kind==='webgl'?16588800:4000000;
      const dpr=Math.min(window.devicePixelRatio||1,Math.sqrt(cap/(cw*ch)))*quality;
      const width=Math.max(1,Math.round(cw*dpr)),height=Math.max(1,Math.round(ch*dpr));
      if(surface.width!==width||surface.height!==height){surface.width=width;surface.height=height;}
      const rings=Array.isArray(interactions)?interactions:[];
      backend.draw(cw,ch,view,Number.isFinite(t)?t:now/1000,climate,rings,dpr,!!stillQuery?.matches);
    }
    function destroy(){
      dead=true;art?.removeEventListener?.('load',loaded);canvas.removeEventListener('webglcontextlost',loss);
      backend?.destroy();if(surface!==canvas){surface.remove();canvas.style.opacity=originalOpacity;}
      if(gl&&!lost)gl.getExtension('WEBGL_lose_context')?.loseContext();
    }
    init();
    return {draw,destroy,getRenderer:()=>kind};
  }
  window.PondLandscape=Object.freeze({mount,lightning});
})();
