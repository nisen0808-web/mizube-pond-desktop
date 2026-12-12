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
const palette={spring:['#6c8458','#9faf70','#fff1ca','#ebbcab','#bdc3d9','#f2cf80'],summer:['#5f7c4f','#9eb16e','#e39179','#fff0b9','#97b8d1','#d8a7bf'],autumn:['#887552','#aa9458','#d6adbd','#ebcb73','#c68a81','#f5e0b3'],winter:['#988d82','#9f9b90','#cbbfaa','#dccfc0','#b6aca9','#e0d9cb']};
function flower(c,x,y,p,w,t){const pal=palette[w.season]||palette.spring,sleep=w.season==='winter',g=clamp((p.age+.04)/1.25,.04,1),o=clamp((p.age-.68)/.65,0,1),h=p.height*(sleep?.67:1)*g,dx=(p.lean+Math.sin(t*.91+p.phase)*(.7+Math.min(2,Math.abs(w.wind||0))*.55))*g;
c.save();c.translate(x,y);c.lineWidth=.72+.43*g;c.strokeStyle=pal[0];c.beginPath();c.moveTo(0,0);c.quadraticCurveTo(dx*.7-.8,-h*.48,dx,-h);c.stroke();
if(!sleep&&p.age<3.7){c.save();c.translate(dx*.38,-h*.29);c.scale(g,g);art(c,'M0 0Q-6-.3-8.3-5.8Q-2.2-5.1 0 0Z',pal[0]);c.translate(dx*.31,-h*.21);art(c,'M0 .6Q1.8-4.9 7.5-6.8Q7.3-1.7 0 .6Z',pal[1]);c.restore();}
c.translate(dx,-h);if(sleep||p.age>3.7){for(let j=-1;j<=1;j++){c.strokeStyle=pal[0];c.lineWidth=.7;c.beginPath();c.moveTo(0,1);c.lineTo(j*1.5,-2);c.stroke();el(c,j*1.5,-2.4,.68,1.16,'#ad9679',j*.2);}}
else if(o<.12){el(c,0,0,1.2*g,2.15*g,pal[0],-.15);if(p.age>.5)el(c,.2,-1.3,g,1.3*g,pal[p.kind+2]);}
else{c.rotate(p.phase*.25+dx*.04);const n=[6,5,5,9][p.kind],s=(1.8+p.flowerSize)*(.3+.7*o);for(let j=0;j<n;j++){c.rotate(TAU/n);el(c,0,-s*.66,s*(p.kind===3?.3:.55),s*.93,pal[p.kind+2]);if(j%2===0)el(c,.04,-s*.72,s*.1,s*.4,'rgba(255,247,218,.51)');}el(c,0,0,s*.45,s*.41,'#c89655');}c.restore();}
const shoreCells=new WeakMap();
function chooseCell(a,now,move){
 const hare=a.kind==='rabbit',active=hare?move>.20&&move<.80:move>.12&&move<.91;
 const name=hare?(active?'rabbit-hop':'rabbit'):(active?'squirrel-run':'squirrel');
 const data=globalThis.PondAnimalArt?.get(name,0);if(!data)return null;
 const width=hare?(active?80:55):(active?52.5:45);
 let motion=0,gesture=0;
 if(!active){
  const cycle=(now+a.phase)%11.4;
  if(a.alert>0)motion=-Math.sin(Math.min(1,a.alert/2)*Math.PI*.5);
  else if(a.behavior==='nibble'||a.behavior==='groom')motion=Math.sin((now+a.phase)*(hare?4.5:6.3))*.70;
  else if(cycle<2.6)motion=(.5-.5*Math.cos(cycle*TAU/1.3))*.64;
  if(hare&&a.behavior==='listen')gesture=Math.sin((now+a.phase)*6.2);
  if(!hare&&(cycle<.85||a.alert>0))gesture=Math.sin((now+a.phase)*8.2);
 }
 const chin=Math.round(motion*3),flick=Math.round(gesture*2),key=chin+flick*8;
 let variants=shoreCells.get(data);if(!variants){variants=new Map();shoreCells.set(data,variants);}
 let frame=variants.get(key);
 if(!frame){
  frame=document.createElement('canvas');frame.width=data.frame.width;frame.height=data.frame.height;
  const ctx=frame.getContext('2d');
  let basis=data.frame;
  if(flick){
   const flex=document.createElement('canvas');flex.width=frame.width;flex.height=frame.height;
   const fc=flex.getContext('2d');
   if(hare){
    // Only the tip of the long pinna passes through these upper scanlines.
    for(let y=0;y<frame.height;y++){
     const u=(y-data.pad)/data.height,tip=Math.max(0,1-u/.37)**1.7;
     fc.drawImage(basis,0,y,frame.width,1,flick*.017*data.width*tip,y,frame.width,1);
    }
   }else{
    // Tail flex is confined behind the haunch. Claws stay registered to bark.
    for(let x=0;x<frame.width;x++){
     const u=(x-data.pad)/data.width,tail=Math.max(0,1-u/.43)**1.6;
     fc.drawImage(basis,x,0,1,frame.height,x,flick*.035*data.height*tail,1,frame.height);
    }
   }
   basis=flex;
  }
  if(!chin)ctx.drawImage(basis,0,0);
  else{
   // Graze/sniff/groom only in front of the forepaw. The spine and loaded toes do not shift.
   for(let x=0;x<frame.width;x++){
    const u=(x-data.pad)/data.width;
    const head=ease(clamp((u-(hare?.63:.82))/(hare?.30:.14),0,1));
    const dip=chin/3*head*data.height*(hare?.046:.052);
    ctx.drawImage(basis,x,0,1,frame.height,x,dip,1,frame.height);
   }
  }
  ctx.globalCompositeOperation='source-atop';
  const tint=ctx.createLinearGradient(0,data.pad+data.height*.50,0,data.pad+data.height);
  tint.addColorStop(0,'transparent');
  tint.addColorStop(1,hare?'rgba(119,135,67,.14)':'rgba(82,82,53,.13)');
  ctx.fillStyle=tint;ctx.fillRect(0,0,frame.width,frame.height);variants.set(key,frame);
 }
 return {data,frame,width,active,hare};
}
function paintAnimal(c,a,e,now){
 const cel=chooseCell(a,now,e.fraction);if(!cel)return false;
 const {data,frame,width,active,hare}=cel;
 const op=width/data.width,height=data.height*op,pad=data.pad*op;
 const ax=hare?(active?lerp(.52,.48,e.fraction):.47):(active?.62:.64);
 const ay=hare?(active?lerp(.970,.80,e.fraction):.975):(active?.945:.95);
 c.drawImage(frame,-width*ax-pad,-height*ay-pad,frame.width*op,frame.height*op);
 return true;
}
function trackAngle(angle){
 if(angle>Math.PI/2)angle-=Math.PI;
 if(angle<-Math.PI/2)angle+=Math.PI;
 return clamp(angle,-.82,.82);
}
function footShadows(c,e,isHare){
 c.save();c.translate(e.x,e.y+.22*e.k);c.rotate(e.aAngle);
 const spread=e.air,body=isHare?18:13,by=isHare?1.6:1.05;
 function dab(x,y,rx,ry,strength){
  c.save();c.translate(x*e.k,y*e.k);c.scale(rx*e.k,ry*e.k);
  const ink=c.createRadialGradient(0,0,.04,0,0,1);
  ink.addColorStop(0,'rgba(35,42,31,'+strength+')');
  ink.addColorStop(.47,'rgba(37,46,33,'+strength*.68+')');
  ink.addColorStop(1,'rgba(33,45,33,0)');c.fillStyle=ink;c.fillRect(-1,-1,2,2);c.restore();
 }
 dab(-2.2,by*.58,body*(1+.12*spread),by*(1+.35*spread),(isHare?.30:.26)*(1-.55*spread));
 const close=(1-spread)*(1-spread);
 if(close>.03){
  dab(-body*.55,.15,body*.23,.76,.44*close);
  dab(body*.62,.06,body*.20,.64,.41*close);
 }
 c.restore();
}
function coverPaws(c,w,e,isHare){
 const plate=w.plate,pw=plate&&(plate.naturalWidth||plate.width),ph=plate&&(plate.naturalHeight||plate.height);
 if(!pw||!ph||e.jump>3.6*e.k)return;
 const radius=(isHare?25:17)*e.k,blend=1-clamp(e.jump/(3.6*e.k),0,1);
 c.save();c.translate(e.x,e.y);c.rotate(e.aAngle);
 c.beginPath();
 if(isHare){
  // Grass in front stays fixed to the world: a hare walks behind the blades.
  const lattice=2.2;
  for(let n=Math.ceil((e.x-radius)/lattice);n*lattice<e.x+radius;n++){
   const x=n*lattice-e.x,rnd=(1+Math.sin(n*47.1+Math.cos(n*.63)))*.5;
   const h=(.75+2.15*rnd)*e.k*blend,lean=(rnd-.37)*2.4*e.k;
   c.moveTo(x-.52*e.k,1.9*e.k);c.quadraticCurveTo(x-.32*e.k,-h*.42,x+lean,-h);
   c.quadraticCurveTo(x+.30*e.k,-h*.28,x+.47*e.k,1.9*e.k);c.closePath();
  }
 }else{
  // A narrow, broken lip of registered bark hides the tips of the gripping claws.
  c.moveTo(-radius,2.1*e.k);c.lineTo(-radius,0);
  for(let i=-radius;i<=radius;i+=1.2){
   const ravine=(.32+.30*Math.sin((e.x+i)*1.72)+.15*Math.sin((e.x+i)*.87))*e.k;
   c.lineTo(i,-ravine*blend);
  }
  c.lineTo(radius,2.1*e.k);c.closePath();
 }
 c.clip();c.rotate(-e.aAngle);c.translate(-e.x,-e.y);
 const extent=radius+4,h=19*e.k;
 c.drawImage(plate,(e.x-extent)*pw/1600,(e.y-h)*ph/450,2*extent*pw/1600,2*h*ph/450,e.x-extent,e.y-h,2*extent,2*h);
 c.restore();
}
function create(o={}){
 const saved=o.saved?.version===1?o.saved:null;
 let rng=(saved?.rng??o.seed??15986)>>>0||1;
 const rand=()=>{rng^=rng<<13;rng^=rng>>>17;rng^=rng<<5;return (rng>>>0)/4294967296;};
 const range=(a,b)=>lerp(a,b,rand());
 let now=saved?.now||0,day=saved?.day||0,serial=saved?.serial||1,prev=saved?.season||'spring',geo=defaultShore;
 const totals={rabbits:0,squirrels:0,flowers:0,...saved?.totals};
 let plants=saved?.plants?.map(p=>({...p}))||[],initialized=!!saved?.gardensInitialized;
 const arrivals={rabbit:day+.82,squirrel:day+1.28,...saved?.arrivals};
 let offline=saved?clamp((Date.now()-(saved.storedTime||Date.now()))/1000,0,10800):0;
 function animal(kind,t,age,sex){
  return {id:serial++,kind,t,age,sex,coat:Math.floor(rand()*2),size:range(.94,1.06),direction:1,
   wait:range(4,9),from:t,to:t,elapsed:0,duration:0,phase:rand()*TAU,burst:0,alert:0,behavior:'browse',
   nextLitter:day+range(4,8),retire:range(46,74),awayUntil:0,nut:rand()<.69};
 }
 let animals=saved?.animals?.filter(a=>a&&(a.kind==='rabbit'||a.kind==='squirrel')&&Number.isFinite(a.t)).map(a=>({...a}))||[];
 if(!animals.length){
  animals=[animal('rabbit',.45,9,'f'),animal('squirrel',.63,13,'f')];
  for(const a of animals){a.findHome=true;a.size=1;a.wait=a.kind==='rabbit'?8.8:11.7;a.alert=0;a.behavior=a.kind==='rabbit'?'browse':'nibble';}
 }else if(saved.habitatVersion!==2){
  // All earlier residents retain identity, age and mates. Secondary residents revisit from cover.
  for(const kind of ['rabbit','squirrel']){
   const group=animals.filter(a=>a.kind===kind);
   group.forEach((a,n)=>{a.awayUntil=n?day+.72+n*.28:0;a.findHome=!n;a.duration=0;a.alert=0;a.wait=n?2:8;a.behavior='browse';});
  }
 }
 const visible=a=>(a.awayUntil||0)<=day;
 function route(a){return a.kind==='rabbit'?geo.rabbitPath:geo.branchPath;}
 function atX(path,x){
  const m=metric(path);
  for(let i=1;i<path.length;i++){
   const [ax]=path[i-1],[bx]=path[i];if((x-ax)*(x-bx)>0||Math.abs(bx-ax)<.001)continue;
   return (m.d[i-1]+(m.d[i]-m.d[i-1])*(x-ax)/(bx-ax))/m.len;
  }
  return .5;
 }
 function register(a){
  if(!a.findHome)return;
  a.t=atX(route(a),a.kind==='rabbit'?330:345);a.from=a.to=a.t;a.findHome=false;
 }
 function addVisitingMate(kind){
  const group=animals.filter(a=>a.kind===kind);
  if(!group.length||day<arrivals[kind]||group.some(a=>a.sex==='m'))return;
  const resident=group[0],t=resident.t>.5?.055:.94,age=kind==='rabbit'?8:12;
  const mate=animal(kind,t,age,'m');mate.visitor=true;mate.direction=t>.5?-1:1;
  mate.entered=now;mate.wait=.08;animals.push(mate);arrivals[kind]=day+10;
 }
function sprout(bed,u,v,age,k){return {id:serial++,bed,u,v,age,kind:k??Math.floor(rand()*4),height:range(9,21),flowerSize:range(.45,1.35),lean:range(-2.8,2.8),phase:rand()*TAU,seeded:false};}
function beds(){if(initialized)return;geo.beds.forEach((b,i)=>{for(let j=0;j<7;j++){let a=rand()*TAU,r=Math.sqrt(rand())*.88;plants.push(sprout(i,Math.cos(a)*r,Math.sin(a)*r,range(.25,3.55),(i+j)%4));}});initialized=true;}
function grow(delta,w){
 day+=delta;animals.forEach(a=>a.age+=delta);
 for(const kind of ['rabbit','squirrel']){
  addVisitingMate(kind);
  const group=animals.filter(a=>a.kind===kind),mature=kind==='rabbit'?7:11,cap=kind==='rabbit'?5:4;
  const adults=group.filter(a=>visible(a)&&a.age>=mature),mother=adults.find(a=>a.sex==='f'&&day>=a.nextLitter);
  const mate=mother&&adults.find(a=>a.sex==='m'&&Math.abs(a.t-mother.t)*metric(route(a)).len<62);
  if(w.season!=='winter'&&group.length<cap&&mate){
   const countFemale=group.filter(a=>a.sex==='f').length,baby=animal(kind,clamp(mother.t+(mother.direction>0?-.13:.13),.08,.92),0,countFemale>group.length/2?'m':'f');
   baby.awayUntil=day+.52;baby.entered=now+.3;animals.push(baby);
   mother.nextLitter=day+range(8,13);totals[kind==='rabbit'?'rabbits':'squirrels']++;
  }
  for(const a of group)if(a.age>a.retire&&adults.some(b=>b.id!==a.id&&b.sex===a.sex&&b.age<a.age))animals=animals.filter(b=>b.id!==a.id);
 }
 const d=delta;
if(w.season==='winter')return;const seeds=[];plants.forEach(p=>{p.age+=d*(w.season==='autumn'?.7:1);if(!p.seeded&&p.age>=3.7){p.seeded=true;if(plants.length+seeds.length<64){let u=p.u+range(-.32,.32),v=p.v+range(-.38,.38),r=Math.hypot(u,v);if(r>.95){u*=.95/r;v*=.95/r;}seeds.push(sprout(p.bed,u,v,0,p.kind));totals.flowers++;}}});plants=plants.filter(p=>p.age<5.3).concat(seeds);if(!plants.length){initialized=false;beds();}}
function chooseStep(a,w){
 const isHare=a.kind==='rabbit',path=route(a),length=metric(path).len;
 if(isHare&&!a.prepared&&a.burst===0){
  a.prepared=true;a.behavior='listen';a.wait=range(.48,.94);return;
 }
 a.prepared=false;
 if(!isHare&&!a.burst&&now>=(a.nextBurstAt||0)){a.burst=Math.floor(range(2,4));a.nextBurstAt=now+range(7.5,13);}
 const eligible=animals.find(b=>b!==a&&visible(b)&&b.kind===a.kind&&b.sex!==a.sex&&b.age>=(isHare?7:11)&&a.age>=(isHare?7:11)&&day>=(a.sex==='f'?a.nextLitter:b.nextLitter)-.5);
 const gap=eligible?(eligible.t-a.t)*length:0;
 if(eligible&&Math.abs(gap)>43)a.direction=Math.sign(gap);
 else if(a.t<.12)a.direction=1;
 else if(a.t>.88)a.direction=-1;
 else if(!a.burst&&rand()<.21)a.direction*=-1;
 let stride=a.alert>0?range(isHare?19:14,isHare?34:23):eligible&&Math.abs(gap)>58?range(12,19):range(isHare?4.8:4.5,isHare?13:12);
 if(eligible&&Math.abs(gap)<43&&Math.abs(gap)>28){a.wait=range(2.5,5);a.behavior='groom';return;}
 const close=animals.find(b=>b!==a&&visible(b)&&b.kind===a.kind&&(b.t-a.t)*a.direction>0&&(b.t-a.t)*length*a.direction<stride+26);
 if(close){if(eligible===close&&Math.abs(gap)>27){a.wait=2;return;}a.direction*=-1;}
 a.from=a.t;a.to=clamp(a.t+a.direction*stride/length,.035,.965);
 a.elapsed=0;a.duration=isHare?range(.40,.58):range(.33,.57);a.behavior='move';
}
function step(dt,w={}){
 if(!Number.isFinite(dt)||dt<=0)return;
 geo=layout(w);beds();animals.forEach(register);prev=w.season||'spring';
 let days=(Math.min(dt,10800)*clamp(w.growthRate??1,0,120)+offline)/75;offline=0;
 while(days>1e-7){const delta=Math.min(.34,days);grow(delta,w);days-=delta;}
 const f=Math.min(.2,dt);now+=f;
 for(const a of animals){
  if(!visible(a))continue;
  a.alert=Math.max(0,(a.alert||0)-f);
  if(a.duration){
   a.elapsed+=f;const u=clamp(a.elapsed/a.duration,0,1);
   const progress=a.kind==='rabbit'?ease(clamp((u-.12)/.81,0,1)):ease(u);
   a.t=lerp(a.from,a.to,progress);
   if(u===1){
    a.duration=0;a.t=a.to;
    const court=animals.some(b=>b!==a&&visible(b)&&b.kind===a.kind&&b.sex!==a.sex&&Math.abs(b.t-a.t)>.14&&day>(a.sex==='f'?a.nextLitter:b.nextLitter)-.5);
    a.wait=a.burst>0||court?range(.13,.38):range(4.4,11.5);
    a.burst=Math.max(0,a.burst-1);a.behavior=a.kind==='squirrel'?(rand()<.70?'nibble':'sniff'):(rand()<.21?'groom':'browse');
   }
  }else if((a.wait-=f)<=0)chooseStep(a,w);
 }
}
function place(a){
 const isHare=a.kind==='rabbit',path=route(a),p=along(path,a.t),u=a.duration?clamp(a.elapsed/a.duration,0,1):0;
 const flight=clamp((u-.20)/.61,0,1);
 const arch=isHare?4*flight*(1-flight):.15*Math.sin(Math.PI*u);
 const ageScale=.5+.5*ease(clamp(a.age/(isHare?7:11),0,1)),k=a.size*ageScale;
 const clearance=isHare?clamp(metric(path).len*Math.abs(a.to-a.from)*.17,1.4,5.1):1.3;
 const homeY=along(path,atX(path,isHare?330:345)).y;
 const lift=clamp((isHare?392:53)-homeY,-20,20);
 const angle=trackAngle(p.angle);
 return {x:p.x,y:p.y+lift,k,air:arch,jump:arch*k*clearance,fraction:u,aAngle:isHare?angle*.28:angle};
}
function draw(c,w={}){
 geo=layout(w);beds();animals.forEach(register);
 const layer=animals.filter(visible).map(a=>({a,...place(a)}));
 plants.forEach(p=>{const b=geo.beds[p.bed%geo.beds.length];if(b)layer.push({p,x:b[0]+p.u*b[2],y:b[1]+p.v*b[3]});});
 layer.sort((a,b)=>a.y-b.y);
 for(const e of layer){
  if(e.p){flower(c,e.x,e.y,e.p,w,now);continue;}
  const a=e.a,isHare=a.kind==='rabbit',path=route(a);
  c.save();
  if(a.entered!==undefined)c.globalAlpha*=clamp((now-a.entered)/1.35,0,1);
  footShadows(c,e,isHare);
  const flip=along(path,clamp(a.t+.002,0,1)).x<along(path,clamp(a.t-.002,0,1)).x?-1:1;
  c.save();c.translate(e.x,e.y-e.jump);
  const pitch=isHare&&e.air>0?Math.cos(Math.PI*e.fraction)*.07*a.direction*flip:0;
  c.rotate(e.aAngle+pitch);c.scale(flip*a.direction*e.k,e.k);
  const ok=paintAnimal(c,a,e,now);c.restore();if(ok)coverPaws(c,w,e,isHare);c.restore();
 }
}
function plant(x,y,w){if(w)geo=layout(w);beds();if(plants.length>=82)return false;let b,idx=-1,u,v,min=1;geo.beds.forEach((a,i)=>{let U=(x-a[0])/a[2],V=(y-a[1])/a[3],d=U*U+V*V;if(d<=min){min=d;b=a;idx=i;u=U;v=V;}});if(!b)return false;plants.push(sprout(idx,u,v,.16));totals.flowers++;return true;}
function tap(x,y,w){
 if(w)geo=layout(w);
 for(const a of [...animals].reverse()){
  if(!visible(a))continue;register(a);
  const e=place(a),hare=a.kind==='rabbit',dx=x-e.x,dy=y-e.y+e.jump,cs=Math.cos(e.aAngle),sn=Math.sin(e.aAngle);
  const localX=(dx*cs+dy*sn)/e.k*(a.direction||1),localY=(-dx*sn+dy*cs)/e.k;
  const over=(cx,cy,rx,ry)=>((localX-cx)/rx)**2+((localY-cy)/ry)**2<=1;
  const hit=hare?(over(-1,-13,29,16)||over(15,-31,12,21)||e.air>.1&&over(-3,-10,34,13)):
    (over(4,-9,16,12)||over(-14,-18,14,15)||e.air>.04&&over(-2,-10,25,14));
  if(!hit)continue;
  a.alert=2.4;a.wait=.32;a.burst=hare?2:3;a.behavior='listen';a.direction=x<e.x?1:-1;
  return hare?'草兔停下咀嚼，听了听草丛里的动静':'松鼠收紧前爪，贴着树枝跑向另一头';
 }
 return plant(x,y,w)?'种下一粒野花种子':false;
}
function save(){return {version:1,habitatVersion:2,arrivals:{...arrivals},rng,now,day,serial,storedTime:Date.now(),season:prev,gardensInitialized:initialized,totals:{...totals},animals:animals.map(a=>({...a})),plants:plants.map(p=>({...p}))};}
function summary(){return {rabbits:animals.filter(a=>a.kind==='rabbit').length,squirrels:animals.filter(a=>a.kind==='squirrel').length,visibleRabbits:animals.filter(a=>visible(a)&&a.kind==='rabbit').length,visibleSquirrels:animals.filter(a=>visible(a)&&a.kind==='squirrel').length,young:animals.filter(a=>a.age<(a.kind==='rabbit'?7:11)).length,flowers:plants.length,blooming:prev==='winter'?0:plants.filter(p=>p.age>=.68&&p.age<3.7).length,births:{rabbit:totals.rabbits,squirrel:totals.squirrels},newFlowers:totals.flowers,day};}
return {step,draw,tap,plant,save,summary};
} (globalThis.window||globalThis).PondShore={create,defaultShore};
})();
