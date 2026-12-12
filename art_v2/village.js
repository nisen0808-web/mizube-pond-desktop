(()=>{
'use strict';
const N=14,T=2*Math.PI,cl=(v,a,b)=>Math.max(a,Math.min(b,v)),mix=(a,b,t)=>a+(b-a)*t,sm=x=>(x=cl(x,0,1),x*x*(3-2*x));
const defaults={window:[1384,142,35,30],door:[1458,139,22,30],path:[[1275,177],[1356,180],[1430,183],[1515,184]],pots:[[1465,181],[1470,182],[1476,183]],scale:.76};
function geo(w){return {...defaults,...w.village};}
function point(path,t){let lens=[],all=0;for(let i=1;i<path.length;i++){let a=path[i-1],b=path[i],d=Math.hypot(b[0]-a[0],b[1]-a[1]);lens.push(d);all+=d;}let d=cl(t,0,1)*all;for(let i=0;i<lens.length;i++){if(d<=lens[i]||i===lens.length-1){let a=path[i],b=path[i+1];return {x:mix(a[0],b[0],d/(lens[i]||1)),y:mix(a[1],b[1],d/(lens[i]||1)),len:all};}d-=lens[i];}}
function near(path,x,y){let d=Infinity,t=0;for(let i=0;i<=100;i++){let p=point(path,i/100),n=Math.hypot(x-p.x,y-p.y);if(n<d){d=n;t=i/100;}}return {d,t};}
const inside=(x,y,r)=>r&&x>=r[0]&&x<=r[0]+r[2]&&y>=r[1]&&y<=r[1]+r[3];
function el(c,x,y,rx,ry,col,an=0){c.beginPath();c.fillStyle=col;c.ellipse(x,y,Math.max(.01,rx),Math.max(.01,ry),an,0,T);c.fill();}
function line(c,ps,col,w){c.beginPath();c.lineCap='round';c.lineJoin='round';c.strokeStyle=col;c.lineWidth=w;c.moveTo(ps[0],ps[1]);for(let i=2;i<ps.length;i+=2)c.lineTo(ps[i],ps[i+1]);c.stroke();}
const paths=new Map();function paint(c,s,f,e,w=.55){let p=paths.get(s);if(!p){p=new Path2D(s);paths.set(s,p);}if(f){c.fillStyle=f;c.fill(p);}if(e){c.strokeStyle=e;c.lineWidth=w;c.lineCap='round';c.lineJoin='round';c.stroke(p);}}
function action(w,cover){if(w.season==='winter'&&(w.snow===true||w.snowDepth>.02||['auto','snow','blizzard','storm','rain'].includes(w.weather)||cover>.1))return 'shovel';if(w.season!=='winter'&&['rain','storm'].includes(w.weather))return 'umbrella';return ({autumn:'rake',summer:'water',winter:'sweep'})[w.season]||'tend';}
/* These figures were painted with the environment. Feet, not image bounds,
   determine placement; every pose has an independent foot and standing-height scale. */
const residentCels={
 walk:[.46,.985,1],water:[.23,.985,.986],'shovel-low':[.315,.945,.80],
 'shovel-high':[.27,.985,1.002],read:[.786,.987,.73],wave:[.78,.987,.73],
 umbrella:[.470,.972,1.12],rake:[.247,.958,.91],stride:[.518,.987,1.00],
 greet:[.366,.968,1],laundry:[.262,.977,.95],tea:[.455,.979,.94]
};
const residentImages=new Map();
function celFor(key){
 if(!residentCels[key])return null;
 if(residentImages.has(key))return residentImages.get(key);
 const frame={im:null,pending:true},asset='people-'+key;
 residentImages.set(key,frame);
 if(typeof Image==='function'){
  const im=new Image();
  im.onload=()=>{frame.im=im;frame.pending=false;};
  im.onerror=()=>{frame.pending=false;};
  im.src=globalThis.POND_SPRITES?.[asset]||'sprites/'+asset+'.png';
 }else{frame.pending=false;}
 return frame;
}
if(typeof Image==='function')Object.keys(residentCels).forEach(celFor);
function drawCel(c,key,clock,nominal,angle=0,bob=0,flip=false){
 const frame=celFor(key),im=frame?.im;if(!im)return !!frame?.pending;
 const [anchorX,anchorY,relativeHeight]=residentCels[key],factor=nominal*relativeHeight/im.naturalHeight;
 const fw=im.naturalWidth,fh=im.naturalHeight;
 c.save();c.translate(0,bob);c.rotate(angle);c.scale(flip?-factor:factor,factor);
 c.translate(-fw*anchorX,-fh*anchorY);
 if(key==='wave'){
  // This hand sits outside the portrait. Keep the sleeve at a fixed wrist
  // joint and pivot the raised palm, as in two-layer limited cel animation.
  const sx=fw*.477,sy=fh*.055,sw=fw*.278,sh=fh*.214,px=fw*.542,py=fh*.265;
  c.save();c.beginPath();c.rect(-1,-1,fw+2,fh+2);c.rect(sx,sy,sw,sh);c.clip('evenodd');c.drawImage(im,0,0);c.restore();
  c.save();c.translate(px,py);c.rotate(.064*Math.sin(clock*8.7));c.drawImage(im,sx,sy,sw,sh,sx-px,sy-py,sw,sh);c.restore();
 }else{c.drawImage(im,0,0);}
 c.restore();return true;
}
function celPerson(c,mode,phase,walk,wave,indoors,clock,weather){
 const breath=Math.sin(clock*1.60),beat=Math.sin(walk),waking=mode==='walk';
 let key,angle=.003*breath,bob=.033*breath,nominal=30.2;
 if(indoors){
  if(wave){key='wave';}
  else if(mode==='read'){key='read';}
  else if(mode==='laundry'&&residentCels.laundry){key='laundry';}
  else if(mode==='walk'||mode==='tend'){key='tea';bob=waking?-.12*Math.abs(beat):.04*breath;}
  else{return false;}
 }else if(wave){key='greet';angle=-.012+.009*Math.cos(clock*4.3);}
 else if(mode==='shovel'){
  key=phase<.53||phase>.95?'shovel-low':'shovel-high';
  angle=key==='shovel-low'?.016*Math.sin(phase*T):-.017*Math.sin((phase-.53)*6.5);
 }else if(mode==='water'||mode==='tend'){key='water';angle=.009+.017*Math.sin(phase*T);}
 else if((mode==='rake'||mode==='sweep')&&residentCels.rake){key='rake';angle=.018*Math.sin(phase*T);}
 else if((mode==='umbrella'||waking&&['rain','storm'].includes(weather))&&residentCels.umbrella){key='umbrella';}
 else if(waking||mode==='idle'||wave){
  key=Math.cos(walk)<0?'stride':'walk';
  angle=.010*beat;bob=waking?-.18*Math.abs(beat):.041*breath;
 }else{return false;}
 if(!indoors&&wave){angle-=.015*Math.sin(clock*3.1);}
 return drawCel(c,key,clock,nominal,angle,bob);
}

function newState(o={}){const s=o.saved?.version===1?o.saved:null;let r=s?.rng??o.seed??838774;r=r>>>0||1;
const rnd=()=>{r^=r<<13;r^=r>>>17;r^=r<<5;return (r>>>0)/4294967296;};
const st={clock:0,t:.46,goal:.46,mode:'idle',intent:'tend',phase:0,cycles:0,direction:1,cell:6,stride:0,roomWave:0,wave:0,key:'',indoors:'read',shovelCycles:0,clearedSnow:0,wateringCycles:0,rakeCycles:0,held:0,...s?.state};
let snow=Array.isArray(s?.snow)?s.snow.slice():Array(N).fill(0), piles=Array.isArray(s?.piles)?s.piles.slice():Array(N).fill(0), particles=[],w={},g=geo(w);
function pileSpot(i){let p=point(g.path,(i+.5)/N),k=g.scale;return g.pile&&Math.hypot(g.pile[0]-p.x,g.pile[1]-p.y)<47*k?{x:g.pile[0],y:g.pile[1]}:{x:p.x+8*k,y:p.y-4*k};}
function job(name,x){if(!Number.isFinite(x)){if(name==='shovel'){let best=-1;for(let i=0;i<N;i++){let score=snow[i]-.4*Math.abs((i+.5)/N-st.t)+rnd()*.035;if(score>best){best=score;x=(i+.5)/N;}}}else if((name==='water'||name==='tend')&&g.pots?.length){let p=g.pots[Math.floor(rnd()*g.pots.length)];x=near(g.path,p[0]-9*g.scale,p[1]).t;}else x=cl(st.t+(rnd()<.5?-1:1)*(.14+rnd()*.27),.04,.96);}
st.goal=cl(x,.025,.975);st.intent=name;st.cell=cl(Math.floor(st.goal*N),0,N-1);st.phase=0;st.cycles=0;st.held=0;st.mode=Math.abs(st.goal-st.t)*point(g.path,.5).len>2*g.scale?'walk':name;st.direction=st.mode==='walk'?(st.goal>st.t?1:-1):1;}
function tick(dt){st.clock+=dt;st.roomWave=Math.max(0,st.roomWave-dt);st.wave=Math.max(0,st.wave-dt);
const falling=w.season==='winter'&&(['rain','storm','snow','blizzard','auto'].includes(w.weather)||w.snow===true||w.snowDepth>.02),name=action(w,Math.max(...snow)),key=w.season+name;
if(st.key!==key){if(falling&&Math.max(...snow)<.12)snow.fill(.86);st.key=key;job(name);}
snow=snow.map(x=>cl(x+dt*(falling?.0014:w.season==='winter'?-.002:-.09),0,1));piles=piles.map(x=>Math.max(0,x-dt*(w.season==='winter'?.0005:.09)));
if(st.wave<=0){if(st.mode==='walk'){const d=dt*6*g.scale/(point(g.path,st.t).len||1),diff=st.goal-st.t;st.stride+=dt*5;if(Math.abs(diff)<=d){st.t=st.goal;st.mode=st.intent;st.direction=1;}else st.t+=Math.sign(diff)*d;}
else{let period=st.mode==='shovel'?2.8:2.3,old=st.phase,p=old+dt/period;st.phase=p;
if(st.mode==='shovel'){const prog=t=>sm((t-.15)/.3),amt=Math.min(snow[st.cell],.31*Math.max(0,prog(p)-prog(old)));snow[st.cell]-=amt;st.held+=amt;st.clearedSnow+=amt;
if(old<.72&&p>=.72&&st.held>0){let here=point(g.path,st.t),land=pileSpot(st.cell),k=g.scale;for(let j=0;j<8;j++)particles.push({x:here.x+15*k,y:here.y-13*k,tx:land.x+(rnd()-.5)*3.5*k,ty:land.y,age:0,life:.37+rnd()*.22,arc:(3+rnd()*5)*k,size:(.5+rnd())*k,load:st.held/8,cell:st.cell});st.held=0;}}
if(st.mode==='water'&&Math.floor(p*10)!==Math.floor(old*10)){let h=point(g.path,st.t),k=g.scale;particles.push({x:h.x+15*k,y:h.y-12*k,tx:h.x+(17+rnd()*2)*k,ty:h.y,age:0,life:.38,arc:k,size:.48*k});}
if(p>=1){st.phase=p-1;st.cycles++;if(st.mode==='shovel')st.shovelCycles++;if(st.mode==='rake')st.rakeCycles++;if(st.mode==='water')st.wateringCycles++;if(st.cycles>=(st.mode==='shovel'?3:2))job(name);}}}
for(let f of particles){f.age+=dt;if(f.age>=f.life&&f.load)piles[f.cell]=Math.min(2.8,piles[f.cell]+f.load);}particles=particles.filter(f=>f.age<f.life);}
function step(dt,world={}){if(!Number.isFinite(dt)||dt<=0)return;w=world;g=geo(w);let n=Math.min(dt,90);while(n>.00001){let d=Math.min(n,.1);tick(d);n-=d;}}

function fabric(c,a,b,wa,wb,color,shadow,hem){
 const dx=b[0]-a[0],dy=b[1]-a[1],d=Math.hypot(dx,dy)||1,nx=-dy/d,ny=dx/d;
 const at=(p,w)=>[p[0]+nx*w,p[1]+ny*w],p=at(a,wa),q=at(b,wb),r=at(b,-wb),s=at(a,-wa);
 c.beginPath();c.moveTo(...p);
 c.bezierCurveTo(p[0]+dx*.38+nx*.24,p[1]+dy*.38+ny*.24,q[0]-dx*.21,q[1]-dy*.21,...q);
 c.quadraticCurveTo(b[0]+dx/d*.25,b[1]+dy/d*.25,...r);
 c.bezierCurveTo(r[0]-dx*.31-nx*.23,r[1]-dy*.31-ny*.23,s[0]+dx*.17,s[1]+dy*.17,...s);
 c.quadraticCurveTo(a[0]-dx/d*.5,a[1]-dy/d*.5,...p);
 c.fillStyle=color;c.fill();
 c.beginPath();c.moveTo(...p);c.quadraticCurveTo(mix(a[0],b[0],.6)+nx*(wa+.18),mix(a[1],b[1],.6)+ny*(wa+.18),...q);
 c.lineTo(b[0]+nx*wb*.44,b[1]+ny*wb*.44);c.lineTo(a[0]+nx*wa*.32,a[1]+ny*wa*.32);c.closePath();c.fillStyle=shadow;c.fill();
 if(hem)line(c,[...q,...r],hem,.29);
}
function foldedArm(c,shoulder,hand,dir,coat,shade,glove){
 const dx=hand[0]-shoulder[0],dy=hand[1]-shoulder[1],d=Math.hypot(dx,dy)||1;
 const bend=Math.sqrt(Math.max(.06,Math.pow(4.3,2)-Math.pow(Math.min(d,8.56)*.5,2)));
 const elbow=[(shoulder[0]+hand[0])*.5-dy/d*bend*dir,(shoulder[1]+hand[1])*.5+dx/d*bend*dir],
       cuff=[mix(elbow[0],hand[0],.82),mix(elbow[1],hand[1],.82)];
 fabric(c,shoulder,elbow,1.6,1.15,coat,shade);fabric(c,elbow,cuff,1.33,.85,coat,shade,'#a7aaa1');
 fabric(c,cuff,hand,.57,.56,glove,glove);
 c.save();c.translate(hand[0],hand[1]);c.rotate(Math.atan2(dy,dx)+.15);
 paint(c,'M-.85-.48Q-.31-.78.22-.43L.94-.27Q1.21-.04.86.23L.29.46L-.33.51L-.72.24Z',glove,'#8e8274',.17);
 c.restore();
}
function trousers(c,hip,knee,shoe,back,winter){
 const main=back?'#4f5b5b':winter?'#59676e':'#647476',shadow=back?'#424d50':'#4d5a61';
 fabric(c,hip,knee,1.84,1.42,main,shadow);fabric(c,knee,[shoe[0],shoe[1]-1.45],1.48,1.00,main,shadow,'#798483');
 line(c,[knee[0]-.91,knee[1]-.33,knee[0]-.16,knee[1]+.30,knee[0]+.57,knee[1]+.42],back?'#586368':'#89908a',.25);
 c.save();c.translate(...shoe);
 paint(c,'M-1.29-3.24L.86-3.08L1.18-1.35Q1.8-.91 2.65-.75Q3.21-.57 3.21-.13L2.88.14Q1.27.30.38.12L-1.4.02Z',back?'#434c4c':'#526061','#414846',.27);
 paint(c,'M-1.4-.27Q-.13.02.87-.04L3.17-.24L3.1.12Q2.16.52.65.35L-1.36.18Z','#8b8774');
 line(c,[1.23,-1.07,1.87,-.83,2.57,-.79],'#989886',.22);c.restore();
}
function head(c,x,y,tilt,indoor,winter,blink){
 c.save();c.translate(x,y);c.rotate(tilt);
 const skin=indoor?'#e1b49a':'#d5ac88',hair=indoor?'#4b4850':'#53504b';
 paint(c,'M-.97-2.23L.66-2.11L.88-.12L-.06.59L-1.34-.03Z',skin,'#8c7667',.19);
 paint(c,'M-1.71-4.02Q-1.44-5.47-.24-5.55Q1.11-5.71 1.72-4.73L1.94-3.96L2.01-3.47L2.46-2.83Q2.49-2.59 2.04-2.55L1.93-2.25L1.99-2.03L1.77-1.90Q1.73-1.46 1.39-1.27Q.57-1.08-.2-1.61Q-1-1.9-1.38-2.73Z',skin,'#887568',.25);
 paint(c,'M-1.54-3.91Q-.89-3.11-.42-3.14L.11-2.43Q.55-1.83 1.44-1.55L1.36-1.26Q.17-1.14-.55-1.92L-1.32-2.74Z','#c3977f');
 paint(c,'M.52-3.89Q1.09-4.06 1.64-3.8',null,'#77685e',.22);
 if(!blink){paint(c,'M.83-3.47Q1.2-3.69 1.64-3.50Q1.32-3.46 1.04-3.26Z','#655950');el(c,1.37,-3.46,.13,.16,'#454342');}
 else line(c,[.91,-3.4,1.29,-3.34,1.58,-3.39],'#78675b',.2);
 line(c,[1.58,-2.15,1.96,-2.13],'#ae8271',.16);
 if(indoor){
  paint(c,'M-1.48-2.53Q-2.35-2.97-2.47-4.23Q-2.49-5.96-.85-6.46Q.9-7.03 1.92-5.53Q2.27-4.99 2.11-4.48Q1.15-4.52.51-5.24Q.17-4.46-.58-3.88L-.84-2.80Z',hair,'#45434b',.23);
  paint(c,'M-1.97-4.81Q-2.74-5.21-3.13-4.57Q-3.74-3.71-3.1-2.84Q-2.71-2.27-1.92-2.95Q-1.59-3.64-1.97-4.81Z','#4f4b51','#47454c',.24);
  paint(c,'M-2.24-5.28Q-.84-6.59.48-6.1M-2.96-4.52Q-3.5-3.77-2.92-3.26',null,'#75696a',.24);
  paint(c,'M-.76-4.57Q-1.03-3.6-.57-2.67',null,'#5c5156',.26);
 }else if(winter){
  paint(c,'M-2.04-3.13Q-2.34-4.54-1.96-5.67Q-1.37-7.05-.26-7.04Q1.29-7.24 1.88-6.01L2.11-4.67L1.61-4.52Q.05-4.55-1.49-3.48Z','#94796b','#725f59',.28);
  paint(c,'M-2.15-4.12Q-.19-5.38 2.03-5L2.16-4.41Q.15-4.42-1.86-3.4Z','#ba9b7d');
  paint(c,'M-1.57-4.85Q-1.7-5.71-.96-6.54M-.64-5.18Q-.49-6.31.17-6.77',null,'#b29781',.23);
 }else{
  paint(c,'M-1.98-3Q-2.82-4.91-1.39-6.14Q.46-6.93 1.64-5.21Q.65-5.38-.19-4.4L-1.08-3.18Z',hair);
  paint(c,'M-2.17-5.27Q-1.96-6.91-.72-7.17Q.42-7.51 1.23-6.67L1.94-5.77Q2.83-5.58 4.18-5.24Q4.56-5.11 4.47-4.93Q2.08-4.58-1.97-4.64L-3.02-4.88Z','#b7a483','#796f59',.29);
  paint(c,'M-2.14-5.46Q-.27-5.2 1.99-5.77L2.15-5.48Q.33-4.97-2.15-5.13Z','#857e68');
  line(c,[-1.28,-6.41,-.91,-6.72,-.36,-6.87],'#d3c1a0',.23);
 }
 if(!indoor&&!winter)paint(c,'M-1.6-4.34Q-2.4-4.22-2.39-2.97L-2.1-2.1L-1.42-2.34Z','#898d7f');
 c.restore();
}
function person(c,mode,phase,walk,wave,indoors){
 if(celPerson(c,mode,phase,walk,wave,indoors,st.clock,w.season==='winter'?'snow':w.weather))return;
 const winter=w.season==='winter',q=phase*T,beat=Math.sin(walk),cos=Math.cos(walk),
  scoop=mode==='shovel'?sm((phase-.10)/.25)*(1-sm((phase-.47)/.23)):0,
  lift=mode==='shovel'?sm((phase-.44)/.25)*(1-sm((phase-.78)/.20)):0,
  sit=mode==='read'?1:0,reaching=mode==='laundry'?.5+.5*Math.sin(q):0,
  digging=mode==='rake'||mode==='sweep'?.5+.5*Math.cos(q):0,
  walking=mode==='walk',stride=walking?2.85:0;
 const lean=wave?.04:mode==='shovel'?scoop*.58-lift*.12+.065:mode==='tend'?.14+Math.sin(q)*.1:mode==='rake'||mode==='sweep'?.085+digging*.18:mode==='water'?.16:mode==='read'?.16:.01;
 const hip=[-.1+.32*scoop,-13.8+sit*4.9+scoop*2.25+digging*.66+(walking?.22*Math.cos(walk*2):0)];
 const backFoot=[-2.55-stride*beat-scoop*(1.38),-.18-(walking?Math.max(0,-cos)*1.25:0)],
  frontFoot=[1.78+stride*beat+sit*3.21+scoop*.73,-.12-(walking?Math.max(0,cos)*1.25:0)];
 const backKnee=[-1.2-(stride*beat)*.46+scoop*.22+sit*3.5,-6.85+sit*.15+digging*.46],
  frontKnee=[1.4+stride*beat*.44+scoop*2.0+sit*5.0,-7+sit*.1+walking*Math.max(0,cos)*.6];
 const shirt=indoors?'#b28378':winter?'#516a7e':'#72877f',shade=indoors?'#82696a':winter?'#45596b':'#5c716e',
   lamp=indoors?'#d3a48a':winter?'#8596a0':'#a0ad95',glove=winter&&!indoors?'#a08e78':'#d7ac90',
   shoulder=[hip[0]+Math.sin(lean)*7.1,hip[1]-Math.cos(lean)*7.1];
 const blade=[16.0-6.3*scoop+2.3*lift,-.55-14.1*lift],shaft=[.5-3.5*scoop,-17.1+7.6*scoop-2.2*lift],
  palmOnShaft=f=>[mix(shaft[0],blade[0],f),mix(shaft[1],blade[1],f)];
 let nearHand=[-.3-stride*beat*.58,hip[1]-.7],farHand=[1.9+stride*beat*.61,hip[1]-1.0];
 if(mode==='shovel'){nearHand=palmOnShaft(.18);farHand=palmOnShaft(.51);}
 if(mode==='rake'||mode==='sweep'){nearHand=[2.0+digging*2.8,-16.7];farHand=[7.25+3.1*digging,-10.6];}
 if(mode==='water'){nearHand=[5.2,-12.9];farHand=[7.3,-11.5];}
 if(mode==='tend'){nearHand=[4.1+1.4*Math.cos(q),-11.2];farHand=[5.5,-10.5];}
 if(mode==='read'){nearHand=[5.72,-11.44];farHand=[7.24,-12.45];}
 if(mode==='laundry'){nearHand=[4.5,-19.1-2*reaching];farHand=[9.1,-19.7-.7*reaching];}
 if(mode==='umbrella'){nearHand=[4.5,-16.0];}
 if(wave)nearHand=[3.12+1.12*Math.sin(st.clock*9),shoulder[1]-6.2+.4*Math.cos(st.clock*9)];
 trousers(c,[hip[0]-.75,hip[1]-.25],backKnee,backFoot,true,winter);
 trousers(c,[hip[0]+1.04,hip[1]],frontKnee,frontFoot,false,winter);
 foldedArm(c,[shoulder[0]+1.27,shoulder[1]+.28],farHand,1,shade,'#4d6062',glove);
 c.save();c.translate(...hip);c.rotate(lean);
 paint(c,'M-2.92-6.17Q-2.78-7.67-1.1-8.46L-.34-8.66Q.29-7.93 1.53-7.98L2.48-7.23Q3.12-6.5 2.94-5.57L2.78-2.73L3.32 1.19L2.82 2.21Q-.23 2.86-3.68 2.03L-3.23-.98Z',shirt,'#53615f',.34);
 paint(c,'M-2.9-6.32Q-2.21-6.01-1.73-4.86L-1.2-1.58L.4 1.97Q-2.42 2.45-3.6 1.81L-3.08-1.33Z',shade);
 paint(c,'M-2.12-7.0L-.8-8.1L.04-7.72L.64-6.92L-.42-6.44Z',lamp);
 paint(c,'M.16-7.60L1.38-8.03L2.25-7.31L1.21-6.64Z','#cfbd9f');
 paint(c,'M.64-6.75L.87-5.16L1.09-2.18',null,shade,.31);
 if(indoors){
  paint(c,'M-1.20-6.75L-.73-6.72L-.3-4.19L1.85-4.15L2.36-6.75L2.71-6.55L2.54-3.22L3.42.33L3.70 2.23Q.95 3.19-2.31 2.83L-3.01 2.29L-1.94-.89L-1.15-3.78Z','#b6a68f','#8d8071',.25);
  paint(c,'M-.66-1.31L1.44-1.26L1.56-.18Q.67.37-.52-.06Z','#a89b88');
  line(c,[-1.6,1.65,.05,1.92,2.7,1.67],'#c9bdab',.27);
 }else{
  paint(c,'M.88-5.48L2.5-5.42L2.35-4.26L1.09-4.18Z',shade);
  paint(c,'M1.02-5.48L2.54-5.46L2.54-5.13L1.09-5.12Z',lamp);
  paint(c,'M-2.56-.24Q-1.32.52.36.61M1.18 1.04L2.46.6',null,shade,.33);
  line(c,[-2.61,1.62,-1.12,1.85,.38,1.76],lamp,.23);
  if(winter){
   paint(c,'M-1.67-8.45Q.46-7.61 1.97-8.05L2.12-7.08Q1.35-6.38.42-6.43L.25-4.09L-.52-3.52L-1.17-4.00L-.70-6.69L-1.67-7.19Z','#a6766d','#806765',.25);
   line(c,[-.61,-5.63,.19,-5.34],'#cf9d88',.24);
  }
 }
 c.restore();
 const headx=shoulder[0]+.1,heady=shoulder[1]-.8+(wave?-.23:0);
 head(c,headx,heady,lean*.44+(mode==='read'?.14:0),indoors,winter,st.clock%4.87<.15);
 if(!wave){
  if(mode==='shovel'){
   line(c,[...shaft,...blade],'#655e55',1.13);line(c,[shaft[0]-.15,shaft[1]-.1,blade[0]-.12,blade[1]-.1],'#b09b78',.63);
   c.save();c.translate(...shaft);c.rotate(Math.atan2(blade[1]-shaft[1],blade[0]-shaft[0]));
   paint(c,'M.13-.58L-1.74-1.65Q-2.12-1.93-2.35-1.43L-2.35 1.40Q-2.17 1.83-1.78 1.58L.13.53Z',null,'#697375',.58);c.restore();
   c.save();c.translate(...blade);c.rotate(Math.atan2(blade[1]-shaft[1],blade[0]-shaft[0]));
   paint(c,'M-1.38-.60Q-.2-.97.51-2.14L3.52-2.82L4.29-2.31L4.56 2.25Q2.58 2.91.75 2.56L-.39 1.09L-1.35.69Z','#9babae','#63767a',.37);
   paint(c,'M-.57-.11L3.73-1.77L4.05-1.35L1.12.61Z','#c9cdbe');
   line(c,[4.27,-2.13,4.45,1.79,3.28,2.03],'#d8ddd5',.32);
   if(st.held>.03)paint(c,'M-.48-.19Q-.12-1.69.69-1.44Q1.24-3.04 2.72-2.66Q3.73-3.32 4.05-2.11L4.14-.89L1.28.28Z','#e9e9dd','#c0cacc',.27);
   c.restore();
  }else if(mode==='rake'||mode==='sweep'){
   const end=[13.35+5.6*digging,.15];
   line(c,[-.22+digging,-19.25,...end],'#7c715e',1.01);line(c,[.05+digging,-19.05,end[0]-.16,end[1]-.2],'#b1a080',.35);
   if(mode==='rake'){line(c,[end[0]-2.21,-.3,end[0]+2.7,.22],'#81775f',.75);for(let a=-2;a<3;a++)line(c,[end[0]+a,-.06,end[0]+a-.57,1.37],'#706e5b',.40);}
   else {c.save();c.translate(...end);paint(c,'M-3.1-3.75L-1.51-4.68L1.8-.72L2.7 1.0L1.12.83L.86 1.41L-.12 1L-.65 1.42L-1.11.75L-2.20 1.09Z','#ac9871','#84765f',.27);line(c,[-2.31,-3.20,-1.12,-3.92],'#8b7065',.6);c.restore();}
  }else if(mode==='water'){
   c.save();c.translate(8.0,-10.65);c.rotate(.26+.10*Math.sin(q));paint(c,'M-2.65-1.84Q-.1-2.47 2.63-1.79L3.01 1.77Q1.06 3.07-2.7 2.38Z','#82968b','#556f69',.37);
   paint(c,'M2.65.16L7.28-3.11L7.68-2.62L3.09 1.64Z','#97a99b','#677e72',.32);
   paint(c,'M-2.18-1.68Q-2.65-4.22-.12-4.05Q1.36-4.02 1.65-2.02',null,'#607d73',.67);
   line(c,[-1.14,-1.49,.82,-1.62,1.88,-1.45],'#c3ccaf',.31);c.restore();
  }else if(mode==='read'){
   c.save();c.translate(6.3,-12.05);c.rotate(-.14);paint(c,'M-3.44-.99Q-1.72-1.48.07-.05Q1.8-1.55 3.75-1.51L3.23 1.34Q1.53 1.49-.25 2.23Q-2.24 1.18-3.62.91Z','#d7c9ab','#786f69',.38);
   paint(c,'M-.20 1.96Q-.14.39-.16.01M.40 1.19L2.76.26M.47.81L2.72-.12',null,'#928677',.2);
   const turn=Math.max(0,Math.sin(st.clock*.83))**13;if(turn>.02)paint(c,'M-.16 1.95Q-.6.29-2.36-1.65L-.56-1.86Q.22-.24-.16 1.95Z','#ebdfc2','#b6aa95',.22);c.restore();
  }else if(mode==='laundry'){
   c.save();c.translate(6.75,-19.63-1.25*reaching);
   paint(c,'M-2.6-.62Q.6-.34 3.24-1.13L4.20 4.75Q1.20 5.41-1.81 5.02Z','#d6cfb7','#a29b8b',.35);
   paint(c,'M-.48-.38L.23 4.74M2.1-.47L2.74 4.85',null,'#b4b3a3',.3);line(c,[-1.57,3.92,1.16,4.05,3.71,3.55],'#91a6a1',.48);c.restore();
  }
 }
 foldedArm(c,[shoulder[0]-.82,shoulder[1]+.35],nearHand,wave?-1:1,shirt,shade,glove);
 if(!indoors&&w.season!=='winter'&&['rain','storm'].includes(w.weather)){
   const tilt=walking?.045*Math.cos(walk):.015;
   c.save();c.translate(4.55,-15.66);c.rotate(tilt);
   paint(c,'M.04-17.5L.04 1.44Q.19 3.41-1.06 3.03Q-1.59 2.85-1.54 2.13',null,'#67696a',.51);
   c.translate(0,-15.93);
   paint(c,'M-11.0 1.98Q-8.65-5.16-.12-6.05Q8.16-6.23 12.54 1.12Q9.44.41 7.86 1.71Q5.55.35 3.35 1.77Q.65.52-1.52 2.06Q-3.79.69-5.65 2.13Q-8.1.83-11.0 1.98Z','#ad7071','#795e65',.44);
   paint(c,'M-.07-5.88Q-4.02-3.55-5.76 1.91Q-3.96.86-1.51 1.91Q-1.89-2.41-.07-5.88Z','#bc8180');
   paint(c,'M.37-5.83Q5.34-3.24 7.86 1.48M-.16-5.79Q-3.96-3.32-5.71 1.89',null,'#cb9289',.35);
   line(c,[.01,-6.63,.09,-5.96],'#6b6664',.52);c.restore();
 }
}


function draw(c,world=w){w=world;g=geo(w);const [x,y,width,height]=g.window,k=g.scale;c.save();c.beginPath();c.rect(x,y,width,height);c.clip();
const night=w.night===true||Number.isFinite(w.daylight)&&w.daylight<.27||w.timeOfDay==='night';
const gr=c.createRadialGradient(x+width*.50,y+height*.57,.5,x+width*.48,y+height*.53,width*.78);
gr.addColorStop(0,night?'rgba(177,142,101,.71)':'rgba(89,78,66,.59)');gr.addColorStop(.66,night?'rgba(128,108,88,.36)':'rgba(95,86,73,.32)');gr.addColorStop(1,'rgba(68,73,65,0)');
c.fillStyle=gr;c.fillRect(x,y,width,height);
c.save();c.globalAlpha=.51;c.translate(x,y);c.scale(width,height);
c.fillStyle='#665f55';c.fillRect(.04,.04,.017,.70);c.fillRect(.056,.30,.25,.015);
c.fillStyle='#aa987e';c.fillRect(.07,.12,.04,.17);c.fillStyle='#8b8577';c.fillRect(.12,.16,.038,.135);c.fillStyle='#806d61';c.fillRect(.18,.13,.067,.17);
c.fillStyle='#544f4b';c.fillRect(.68,.645,.31,.024);c.fillStyle='#897b68';c.fillRect(.72,.669,.022,.185);
el(c,.91,.62,.04,.034,'#a39f86');el(c,.94,.626,.024,.028,'#b6ab8f');
const lampPoint=.775;line(c,[lampPoint,.005,lampPoint,.199],'#736c60',.011);
c.fillStyle='#aa9a7b';c.beginPath();c.moveTo(lampPoint-.056,.23);c.quadraticCurveTo(lampPoint-.024,.17,lampPoint,.178);c.quadraticCurveTo(lampPoint+.035,.18,lampPoint+.064,.23);c.closePath();c.fill();
el(c,lampPoint,.23,.056,.011,night?'#f3d698':'#c2b49c');
c.restore();
const clock=st.clock,stage=clock%59;st.indoors=stage<17||stage>50?'read':stage<24||stage>43?'walk':stage<34?'laundry':'tend';
const atTable=st.indoors==='read',roomPhase=sm((stage-17)/7)-sm((stage-43)/7);
const nearWin=stage<17||stage>=50?.52:mix(.52,.76,roomPhase);
// The chair is fixed and sits back from the track-side window.
const visualX=atTable||st.roomWave>0?.55:nearWin;
c.save();c.translate(x+width*visualX,y+height*1.025);c.scale((stage>43&&stage<50&&st.roomWave<=0?-1:1)*height/30,height/30);
person(c,st.indoors,(clock*.36)%1,clock*5.2,st.roomWave>0,true);c.restore();
const glass=c.createLinearGradient(x,y,x+width*.92,y+height);
glass.addColorStop(0,'rgba(216,196,152,.054)');glass.addColorStop(.53,'rgba(160,168,144,.01)');glass.addColorStop(1,'rgba(183,161,126,.043)');
c.fillStyle=glass;c.fillRect(x,y,width,height);
if(g.frame!==false&&w.plate){
 // Restore the exact placement of the original shoji rails over
 // the resident. The rail color and amber highlights come from the season plate.
 const pw=w.plate.naturalWidth||w.plate.width,ph=w.plate.naturalHeight||w.plate.height;
 if(pw&&ph){
  function restoreGlassFrame(rx,ry,rw,rh){c.drawImage(w.plate,rx*pw/1600,ry*ph/450,rw*pw/1600,rh*ph/450,rx,ry,rw,rh);}
  restoreGlassFrame(x+width*.465,y,width*.068,height);
  restoreGlassFrame(x,y+height*.66,width,height*.053);
 }
}c.restore();


const snowVisible=Math.max(...snow)>.016;
if(snowVisible){
 const n=N*7,top=[],bottom=[],cap=[],widen=[];
 function ribbon(a,b,color){
  if(!a.length)return;c.beginPath();c.moveTo(a[0].x,a[0].y);
  for(let j=1;j<a.length;j++)c.lineTo(a[j].x,a[j].y);
  for(let j=b.length-1;j>=0;j--)c.lineTo(b[j].x,b[j].y);
  c.closePath();c.fillStyle=color;c.fill();
 }
 const flush=()=>{ribbon(top,bottom,'rgba(151,166,172,.69)');ribbon(top,widen,'rgba(217,221,215,.90)');ribbon(top,cap,'rgba(240,237,223,.76)');top.length=bottom.length=cap.length=widen.length=0;};
 for(let j=0;j<=n;j++){
  const pos=j/n,i=cl(pos*N-.5,0,N-1),lo=Math.floor(i),v=mix(snow[lo],snow[Math.min(N-1,lo+1)],i-lo),head=Math.sin(pos*Math.PI);
  if(v<.031){flush();continue;}
  const p=point(g.path,pos),edge=Math.min(1,head*14),curve=(.33+3.14*v)*k*edge,
   y=p.y+k*(1.03+.68*Math.sin(j*.14)+.25*Math.sin(j*.87)),jitter=.33*Math.sin(j*1.14)+.21*Math.cos(j*.41);
  top.push({x:p.x,y:y-curve*(.9+.27*Math.sin(j*.18)+.22*jitter)});
  bottom.push({x:p.x,y:y+curve*(.95+.23*Math.cos(j*.21)-.2*jitter)});
  widen.push({x:p.x,y:y+curve*(.52+.23*Math.cos(j*.21)-.22*jitter)});
  cap.push({x:p.x,y:y+curve*(-.12+.27*Math.cos(j*.28)+.16*jitter)});
 }
 flush();
 // Settled snow has small discontinuities at grass heads and gravel.
 for(let j=1;j<43;j++){
  const p=point(g.path,j/43),i=Math.min(N-1,Math.floor(j*N/43)),v=snow[i];if(v<.17)continue;
  const xx=p.x+.9*Math.sin(j),yy=p.y+(.65+2.1*Math.sin(j*2.41))*k;
  line(c,[xx,yy,xx+.70*k,yy+.13*k,xx+1.85*k,yy-.03*k],j%4===0?'rgba(125,135,126,.38)':'rgba(246,242,224,.63)',.28*k);
 }
}
for(let i=0;i<N;i++){
 const p=point(g.path,(i+.5)/N),bank=pileSpot(i);
 if(piles[i]>.025){
  const n=Math.sqrt(piles[i])*k;c.save();c.translate(bank.x,bank.y);c.scale(n,n);
  paint(c,'M-5.31.54Q-3.88-.35-3.23-1.11Q-2.44-1.94-1.64-1.92Q-.35-2.99.73-2.27Q1.77-2.40 2.76-1.61Q3.78-.75 5.02-.18L5.55.48Q3.12 1.26.94 1.03Q-2.04 1.32-5.31.54Z','#b3c0c1');
  paint(c,'M-4.97.32Q-3.82-.39-3.13-1.19Q-2.44-1.95-1.64-1.92Q-.35-2.99.73-2.27Q1.77-2.40 2.76-1.61L4.02-.72Q2.15-.67.66-.06L-.86-.22Q-2.63.35-4.97.32Z','#e5e6dc');
  paint(c,'M-3.14-1.03Q-2.35-2.07-1.62-1.81Q-.31-2.76.63-2.27L.18-1.97L-1.31-1.45Z','#f2ecda');c.restore();
 }
 if(w.season==='autumn'){const home=point(g.path,.68),f=cl(st.rakeCycles*.018,0,.85);el(c,mix(p.x,home.x+i%3,f),mix(p.y,home.y,f),1.4*k,.63*k,i%2?'#b67d53':'#a78a5e',i*.53);}
}
for(const pot of g.pots||[]){const [px,py]=pot;c.save();c.translate(px,py);c.scale(k,k);paint(c,'M-2.8-3.8L2.8-3.8L1.9-.05L-1.8 0Z','#ae8169','#8b6c59',.44);if(w.season!=='winter'){for(let j=-1;j<=1;j++){line(c,[j*.3,-3.4,j*1.45,-6.2-Math.min(1.7,st.wateringCycles*.03)],'#7b9168',.56);el(c,j*1.45,-6.3-Math.min(1.7,st.wateringCycles*.03),1,.71,'#d28c78');}}c.restore();}
const p=point(g.path,st.t);el(c,p.x,p.y+.7*k,5.3*k,1.15*k,'rgba(53,61,54,.22)');c.save();c.translate(p.x,p.y);c.scale(st.direction*k,k);person(c,st.mode,st.phase,st.stride,st.wave>0,false);c.restore();
for(const f of particles){let u=f.age/f.life;el(c,mix(f.x,f.tx,u),mix(f.y,f.ty,u)-4*f.arc*u*(1-u),f.size,f.size*(f.load?.8:1.5),f.load?'#fbf8ed':'#a1c8cd');}}
function tap(x,y,world=w){w=world;g=geo(w);if(inside(x,y,g.window)||inside(x,y,g.door)){st.roomWave=2.3;return '屋里的住户向你挥手';}const p=point(g.path,st.t),n=near(g.path,x,y),personTap=Math.abs(p.x-x)<9*g.scale+2&&y>p.y-34*g.scale&&y<p.y+3*g.scale;
if(!personTap&&!inside(x,y,g.yard)&&n.d>5.8*g.scale)return false;const name=action(w,Math.max(...snow));job(name,personTap?st.t:n.t);st.wave=1.2;return name==='shovel'?'住户向你挥手，开始清理路上的积雪':name==='rake'?'住户拿起竹耙，清扫落叶':name==='water'?'住户提起水壶浇花':name==='umbrella'?'行人撑伞向你挥手':'住户向你挥手，继续照顾花草';}
function summary(){return {residents:2,indoor:st.indoors,yardActivity:st.mode,nextActivity:st.intent,shovelCycles:st.shovelCycles,clearedSnow:st.clearedSnow,snowPiles:piles.reduce((a,b)=>a+b,0),wateringCycles:st.wateringCycles,rakeCycles:st.rakeCycles,localSnow:snow[st.cell],yardPosition:st.t,windowWave:st.roomWave>0,yardWave:st.wave>0,clock:st.clock};}
return {step,draw,tap,summary,save:()=>({version:1,rng:r,state:{...st},snow:snow.slice(),piles:piles.slice()})};}
(globalThis.window||globalThis).PondVillage={create:newState,defaults};
})();
