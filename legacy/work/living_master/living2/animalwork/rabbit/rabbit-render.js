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
