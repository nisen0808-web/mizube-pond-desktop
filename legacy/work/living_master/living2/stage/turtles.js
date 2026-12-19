/* Layered, registered texture animation of the two turtles in the original illustration. */
(() => {
'use strict';
const boxes={"rshell":[140,122,253,215],"rhead":[106,100,157,166],"rfront":[96,151,159,186],"rhind":[192,191,227,241],"rtail":[224,200,261,242],"stone":[68,72,289,271],"pond":[13,28,2038,569],"whead":[97,109,248,214],"wshell":[216,146,562,234],"reflection":[56,207,621,321],"fore":[0,0,652,520]}, TAU=2*Math.PI;
const shore=[5210,3910], pond=[11000,3370], front=[4860,3800];
let art, wash, wet;
const clamp=(v,a=0,b=1)=>Math.max(a,Math.min(b,v));
const smooth=v=>{const x=clamp(v);return x*x*(3-2*x)};
function local(t,p){return ((t%p)+p)%p/p*32;}
function off(w,h){const c=document.createElement('canvas');c.width=w;c.height=h;return c;}
async function load(loadImage){
  const imgs={};await Promise.all([...Object.keys(boxes),'wfront','whind'].map(async n=>{imgs[n]=await loadImage('turtles/'+n+'.png')}));
  const p=imgs.pond,pb=boxes.pond;wash=off(p.width,p.height);
  let c=wash.getContext('2d');c.drawImage(p,0,0);c.globalCompositeOperation='destination-in';
  c.translate(920-pb[0],294-pb[1]);c.scale(384,156);
  const g=c.createRadialGradient(0,0,0,0,0,1);g.addColorStop(0,'white');g.addColorStop(.82,'white');g.addColorStop(1,'transparent');
  c.fillStyle=g;c.fillRect(-1,-1,2,2);
  const shell=imgs.wshell;wet=off(shell.width,shell.height);c=wet.getContext('2d');
  c.drawImage(shell,0,0);c.globalCompositeOperation='source-atop';c.fillStyle='rgba(15,111,146,.76)';c.fillRect(0,0,wet.width,wet.height);
  art=imgs;
}
function native(ctx,n,o){const b=boxes[n];ctx.drawImage(art[n],o[0]+b[0],o[1]+b[1]);}
function piece(ctx,n){const b=boxes[n];ctx.drawImage(art[n],b[0],b[1]);}
function limb(ctx,n,x,y,w,h,ang,alpha,flip=false){
  ctx.save();ctx.translate(x,y);ctx.rotate(ang);ctx.scale(flip?-1:1,1);ctx.globalAlpha*=alpha;
  ctx.drawImage(art[n],-.86*w,-.26*h,w,h);ctx.restore();
}
function rockPose(t){
  if(t<14.5)return {dx:-16.6*t,dy:-5.1*t+.011*t*t,vis:1-smooth((t-12)/2.5),s:1-.048*smooth(t/14),turn:-.06*Math.sin(t*.18)};
  if(t<17.2)return {dx:-244,dy:-72,vis:0,s:.94,turn:0};
  const r=32-t;return {dx:3.1*r,dy:5.85*r+.205*r*r,vis:smooth((t-17.2)/1.2),s:1-.055*r/14.8,turn:.042*Math.sin(r*.21)};
}
function stepFoot(ctx,n,x,y,beat,direction){
  const stride=Math.sin(beat),lift=smooth((-.14-stride)/.82);
  const dx=7.6*stride,dy=3.3*stride-3.7*lift,b=boxes[n];
  ctx.save();ctx.translate(x+.25*dx,y+.25*dy);ctx.rotate(direction*.16*stride);
  ctx.transform(1+.035*stride,0,.09*stride,1+.08*lift,0,0);
  ctx.drawImage(art[n],b[0]-x+.66*dx,b[1]-y+.68*dy);ctx.restore();
}
function drawRock(ctx,seconds,period=32){
  if(!art)return;const t=local(seconds,period);if(t===0)return;
  native(ctx,'stone',shore);const p=rockPose(t);if(p.vis<.001)return;
  const stride=TAU*.75*t,phase=Math.sin(stride);
  ctx.save();ctx.translate(shore[0]+p.dx,shore[1]+p.dy);ctx.globalAlpha*=p.vis;
  ctx.translate(178,186);ctx.rotate(p.turn-.008*phase);ctx.scale(p.s,p.s);ctx.translate(-178,-186);
  ctx.save();ctx.translate(171,197);ctx.rotate(.48);ctx.scale(66,12);
  const s=ctx.createRadialGradient(0,0,.12,0,0,1);s.addColorStop(0,'rgba(23,36,20,.46)');s.addColorStop(1,'rgba(23,36,20,0)');
  ctx.fillStyle=s;ctx.fillRect(-1,-1,2,2);ctx.restore();
  limb(ctx,'rfront',157,160,36,17,.11-.20*phase,.66);limb(ctx,'rhind',230,200,28,25,.1+.23*phase,.64);
  piece(ctx,'rtail');stepFoot(ctx,'rhind',204,201,stride+Math.PI,1);stepFoot(ctx,'rfront',149,161,stride,-1);
  ctx.save();ctx.translate(145-3.8*phase,154-1.7*phase);ctx.rotate(.045*phase);ctx.scale(1+.042*phase,1);ctx.translate(-145,-154);piece(ctx,'rhead');ctx.restore();
  ctx.translate(0,-.46*(1-Math.cos(2*stride)));piece(ctx,'rshell');ctx.restore();
  native(ctx,'fore',front);
}
function waterPose(t){
  const theta=TAU*t/32,q=theta+.095*Math.sin(2*theta),c=Math.cos(q),s=Math.sin(q);
  return {x:11935-590*Math.sin(q),y:3676+73*(1-c)+21*Math.sin(2*q),c,s,bank:.035*Math.sin(2*q),
    size:1+.038*(1-c)/2,stroke:TAU*23*t/32+.14*Math.sin(theta*3)};
}
function arc(ctx,x,y,rx,ry,opacity,phase){
  if(opacity<.006)return;
  for(let j=0;j<3;j++){
    const a=.47+j*2.02+.17*Math.sin(phase+j),b=a+1.38+.18*Math.sin(j+phase*.6);
    ctx.beginPath();ctx.ellipse(x,y,rx,ry,0,a,b);ctx.strokeStyle='rgba(185,231,238,'+opacity+')';ctx.lineWidth=1.8;ctx.stroke();
    if(j!==1){ctx.beginPath();ctx.ellipse(x,y+1.9,rx*.992,ry*.996,0,a+.08,b-.11);ctx.strokeStyle='rgba(13,85,113,'+(opacity*.65)+')';ctx.lineWidth=2.7;ctx.stroke();}
  }
}
function wake(ctx,t){
  // Each impulse expands independently in the water after the swimmer has advanced.
  const gap=.8,total=8;
  const elapsed=t%gap;
  for(let i=total-1;i>=0;i--){
    const age=i*gap+elapsed,then=waterPose((t-age+32)%32);
    arc(ctx,then.x,then.y+10,145+age*53,15+age*9,.37*Math.exp(-.40*age)*smooth(age/.2),age*1.2);
  }
}
function swimmer(ctx,p,t){
  const side=Math.abs(p.c), sign=p.c>=0?1:-1;
  const span=.48+.52*side,near=.5+.5*smooth(Math.sin(Math.PI*t/32)*5),f=p.stroke;
  ctx.save();ctx.translate(p.x,p.y);ctx.rotate(p.bank);ctx.scale(p.size,p.size);
  const nx=-164*p.c,ny=-23+Math.sign(p.s)*(1-side)*27,sx=55*p.c;
  const w=art.wshell.width*span,h=art.wshell.height*(1+.085*(1-side));
  function foot(n,x,key,close,rear){
    const phase=Math.sin(f+key),power=.5*(1+Math.cos(f+key)),len=(rear?78:91)*(.61+.39*side);
    const jointY=(close?1:-1)*(7+9*(1-side))+(close?2:0);
    limb(ctx,n,x+(rear?7:9)*phase*p.c,jointY,len,(rear?29:37)*(1+.24*power),
      (close?-.45:.54)*sign+(close?-.60:.54)*phase*sign,near*(close?.73:.44),sign<0);
  }
  function shell(){
    // Retain the sunlit side in world space during a turn.
    ctx.save();ctx.translate(sx,0);ctx.transform(1,0,.055*(1-p.c),1,0,0);
    ctx.drawImage(art.wshell,-w/2,-h+26,w,h);ctx.restore();
  }
  function head(a){
    if(a<.004)return;const ext=(1.7+5.5*side)*Math.sin(f-.4);
    // At the apex it retracts its head below the surface; it resurfaces in
    // the new direction without producing two ghosted head silhouettes.
    const surfaced=smooth((side-.055)/.38);if(surfaced<.003)return;
    function copy(flip,opacity){
      if(opacity<.004)return;ctx.save();ctx.globalAlpha*=a*opacity;ctx.translate(nx-ext*p.c,ny+.22*ext);
      ctx.scale((flip?-1:1)*(.51+.49*side),1);ctx.rotate(.025*Math.sin(f));
      ctx.drawImage(art.whead,-art.whead.width*.5,-art.whead.height*.7);ctx.restore();
    }copy(p.c<0,surfaced);
  }
  const rb=boxes.reflection;ctx.save();ctx.globalAlpha*=.85;ctx.scale((p.c<0?-1:1)*(.53+.47*side),1);
  ctx.drawImage(art.reflection,rb[0]-335,rb[1]-206);ctx.restore();
  foot('wfront',-54*p.c,Math.PI,false,false);foot('whind',108*p.c,.35,false,true);
  const headInFront=smooth((p.s+.18)/.3);head(1-headInFront);
  ctx.save();ctx.globalAlpha*=near*.31;ctx.translate(sx,20);ctx.scale(1,-1);ctx.drawImage(wet,-w*.49,-h*.37,w*.98,h*.37);ctx.restore();
  foot('wfront',-54*p.c,0,true,false);foot('whind',108*p.c,Math.PI+.35,true,true);
  shell();head(headInFront);arc(ctx,0,18,.51*w+32,10.3,.44,f*.09);ctx.restore();
}
function drawWater(ctx,seconds,period=32){
  if(!art)return;const t=local(seconds,period);if(t===0)return;
  const end=Math.min(t,32-t);ctx.save();ctx.globalAlpha*=smooth(end/1.42);native(ctx,'pond',pond);ctx.restore();
  const b=boxes.pond;ctx.drawImage(wash,pond[0]+b[0],pond[1]+b[1]);
  ctx.save();ctx.globalAlpha*=smooth(end/1.13);wake(ctx,t);ctx.restore();swimmer(ctx,waterPose(t),t);
}
function seamless(draw){
  return function(ctx,t,p=32){
    const time=local(t,p),edge=Math.min(time,32-time);if(edge<.00001)return;
    ctx.save();ctx.globalAlpha*=smooth(edge/.25);draw(ctx,t,p);ctx.restore();
  };
}
window.Turtles={load,drawRock:seamless(drawRock),drawWater:seamless(drawWater)};
})();

