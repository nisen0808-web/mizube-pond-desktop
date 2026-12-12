(()=>{
'use strict';
const TAU=Math.PI*2, clamp=(x,a,b)=>Math.max(a,Math.min(b,x)),lerp=(a,b,n)=>a+(b-a)*n,ease=x=>x*x*(3-2*x);
const defaultShore={rabbitPath:[[143,328],[202,345],[271,351],[338,365],[405,374],[455,379]],branchPath:[[140,249],[147,224],[160,195],[176,169],[202,158],[232,149],[262,133],[288,127]],beds:[[135,350,63,10],[252,363,63,12],[357,379,68,11],[415,388,38,8]]};
function layout(w){return {...defaultShore,...w?.shore};}const cached=new Map();
function art(c,s,f,l,sw=.8){let p=cached.get(s);if(!p){p=new Path2D(s);cached.set(s,p);}if(f){c.fillStyle=f;c.fill(p);}if(l){c.strokeStyle=l;c.lineWidth=sw;c.lineJoin='round';c.lineCap='round';c.stroke(p);}}
function el(c,x,y,rx,ry,col,ang=0){c.fillStyle=col;c.beginPath();c.ellipse(x,y,Math.max(.01,rx),Math.max(.01,ry),ang,0,TAU);c.fill();}
function wash(c,x,y,X,Y,...stops){const p=c.createLinearGradient(x,y,X,Y);stops.forEach((s,i)=>p.addColorStop(i/(stops.length-1),s));return p;}
const routes=new WeakMap();function metric(p){if(routes.has(p))return routes.get(p);let d=[0];for(let i=1;i<p.length;i++)d.push(d[i-1]+Math.hypot(p[i][0]-p[i-1][0],p[i][1]-p[i-1][1]));let m={d,len:Math.max(1,d[d.length-1])};routes.set(p,m);return m;}
function along(points,t){const m=metric(points),d=clamp(t,0,1)*m.len;let i=1;while(i<points.length-1&&m.d[i]<d)i++;const a=points[i-1],b=points[i],n=(d-m.d[i-1])/(m.d[i]-m.d[i-1]||1);return {x:lerp(a[0],b[0],n),y:lerp(a[1],b[1],n),angle:Math.atan2(b[1]-a[1],b[0]-a[0])};}
function ear(c,x,y,angle,len,fur,inside){c.save();c.translate(x,y);c.rotate(angle);c.scale(1,len);
art(c,'M-2.6 1C-5-6-6-17-3.4-24C-2.2-27.3-.1-28 1.4-25.2C4.1-19.3 3.9-9.2 2.2-1Z',fur,'#6b574a',.77);
art(c,'M-1.5-4C-3.3-12.1-3.8-20.2-1.9-23.8C.1-22.2 1.6-13.4.6-6Z',inside);art(c,'M-2.8-16.9Q-3.5-22.6-2.1-25.2',null,'#f2dbbd',.58);c.restore();}
function rabbit(c,a,t,h){const pale=a.coat===0,fur=pale?'#dbc3a1':'#b3987d',back=pale?'#b3987d':'#937e68',cream=pale?'#f4e5c9':'#e7d4b7',ink='#6c594c';
const nibble=h||a.alert>0?0:Math.max(0,Math.sin(t*.49+a.phase))**7;
c.scale(1+h*.065,1-h*.04);c.save();c.translate(-9,-6);c.rotate(h*.8);art(c,'M0-7C-7-7-10-1-8 3C-13 4-16 5-15 7C-13 8-6 8-1 6C5 4 9 0 8-3Z',back,ink);c.restore();
art(c,'M-17-17C-21-21-28-20-29-15Q-31-9-26-8Q-23-5-18-8Z',cream,'#9e8771');art(c,'M-27.4-15Q-25-19-20.8-18.1',null,'#f9ecd1',1);
art(c,'M-21-8C-25-14-23-23-16-28C-8-33 2-30 7-25C11-22 16-22 18-17C21-9 14-5 7-4C-3-1-14-2-21-8Z',wash(c,-7,-30,1,-1,pale?'#e8d5b2':'#c7ac8f',fur,back),ink,.92);
art(c,'M-21-13C-19-23-14-26-8-26C-4-27-1-24-1-21C-8-23-14-18-14-10L-16-7Q-20-8-21-13Z',back);
art(c,'M-16-6C-10-4-5-4 2-6C8-9 11-16 15-17C18-13 15-6 10-4Q0 0-10-1Z',cream);
art(c,'M-18-8Q-19-17.8-11-21M-15.8-20l3-2M-11.8-24l3.15-.6',null,pale?'#ac8b6f':'#89715d',.73);
c.save();c.translate(-7,-6);c.rotate(h*.84);art(c,'M-6-1Q-6-6 1-8Q10-7 7-3L1 1Q7-.4 10 1Q13 3 8 4L-3 4Q-9 4-6-1Z',fur,ink,.88);art(c,'M2.4 2Q6.8 1 7.7 2.7M.1 2.6L3.7 2.6',null,'#a3876e',.59);c.restore();
c.save();c.translate(12,-10);c.rotate(-h*.52);art(c,'M-4-3Q-1-5 2-3Q3 1 2 5L6 6Q8 8 5 8.5L-.6 8Q-3 7-3 4Z',cream,ink,.65);c.restore();
c.save();c.translate(10,-24+nibble*3+.35*Math.sin(t*2));c.rotate(nibble*.53-h*.07);let tw=a.alert>0?Math.sin(t*12)*.12:Math.max(0,Math.sin(t*1.21+a.phase))**14*.17;ear(c,0,-3,-.28+tw-h*.4,.8,back,'#bd928a');ear(c,4,-3,.05-tw*.55-h*.43,.96,fur,'#d8aa9b');
art(c,'M-5-4C-1-10 6-10 11-7Q16-4 17 1L21 3Q21.5 6 18 8Q15 10 11 9C7 14 0 10-4 7Q-7 4-5-4Z',fur,ink,.83);
art(c,'M18 1.9Q16 4 11 5Q8 6 7 9.4Q11 12 15.6 9L19.4 7.5Q21.3 5.4 20 3.2Z',cream);
if(Math.cos(t*1.41+a.phase)>.998)art(c,'M8.7-3.2Q10.1-2 11.8-3.1',null,ink,.8);else{el(c,10.2,-3.25,1.76,2.11,'#403e37');el(c,10.77,-3.98,.56,.56,'#fff5dc');}
el(c,20.2,3.5,1.42,.86,'#a18076');art(c,'M18.6 6q-1.4 1.7-3.3 1.25M16 5.4l7.4-.8m-7 2.2 6.2.9',null,'#a28b77',.54);c.restore();}
function squirrel(c,a,t,h){const fur=a.coat?'#b9774c':'#a96340',shadow='#874e39',line='#714a36';
c.save();c.translate(-6,-9);c.rotate(Math.sin(t*1.65+a.phase)*.055-h*.31);
art(c,'M1 1C-7 5-22 5-27-4C-34-17-24-36-14-37C-7-40-2-37-3-34C3-35 8-31 5-29C10-27 8-22 4-20Q6-25 .8-25Q1-21-4-20Q-9-20-10-18C-5-19-6-16-9-15C-16-11-18-4-13-2Q-6 3-1-4Z',wash(c,-22,-36,-7,4,'#d2905f',fur,shadow),line,.85);
art(c,'M-23.8-10C-25-23-16.5-33-10-34Q-13-30-13-27Q-7.8-31-.7-29.2Q-6.7-28-10.4-24.7Q-10-24.8-7.4-24.2C-13-20.3-19.5-16-20.5-9.2Z','#d39160');
art(c,'M-26.2-5.5Q-28.3-13-24.8-20.2M-22.6-17Q-20-25-15-28M-23.5-4Q-21.2.7-15.9 1.7M-17.5-12.4Q-14.7-17.6-11.6-18.9',null,shadow,.83);
art(c,'M-24-22.7Q-20-30.8-15.8-32.4M-21.6-22Q-19.8-26-16.8-28.1M-10-33.3Q-6-35.1-3.3-33.7',null,'#e2aa77',.85);c.restore();
c.save();c.rotate(h*.26);art(c,'M-10-1C-18-2-19-11-15-17Q-11-24-3-23Q3-27 5-31C11-32 14-24 11-16L8-8Q5-1-2 0Z',wash(c,-7,-25,5,-2,'#cd8c62',fur,shadow),line,.9);
art(c,'M4-27Q8-29 11-26Q14-20.5 8.4-12.9Q4.9-6.2-.8-5.7Q-2.5-9 1-15Z','#e8c79d');
c.save();c.translate(-6,-4);c.rotate(h*.93);art(c,'M-6-4Q-3-10 2-7Q5-5 4-2L1.5.8L9.6 1.4Q13 3.8 8.4 4.8L-3 4Q-9 2-6-4Z',fur,line,.8);art(c,'M4.5 3l5.5.6M3.5 1.9l4.9.45',null,shadow,.55);c.restore();
c.save();c.translate(6,-18);c.rotate(-h*.3);art(c,'M0 0Q3-1 4 1L6 4L11 1L11 3Q10.4 4.6 6 7Q4.6 8.2 2.9 6.2L-.9 3Z',fur,line,.64);c.restore();
c.save();c.translate(7,-29+.25*Math.sin(t*4+a.phase));c.rotate(-h*.12+Math.sin(t*.82+a.phase)*.025);
art(c,'M-5.3-4.1Q-8.1-12.9-7-16.9L-5-14.2L-4-15.9Q-.6-10.3-.5-5.7Z',shadow,line,.7);art(c,'M.4-5Q-.6-14 1.6-18L2.6-14.6L4.3-17.4Q6.8-10.3 5.4-4.9Z',fur,line,.7);art(c,'M1.7-8Q1.4-11.8 2.3-13.6Q4.2-11 3.9-8.4Z','#d59a80');
art(c,'M-6.9-3.7Q-5.6-8.5 1.6-9Q8-9.7 10.1-5.2L12.6-2.1L17.4.5Q17.3 3 14.1 4.1Q10.9 7.9 5.8 7.1Q-.5 9.1-5.1 5.5Q-9 2-6.9-3.7Z',fur,line,.81);art(c,'M16.7.3Q11.4.3 9.4 2.8Q7.3 5 4.6 4.9Q3.2 6.1 2.7 7.8Q10.1 9.8 14.1 4.1Q17 3 16.7.3Z','#efcc9e');el(c,6.8,-3.6,1.7,1.85,'#49342e');el(c,7.35,-4.2,.5,.5,'#fff0ce');el(c,16.7,.6,1.2,.92,'#614435');c.restore();
if(a.nut&&!h){c.save();c.translate(16.3,-17.3);c.rotate(-.25);art(c,'M-2-1.5Q-3.4 1 .2 4Q2.8 2.3 2.7-1.5Z','#bb915d','#745839',.5);art(c,'M-3.2-.9Q-3.4-4 0-3.8Q3-4 3.7-.9Q.3.3-3.2-.9Z','#876643');c.restore();}c.restore();}
const palette={spring:['#6c8458','#9faf70','#fff1ca','#ebbcab','#bdc3d9','#f2cf80'],summer:['#5f7c4f','#9eb16e','#e39179','#fff0b9','#97b8d1','#d8a7bf'],autumn:['#887552','#aa9458','#d6adbd','#ebcb73','#c68a81','#f5e0b3'],winter:['#988d82','#9f9b90','#cbbfaa','#dccfc0','#b6aca9','#e0d9cb']};
function flower(c,x,y,p,w,t){const pal=palette[w.season]||palette.spring,sleep=w.season==='winter',g=clamp((p.age+.04)/1.25,.04,1),o=clamp((p.age-.68)/.65,0,1),h=p.height*(sleep?.67:1)*g,dx=(p.lean+Math.sin(t*.91+p.phase)*(.7+Math.min(2,Math.abs(w.wind||0))*.55))*g;
c.save();c.translate(x,y);c.lineWidth=.72+.43*g;c.strokeStyle=pal[0];c.beginPath();c.moveTo(0,0);c.quadraticCurveTo(dx*.7-.8,-h*.48,dx,-h);c.stroke();
if(!sleep&&p.age<3.7){c.save();c.translate(dx*.38,-h*.29);c.scale(g,g);art(c,'M0 0Q-6-.3-8.3-5.8Q-2.2-5.1 0 0Z',pal[0]);c.translate(dx*.31,-h*.21);art(c,'M0 .6Q1.8-4.9 7.5-6.8Q7.3-1.7 0 .6Z',pal[1]);c.restore();}
c.translate(dx,-h);if(sleep||p.age>3.7){for(let j=-1;j<=1;j++){c.strokeStyle=pal[0];c.lineWidth=.7;c.beginPath();c.moveTo(0,1);c.lineTo(j*1.5,-2);c.stroke();el(c,j*1.5,-2.4,.68,1.16,'#ad9679',j*.2);}}
else if(o<.12){el(c,0,0,1.2*g,2.15*g,pal[0],-.15);if(p.age>.5)el(c,.2,-1.3,g,1.3*g,pal[p.kind+2]);}
else{c.rotate(p.phase*.25+dx*.04);const n=[6,5,5,9][p.kind],s=(1.8+p.flowerSize)*(.3+.7*o);for(let j=0;j<n;j++){c.rotate(TAU/n);el(c,0,-s*.66,s*(p.kind===3?.3:.55),s*.93,pal[p.kind+2]);if(j%2===0)el(c,.04,-s*.72,s*.1,s*.4,'rgba(255,247,218,.51)');}el(c,0,0,s*.45,s*.41,'#c89655');}c.restore();}
function paintedBankAnimal(c,a,now,arch){
 const sheets=globalThis.PondAnimalArt;if(!sheets)return false;
 const rabbit=a.kind==='rabbit';
 const airborne=a.duration>0&&a.elapsed/a.duration>.18&&a.elapsed/a.duration<.81;
 const slug=rabbit?(airborne?'rabbit-hop':'rabbit'):(airborne?'squirrel-run':'squirrel');
 const width=rabbit?(airborne?56:38):(airborne?62:40);
 const breath=Math.sin(now*(rabbit?2:1.65)+a.phase),phase=now*(a.alert>0?4.4:1.7)+a.phase;
 c.save();
 c.rotate(airborne?Math.cos(Math.PI*a.elapsed/a.duration)*(rabbit?-.1:-.07):breath*.009);
 c.scale(1+(airborne?.014*arch:.004*breath),1+.009*breath);
 const ok=sheets.draw(c,slug,phase,width,rabbit?.51:.47,airborne?.90:.98);
 c.restore();return ok;
}
function footShadow(c,x,y,scale,arch,branch){
 c.save();c.translate(x-scale*(branch?1:1.8),y+.9*scale);
 c.scale(scale*(branch?10:15)*(1+.15*arch),scale*(branch?1.8:2.4));
 const brush=c.createRadialGradient(0,0,.045,0,0,1);
 const opacity=(branch?.42:.46)*(1-.67*arch);
 brush.addColorStop(0,'rgba(38,40,33,'+opacity+')');
 brush.addColorStop(.52,'rgba(41,49,33,'+(opacity*.62)+')');
 brush.addColorStop(1,'rgba(43,52,37,0)');
 c.fillStyle=brush;c.fillRect(-1,-1,2,2);c.restore();
}
function create(o={}){const saved=o.saved?.version===1?o.saved:null;let rng=(saved?.rng??o.seed??15986)>>>0||1;const rand=()=>{rng^=rng<<13;rng^=rng>>>17;rng^=rng<<5;return (rng>>>0)/4294967296;},range=(a,b)=>lerp(a,b,rand());let now=saved?.now||0,day=saved?.day||0,serial=saved?.serial||1,prev=saved?.season||'spring',totals={rabbits:0,squirrels:0,flowers:0,...saved?.totals},geo=defaultShore;
let animals=saved?.animals?.map(x=>({...x})),plants=saved?.plants?.map(x=>({...x}))||[],initialized=!!saved?.gardensInitialized;
let offline=saved?clamp((Date.now()-(saved.storedTime||Date.now()))/1000,0,3*3600):0;
function animal(kind,t,age,sex){return {id:serial++,kind,t,age,sex,coat:Math.floor(rand()*2),size:range(.93,1.08),direction:rand()<.5?-1:1,wait:range(1,6),from:t,to:t,elapsed:0,duration:0,phase:rand()*TAU,burst:0,alert:0,nextLitter:day+range(4,8),retire:range(46,74),nut:rand()<.69};}
if(!animals){animals=[animal('rabbit',.48,9,'f'),animal('rabbit',.79,4.1,'m'),animal('squirrel',.65,13,'f'),animal('squirrel',.2,6.8,'m')];animals[0].direction=1;animals[2].direction=1;animals[1].coat=1-animals[0].coat;animals[3].coat=1-animals[2].coat;}
function sprout(bed,u,v,age,k){return {id:serial++,bed,u,v,age,kind:k??Math.floor(rand()*4),height:range(9,21),flowerSize:range(.45,1.35),lean:range(-2.8,2.8),phase:rand()*TAU,seeded:false};}
function beds(){if(initialized)return;geo.beds.forEach((b,i)=>{for(let j=0;j<7;j++){let a=rand()*TAU,r=Math.sqrt(rand())*.88;plants.push(sprout(i,Math.cos(a)*r,Math.sin(a)*r,range(.25,3.55),(i+j)%4));}});initialized=true;}
function grow(d,w){day+=d;animals.forEach(a=>a.age+=d);for(const kind of ['rabbit','squirrel']){const group=animals.filter(a=>a.kind===kind),m=kind==='rabbit'?7:11,ad=group.filter(a=>a.age>=m),mom=ad.find(a=>a.sex==='f'&&day>=a.nextLitter);if(w.season!=='winter'&&group.length<(kind==='rabbit'?5:4)&&mom&&ad.some(a=>a.sex==='m')){animals.push(animal(kind,clamp(mom.t+range(-.07,.07),.07,.93),0,group.filter(a=>a.sex==='f').length>group.length/2?'m':'f'));mom.nextLitter=day+range(8,13);totals[kind==='rabbit'?'rabbits':'squirrels']++;}for(const a of group)if(a.age>a.retire&&ad.some(b=>b.id!==a.id&&b.sex===a.sex&&b.age<a.age))animals=animals.filter(b=>b.id!==a.id);}
if(w.season==='winter')return;const seeds=[];plants.forEach(p=>{p.age+=d*(w.season==='autumn'?.7:1);if(!p.seeded&&p.age>=3.7){p.seeded=true;if(plants.length+seeds.length<64){let u=p.u+range(-.32,.32),v=p.v+range(-.38,.38),r=Math.hypot(u,v);if(r>.95){u*=.95/r;v*=.95/r;}seeds.push(sprout(p.bed,u,v,0,p.kind));totals.flowers++;}}});plants=plants.filter(p=>p.age<5.3).concat(seeds);if(!plants.length){initialized=false;beds();}}
function step(dt,w={}){if(!Number.isFinite(dt)||dt<=0)return;geo=layout(w);beds();prev=w.season||'spring';let days=(Math.min(dt,10800)*clamp(w.growthRate??1,0,120)+offline)/75;offline=0;while(days>1e-7){let d=Math.min(.34,days);grow(d,w);days-=d;}let f=Math.min(.2,dt);now+=f;
for(let a of animals){a.alert=Math.max(0,a.alert-f);if(a.duration){a.elapsed+=f;const t=clamp(a.elapsed/a.duration,0,1);a.t=lerp(a.from,a.to,ease(t));if(t===1){a.duration=0;a.wait=a.burst>0?range(.06,.19):range(2.6,9);if(a.burst>0)a.burst--;}}else if((a.wait-=f)<=0){let path=a.kind==='rabbit'?geo.rabbitPath:geo.branchPath;if(a.t<.09)a.direction=1;else if(a.t>.91)a.direction=-1;else if(!a.burst&&rand()<.34)a.direction*=-1;if(!a.burst)a.burst=Math.floor(range(1,4));a.from=a.t;a.to=clamp(a.t+a.direction*range(a.kind==='rabbit'?8:6,a.alert>0?31:20)/metric(path).len,.035,.965);a.elapsed=0;a.duration=a.kind==='rabbit'?range(.4,.66):range(.22,.38);}}}
function place(a){let isR=a.kind==='rabbit',pts=isR?geo.rabbitPath:geo.branchPath,p=along(pts,a.t),h=a.duration?Math.sin(Math.PI*clamp(a.elapsed/a.duration,0,1)):0,k=(isR?.77:.74)*a.size*(.5+.5*ease(clamp(a.age/(isR?7:11),0,1)));return {...p,h,k,jump:(isR?9:5)*h*k*(a.alert>0?1.35:1)};}
function draw(c,w={}){geo=layout(w);beds();let layer=animals.map(a=>({a,...place(a)}));plants.forEach(p=>{let b=geo.beds[p.bed%geo.beds.length];if(b)layer.push({p,x:b[0]+p.u*b[2],y:b[1]+p.v*b[3]});});layer.sort((a,b)=>a.y-b.y);
for(let e of layer){if(e.p){flower(c,e.x,e.y,e.p,w,now);continue;}let a=e.a,isR=a.kind==='rabbit',path=isR?geo.rabbitPath:geo.branchPath;
footShadow(c,e.x,e.y,e.k,e.h,!isR);c.save();c.translate(e.x,e.y-e.jump);
if(!isR){let ang=e.angle;if(ang>Math.PI/2)ang-=Math.PI;if(ang<-Math.PI/2)ang+=Math.PI;c.rotate(clamp(ang,-1.3,1.3)*(.68+e.h*.18));}
let flip=along(path,clamp(a.t+.005,0,1)).x<along(path,clamp(a.t-.005,0,1)).x?-1:1;c.scale(flip*a.direction*e.k,e.k);if(!paintedBankAnimal(c,a,now,e.h)){if(isR)rabbit(c,a,now,e.h);else squirrel(c,a,now,e.h);}c.restore();}}
function plant(x,y,w){if(w)geo=layout(w);beds();if(plants.length>=82)return false;let b,idx=-1,u,v,min=1;geo.beds.forEach((a,i)=>{let U=(x-a[0])/a[2],V=(y-a[1])/a[3],d=U*U+V*V;if(d<=min){min=d;b=a;idx=i;u=U;v=V;}});if(!b)return false;plants.push(sprout(idx,u,v,.16));totals.flowers++;return true;}
function tap(x,y,w){if(w)geo=layout(w);for(let a of [...animals].reverse()){let e=place(a),r=a.kind==='rabbit',px=e.x+(r?0:-4)*e.k,py=e.y-e.jump-(r?19:24)*e.k;if(((x-px)/(29*e.k+3))**2+((y-py)/((r?28:27)*e.k+3))**2>1)continue;a.alert=3.8;a.wait=.25;a.burst=r?2:4;a.direction=x<px?1:-1;if(a.t<.2)a.direction=1;else if(a.t>.8)a.direction=-1;return r?'草兔竖起了耳朵':'松鼠抱紧松果，沿着树枝跑开了';}return plant(x,y,w)?'种下一粒野花种子':false;}
function save(){return {version:1,rng,now,day,serial,storedTime:Date.now(),season:prev,gardensInitialized:initialized,totals:{...totals},animals:animals.map(a=>({...a})),plants:plants.map(p=>({...p}))};}
function summary(){return {rabbits:animals.filter(a=>a.kind==='rabbit').length,squirrels:animals.filter(a=>a.kind==='squirrel').length,young:animals.filter(a=>a.age<(a.kind==='rabbit'?7:11)).length,flowers:plants.length,blooming:prev==='winter'?0:plants.filter(p=>p.age>=.68&&p.age<3.7).length,births:{rabbit:totals.rabbits,squirrel:totals.squirrels},newFlowers:totals.flowers,day};}
return {step,draw,tap,plant,save,summary};} (globalThis.window||globalThis).PondShore={create,defaultShore};
})();
