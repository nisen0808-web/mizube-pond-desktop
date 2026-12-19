/* One original painted squirrel, posed over varying branch depth and the original daylight. */
(() => {
  'use strict';
  const atlas = {"pages":["pose-0.webp","pose-1.webp","pose-2.webp","pose-3.webp","pose-4.webp","pose-5.webp","pose-6.webp","pose-7.webp","pose-8.webp","pose-9.webp"],"records":{"r1-0":[0,2,2,376,271,-211,-261],"r1-1":[0,549,2,373,272,-209,-262],"r1-2":[0,1096,2,369,272,-205,-262],"r1-3":[0,1643,2,366,273,-203,-263],"r1-4":[0,2,348,363,273,-200,-263],"r1-5":[0,549,348,358,272,-198,-263],"r1-6":[0,1096,348,355,272,-196,-263],"r1-7":[0,1643,348,352,272,-194,-263],"r1-8":[0,2,694,349,272,-193,-263],"r1-9":[0,549,694,348,273,-193,-264],"r1-10":[0,1096,694,347,273,-193,-264],"r1-11":[0,1643,694,349,271,-194,-262],"r1-12":[1,2,2,351,272,-196,-263],"r1-13":[1,549,2,353,270,-198,-262],"r1-14":[1,1096,2,356,269,-201,-261],"r1-15":[1,1643,2,359,268,-203,-260],"r1-16":[1,2,348,363,268,-206,-260],"r1-17":[1,549,348,367,267,-208,-259],"r1-18":[1,1096,348,371,267,-211,-259],"r1-19":[1,1643,348,375,267,-213,-259],"r1-20":[1,2,694,377,268,-214,-259],"r1-21":[1,549,694,378,268,-214,-259],"r1-22":[1,1096,694,378,269,-213,-260],"r1-23":[1,1643,694,377,270,-212,-260],"r2-0":[2,2,2,416,261,-238,-251],"r2-1":[2,549,2,411,264,-234,-254],"r2-2":[2,1096,2,407,266,-230,-256],"r2-3":[2,1643,2,400,268,-225,-258],"r2-4":[2,2,348,392,270,-219,-260],"r2-5":[2,549,348,382,271,-213,-261],"r2-6":[2,1096,348,375,272,-208,-262],"r2-7":[2,1643,348,370,271,-206,-262],"r2-8":[2,2,694,366,270,-204,-261],"r2-9":[2,549,694,364,271,-203,-262],"r2-10":[2,1096,694,363,269,-204,-260],"r2-11":[2,1643,694,364,268,-206,-259],"r2-12":[3,2,2,367,268,-209,-259],"r2-13":[3,549,2,372,266,-214,-257],"r2-14":[3,1096,2,380,264,-220,-255],"r2-15":[3,1643,2,386,262,-225,-253],"r2-16":[3,2,348,394,260,-230,-251],"r2-17":[3,549,348,401,257,-235,-248],"r2-18":[3,1096,348,408,255,-239,-246],"r2-19":[3,1643,348,414,254,-242,-245],"r2-20":[3,2,694,418,253,-245,-244],"r2-21":[3,549,694,419,254,-244,-244],"r2-22":[3,1096,694,420,256,-243,-246],"r2-23":[3,1643,694,418,258,-241,-248],"r3-0":[4,2,2,449,256,-261,-243],"r3-1":[4,549,2,443,260,-255,-246],"r3-2":[4,1096,2,436,263,-250,-250],"r3-3":[4,1643,2,427,266,-244,-254],"r3-4":[4,2,348,417,265,-236,-256],"r3-5":[4,549,348,405,266,-229,-258],"r3-6":[4,1096,348,395,268,-222,-260],"r3-7":[4,1643,348,387,269,-217,-261],"r3-8":[4,2,694,381,269,-214,-261],"r3-9":[4,549,694,376,269,-213,-261],"r3-10":[4,1096,694,375,268,-214,-260],"r3-11":[4,1643,694,378,267,-218,-259],"r3-12":[5,2,2,384,265,-223,-257],"r3-13":[5,549,2,392,262,-231,-254],"r3-14":[5,1096,2,401,257,-238,-249],"r3-15":[5,1643,2,411,252,-245,-244],"r3-16":[5,2,348,420,246,-252,-238],"r3-17":[5,549,348,431,241,-258,-233],"r3-18":[5,1096,348,439,236,-263,-228],"r3-19":[5,1643,348,445,236,-266,-229],"r3-20":[5,2,694,450,236,-268,-228],"r3-21":[5,549,694,452,241,-267,-231],"r3-22":[5,1096,694,454,246,-266,-233],"r3-23":[5,1643,694,453,252,-265,-239],"i0":[6,2,2,375,258,-224,-252],"i1":[6,549,2,372,262,-221,-256],"i2":[6,1096,2,367,264,-216,-258],"i3":[6,1643,2,361,267,-210,-261],"i4":[6,2,348,354,269,-203,-263],"i5":[6,549,348,348,270,-198,-264],"i6":[6,1096,348,343,271,-193,-265],"i7":[6,1643,348,338,272,-188,-266],"i8":[6,2,694,331,273,-182,-267],"i9":[6,549,694,327,274,-177,-268],"i10":[6,1096,694,321,275,-171,-269],"i11":[6,1643,694,316,276,-166,-270],"i12":[7,2,2,310,276,-160,-270],"i13":[7,549,2,304,275,-154,-269],"i14":[7,1096,2,301,274,-151,-268],"i15":[7,1643,2,300,273,-150,-267],"i16":[7,2,348,300,271,-150,-265],"p0":[7,549,348,331,273,-182,-267],"p1":[7,1096,348,316,267,-169,-261],"p2":[7,1643,348,301,262,-156,-256],"p3":[7,2,694,285,256,-143,-251],"p4":[7,549,694,269,253,-130,-248],"p5":[7,1096,694,252,247,-117,-243],"p6":[7,1643,694,236,244,-105,-240],"p7":[8,2,2,223,240,-94,-237],"p8":[8,549,2,209,238,-84,-236],"p9":[8,1096,2,199,236,-75,-234],"p10":[8,1643,2,247,236,-123,-234],"p11":[8,2,348,207,237,-123,-235],"p12":[8,549,348,216,238,-124,-236],"p13":[8,1096,348,226,240,-128,-237],"p14":[8,1643,348,234,244,-130,-240],"p15":[8,2,694,244,247,-134,-243],"p16":[8,549,694,256,252,-138,-247],"p17":[8,1096,694,322,272,-141,-267],"p18":[8,1643,694,327,274,-144,-268],"p19":[9,2,2,329,273,-146,-267],"p20":[9,549,2,331,273,-148,-267]},"branch":[3014,227,446,338]};
  const base = 'mammals/squirrel/';
  const segments=[[0,0],[.35,0],[.87,77],[1.46,177],[2.04,284],[2.63,390],[3.24,505],[3.88,608],[4.59,658],[11.5,658],[12.34,602],[12.91,505],[13.49,394],[14.08,282],[14.67,178],[15.28,73],[16.01,0],[32,0]];
  const incline=[[0,0],[68,-4],[159,-2],[260,9],[366,27],[485,53],[584,72],[658,81]];
  let branch,pages;
  const sat=x=>Math.max(0,Math.min(1,x));
  const smooth=(x,a,b)=>{const t=sat((x-a)/(b-a));return t*t*(3-2*t)};
  function ground(d){let i=1;while(i<incline.length-1 && d>incline[i][0])i++;const [a,b]=[incline[i-1],incline[i]];return a[1]+(b[1]-a[1])*sat((d-a[0])/(b[0]-a[0]));}
  function pose(t){
    let i=1;while(i<segments.length-1&&t>segments[i][0])i++;
    const [a,b]=[segments[i-1],segments[i]],q=sat((t-a[0])/(b[0]-a[0])),d=a[1]+(b[1]-a[1])*(.76*q+.24*smooth(q,0,1));
    const moving=a[1]!==b[1],run=moving ? smooth(t,.35,.65)*(1-smooth(t,4.2,4.59))+smooth(t,11.5,11.84)*(1-smooth(t,15.63,16.01)):0;
    const lift=moving?Math.sin(Math.PI*q)**1.7*21*run:0;
    let turn=0;if(t>7.2&&t<7.98)turn=smooth(t,7.2,7.98);else if(t>=7.98&&t<18.1)turn=1;else if(t>=18.1&&t<18.99)turn=1-smooth(t,18.1,18.99);
    const gesture=(c,w)=>Math.abs(t-c)<w?Math.sin((t-c)/w*Math.PI)*Math.sin(Math.PI*(t-c+w)/(2*w))**2:0;
    const flick=.88*gesture(5.64,.77)+.67*gesture(9.65,.85)+.86*gesture(17.22,.60)+.73*gesture(24.8,1.1)+.39*gesture(27.25,.8);
    return {d,lift,run,turn,flick,q};
  }
  async function load(loadImage){
    const values=await Promise.all(['branch.webp',...atlas.pages].map(name=>loadImage(base+name)));
    branch=values[0];pages=values.slice(1);
  }
  function stamp(g,key,weight=1){
    if(weight<=.001)return;
    const [page,x,y,w,h,ox,oy]=atlas.records[key];
    g.save();g.globalAlpha*=weight;g.drawImage(pages[page],x,y,w,h,ox,oy,w,h);g.restore();
  }
  function draw(ctx,time,period=32){
    if(!pages||!Number.isFinite(time)||!(period>0))return;
    const t=((time%period)+period)%period*32/period;
    const opacity=smooth(t,0,.30)*(1-smooth(t,28.2,29.1));
    if(opacity<.0001)return;
    const p=pose(t),x=3244+p.d,y=532+ground(p.d),tilt=.117*p.d/658;
    ctx.save();ctx.globalAlpha*=opacity;ctx.drawImage(branch,atlas.branch[0],atlas.branch[1]);
    ctx.save();ctx.translate(x+10,y-2);ctx.rotate(tilt);ctx.scale(1,.16);
    const radius=(105-p.lift*.75)*(1-.1*p.run),shade=ctx.createRadialGradient(0,0,0,0,0,radius);
    shade.addColorStop(0,'rgba(38,35,23,'+(.38-p.lift*.006)+')');shade.addColorStop(.56,'rgba(44,39,28,.18)');shade.addColorStop(1,'rgba(24,32,24,0)');
    ctx.fillStyle=shade;ctx.fillRect(-radius,-radius,2*radius,2*radius);ctx.restore();
    ctx.translate(x,y-p.lift);ctx.rotate(tilt);
    let prefix,pos,steps;
    if(p.turn>0&&p.turn<1){prefix='p';pos=p.turn*20;steps=21;}
    else{
      if(p.turn===1)ctx.scale(-1,1);
      if(p.run>.01){prefix='r'+Math.min(3,Math.max(1,Math.round(3*p.run)))+'-';pos=p.q*24;steps=24;}
      else{prefix='i';pos=8+p.flick*8;steps=17;}
    }
    const i=Math.floor(pos),next=prefix[0]==='r'?(i+1)%steps:Math.min(steps-1,i+1);
    const f=pos-i;
    // Small pose spacing keeps fur edges sharp during the paw and nose contacts.
    if(f<.5)stamp(ctx,prefix+(i%steps));else stamp(ctx,prefix+next);
    ctx.restore();
  }
  window.PondTreeSquirrel={load,draw};
})();

(function(){
'use strict';
const geo={"hop":{"n":48,"w":676,"h":438,"ax":346,"ay":407,"cols":4,"per":12,"pages":4},"graze":{"n":24,"w":574,"h":414,"ax":285,"ay":400,"cols":4,"per":12,"pages":2},"turn":{"n":45,"w":577,"h":422,"ax":288,"ay":408,"cols":4,"per":12,"pages":4}};
const landing=[{t:.62,d:.74,step:191,height:83},{t:1.65,d:.71,step:218,height:99},
 {t:2.75,d:.79,step:231,height:110},{t:11.85,d:.81,step:-196,height:89},
 {t:13.25,d:.82,step:-229,height:102},{t:14.42,d:.80,step:-215,height:101}];
const ox=3199,oy=3752;
let data;
const clamp=x=>Math.max(0,Math.min(1,x));
function smooth(x){x=clamp(x);return x*x*(3-2*x)}
function cross(t,a,b){return smooth((t-a)/(b-a))}
function grazes(t,a,b,speed) {
 const envelope=cross(t,a,a+.33)*(1-cross(t,b-.40,b));
 return envelope*(.13+.87*(.5-.5*Math.cos((t-a)*speed))+.032*Math.sin((t-a)*speed*3.1));
}
function state(seconds,period=32) {
 const t=((seconds%period)+period)%period/period*32;
 let x=0,z=0,mode='graze',p=0,side=1,turn=0;
 for(const hop of landing) {
   if(t<hop.t)break;
   if(t>=hop.t+hop.d){x+=hop.step;continue}
   const u=(t-hop.t)/hop.d,q=clamp((u-.17)/.67);
   const move=q*(.72+.28*q*(3-2*q));
   x+=hop.step*move;z=hop.height*(4*q*(1-q))*(.96+.04*Math.sin(q*Math.PI));
   p=u;mode='hop';break;
 }
 if(t>=8.90 && t<9.76){mode='turn';p=cross(t,8.90,9.76);turn=Math.sin(p*Math.PI)}
 else if(t>=9.76 && t<20.22)side=-1;
 else if(t>=20.22 && t<21.12){mode='turn';p=1-cross(t,20.22,21.12);turn=Math.sin(p*Math.PI)}
 if(mode==='graze') p=clamp(grazes(t,.12,.56,7)+grazes(t,4.05,8.65,2.6)+grazes(t,10,11.40,2.9)+grazes(t,15.6,20.0,2.43)+grazes(t,21.55,30.63,2.38));
 const ground=oy-((x/640)*13+Math.sin(Math.PI*clamp(x/640))*5);
 const mix=cross(t,.01,.43)*(1-cross(t,30.9,31.65));
 return {mode,p,x,z,side,turn,ground,mix,t};
}
async function load(loadImage) {
 const entries=Object.entries(geo);
 const arrays=await Promise.all(entries.map(async ([key,g])=>{
   const frames=await Promise.all(Array.from({length:g.pages},(_,i)=>loadImage('mammals/rabbit/'+key+i+'.webp')));
   return [key,frames];
 }));
 const [grass,front]=await Promise.all(['grass','grassfront'].map(name=>loadImage('mammals/rabbit/'+name+'.png')));
 data={grass,front,sets:Object.fromEntries(arrays)};
}
function ink(ctx,set,frame,x,y,dir) {
 const g=geo[set],page=Math.floor(frame/g.per),i=frame%g.per;
 const sx=(i%g.cols)*(g.w+4)+2,sy=Math.floor(i/g.cols)*(g.h+4)+2;
 ctx.save();ctx.translate(x,y);if(dir<0)ctx.scale(-1,1);
 ctx.drawImage(data.sets[set][page],sx,sy,g.w,g.h,-g.ax,-g.ay,g.w,g.h);
 ctx.restore();
}
function shade(ctx,x,y,rx,ry,opacity) {
 if(opacity<=0)return;
 ctx.save();ctx.translate(x,y);ctx.scale(rx,ry);
 const fill=ctx.createRadialGradient(0,0,0,0,0,1);fill.addColorStop(0,'rgba(36,38,10,'+opacity+')');
 fill.addColorStop(.45,'rgba(35,41,7,'+.62*opacity+')');fill.addColorStop(1,'rgba(21,40,7,0)');
 ctx.fillStyle=fill;ctx.fillRect(-1,-1,2,2);ctx.restore();
}
function draw(ctx,seconds,period=32) {
 if(!data)return;
 const s=state(seconds,period);if(s.mix<=0)return;
 ctx.save();ctx.globalAlpha*=s.mix;ctx.drawImage(data.grass,2856,3298);
 const flat=1-s.turn*.4,air=clamp(s.z/107);
 shade(ctx,ox+s.x+12+18*air,s.ground+1+7*air,191*flat+29*air,24+15*air,.48*(1-.32*air));
 shade(ctx,ox+s.x-4+s.side*-56*flat,s.ground-1,114*flat,10,.32*(1-air)*(1-air));
 shade(ctx,ox+s.x+s.side*87*flat,s.ground-13,52,7,.22*(1-air)*(1-air));
 const g=geo[s.mode],frame=Math.round(s.p*(g.n-1));
 ink(ctx,s.mode,frame,ox+s.x,s.ground-s.z,s.mode==='turn'?1:s.side);
 ctx.beginPath();ctx.rect(ox+s.x-275,s.ground-s.z-84,550,96);ctx.clip();
 ctx.drawImage(data.front,2850,3650);
 ctx.restore();
}
window.PondGrazingHare={load,draw,state};
})();

(function(){
 async function load(loadImage){await Promise.all([window.PondGrazingHare.load(loadImage),window.PondTreeSquirrel.load(loadImage)]);}
 function draw(ctx,t,period=32){window.PondTreeSquirrel.draw(ctx,t,period);window.PondGrazingHare.draw(ctx,t,period);}
 window.Mammals={load,draw};
})();