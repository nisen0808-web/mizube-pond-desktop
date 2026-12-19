/* Capture a complete BT.709 limited-range NV12 frame, preserving unaltered scene pixels.
   Changed blocks are transmitted as a sparse binary patch to the local encoder. */
window.initNativeCapture=function(source) {
  const w=source.width,h=source.height;
  if(w%4||h%2)throw Error('Invalid NV12 dimensions');
  const surface=document.createElement('canvas');
  surface.width=w/4;surface.height=h*3/2;
  const gl=surface.getContext('webgl2',{alpha:false,antialias:false,depth:false,stencil:false,preserveDrawingBuffer:true,powerPreference:'high-performance'});
  if(!gl)throw Error('WebGL2 capture unavailable');
  function shader(type,source){
    const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);
    if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));return s;
  }
  const vs=shader(gl.VERTEX_SHADER,`#version 300 es
  void main(){vec2 p=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));gl_Position=vec4(2.*p-1.,0,1);}`);
  const fs=shader(gl.FRAGMENT_SHADER,`#version 300 es
  precision highp float;
  precision highp int;
  uniform sampler2D source;
  uniform vec2 dims;
  out vec4 color;
  const vec3 T=vec3(.2126,.7152,.0722);
  float Y(ivec2 p){return (16.+219.*dot(texelFetch(source,p,0).rgb,T))/255.;}
  vec2 UV(vec2 p){vec3 c=texture(source,p/dims).rgb;float y=dot(c,T);return (128.+224.*vec2((c.b-y)/1.8556,(c.r-y)/1.5748))/255.;}
  void main(){ivec2 a=ivec2(gl_FragCoord.xy);int x=4*a.x;int h=int(dims.y);
    if(a.y<h){ivec2 p=ivec2(x,a.y);color=vec4(Y(p),Y(p+ivec2(1,0)),Y(p+ivec2(2,0)),Y(p+ivec2(3,0)));}
    else {float y=2.*float(a.y-h)+1.;color=vec4(UV(vec2(float(x)+1.,y)),UV(vec2(float(x)+3.,y)));}}`);
  const prog=gl.createProgram();gl.attachShader(prog,vs);gl.attachShader(prog,fs);gl.linkProgram(prog);
  if(!gl.getProgramParameter(prog,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(prog));
  gl.useProgram(prog);gl.uniform2f(gl.getUniformLocation(prog,'dims'),w,h);gl.uniform1i(gl.getUniformLocation(prog,'source'),0);
  gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);gl.pixelStorei(gl.UNPACK_COLORSPACE_CONVERSION_WEBGL,gl.NONE);gl.disable(gl.DITHER);
  const tex=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,tex);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,w,h);
  const out=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,out);gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,w/4,h*3/2);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
  const fbo=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,fbo);
  gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,out,0);
  if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)throw Error('Incomplete capture buffer');
  gl.bindTexture(gl.TEXTURE_2D,tex);gl.viewport(0,0,w/4,h*3/2);
  let last=null,next=new Int32Array(w*h*3/8),first=true;
  const block=64; // 256 bytes per block.
  const ext=gl.getExtension('WEBGL_debug_renderer_info');
  const renderer=ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER);
  function packet(){
    const began=performance.now();
    gl.bindTexture(gl.TEXTURE_2D,tex);gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,gl.RGBA,gl.UNSIGNED_BYTE,source);
    gl.drawArrays(gl.TRIANGLES,0,3);const bytes=new Uint8Array(next.buffer);
    gl.readPixels(0,0,w/4,h*3/2,gl.RGBA,gl.UNSIGNED_BYTE,bytes);
    if(gl.isContextLost()||gl.getError()!==gl.NO_ERROR)throw Error('Capture GPU context failed');
    const copied=performance.now();
    let data;
    if(first){data=new Blob([new Uint32Array([0xffffffff]),bytes]);first=false;}
    else{
      const rs=[];let active=-1;
      for(let i=0;i<next.length;i+=block){
        let dirty=false;const end=Math.min(next.length,i+block);
        for(let j=i;j<end;j++)if(next[j]!==last[j]){dirty=true;break;}
        if(dirty&&active<0)active=i;
        if(!dirty&&active>=0){rs.push([active*4,(i-active)*4]);active=-1;}
      }
      if(active>=0)rs.push([active*4,(next.length-active)*4]);
      const total=rs.reduce((acc,r)=>acc+r[1],0);
      const payload=new Uint8Array(4+rs.length*8+total);
      const meta=new Uint32Array(payload.buffer,0,1+2*rs.length);meta[0]=rs.length;
      let cursor=(1+rs.length*2)*4;
      for(let j=0;j<rs.length;j++){const [offset,len]=rs[j];meta[1+j*2]=offset;meta[2+j*2]=len;payload.set(bytes.subarray(offset,offset+len),cursor);cursor+=len;}
      data=new Blob([payload]);
    }
    const swap=last;last=next;next=swap||new Int32Array(w*h*3/8);
    return {data,readMs:copied-began,packMs:performance.now()-copied};
  }
  return {packet, renderer};
};
