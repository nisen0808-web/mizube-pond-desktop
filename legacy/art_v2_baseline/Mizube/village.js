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
function limb(c,sx,sy,hx,hy,side,col){let dx=hx-sx,dy=hy-sy,d=Math.hypot(dx,dy)||1,bend=side*Math.sqrt(Math.max(0,25-Math.min(9.9,d)**2/4)),ex=(hx+sx)/2-dy/d*bend,ey=(hy+sy)/2+dx/d*bend;
line(c,[sx,sy,ex,ey,hx,hy],'#4e5557',2.7);line(c,[sx,sy,ex,ey,mix(ex,hx,.74),mix(ey,hy,.74)],col,2.25);line(c,[mix(ex,hx,.76),mix(ey,hy,.76),hx,hy],'#deb298',1.5);el(c,hx,hy,.85,.7,'#e8bda0');}
function person(c,mode,phase,walk,wave,indoors){let q=phase*T,cy=Math.sin(q),sx=Math.sin(walk),step=mode==='walk'?3.6:0,lean=mode==='shovel'?Math.max(0,Math.sin(q))*5.4:mode==='rake'?1.8+Math.cos(q):mode==='water'?2:0,sit=mode==='read'?3.9:0,hip=-12+lean*.53+sit,yt=hip-7+lean*.52,tx=lean*.4,skin='#e6ba98',winter=w.season==='winter',coat=indoors?'#b87368':winter?'#5e7d90':'#688880';
for(let k of [-1,1]){let x=k*(2+step*sx),h=-Math.max(0,k*Math.cos(walk))*step*.28;line(c,[k*1.2,hip,k*(2+step*sx*.56)+sit*.4,-6+lean*.2,x,h-1.4],k<0?'#506168':'#667677',3.45);line(c,[x-1,h-1.5,x,h,x+2.6,h],'#554e48',1.70);}
let bx=11.9,by=0,hx=-2,hy=-13;if(mode==='shovel'){const scoop=sm((phase-.15)/.29)*(1-sm((phase-.48)/.25)),lift=sm((phase-.48)/.24)*(1-sm((phase-.77)/.22));bx=14-7*scoop+4*lift;by=.8-15*lift;hx=-1-4*scoop;hy=-15+5*scoop;}
limb(c,tx+1.5,yt+.3,mode==='shovel'?mix(hx,bx,.56):5.1,mode==='shovel'?mix(hy,by,.56):-11.1,1,coat);
c.save();c.translate(tx,hip);c.rotate(lean*.05);paint(c,'M-3.8-6.7Q-2.4-8.7.7-8.4L3.5-7.2Q3.8-3.5 3.5-1L4.5 3.6Q.6 4.8-4.6 3.7L-4.1-.5Z',coat,'#485856');paint(c,'M-1.2-7.8L.4-8.2L2-6.4L.5-4.75Z','#e6d3b4');
if(indoors)paint(c,'M-3.4-.9L2.3-1L3 3.3Q.5 4-3.2 3.4Z','#c8b49b','#9c8779',.44);
else if(winter)paint(c,'M-3.1-7.1Q.7-5.9 3.1-7.05L3-5.8L1.5-4.7L.7-.9L-1.1-1.3L.1-5.4L-2.6-5.7Z','#b77b67');c.restore();
c.save();c.translate(lean*.79,hip-9+lean*.40);c.rotate(lean*.037+(mode==='read'?.15:0));paint(c,'M-1.7-2.3L1.4-2.2L1.45 1.2Q-.2 2.4-1.5 1.4Z',skin);paint(c,'M-3.2-4.5Q-3.3-8.6.3-8.4Q3.1-8.3 3.4-5L4.5-3.6L3.45-3Q3.3-.95.6-.75Q-2.6-.9-3.2-4.5Z',skin,'#796259',.46);
if(indoors){el(c,-3.65,-6.95,2.05,2.5,'#51494b');paint(c,'M-3.5-3.2Q-5.5-6.25-2.9-8.7Q.7-10.8 3.1-8.05L3.6-6Q1.25-5.7.55-7.2Q-.5-5-2.4-4.05L-2-2.8Z','#48474b');}
else if(winter){paint(c,'M-4.35-4.4Q-5-10.2-.58-10.55Q3.8-10.8 4.12-5.02Q.52-6.3-3.8-3.6Z','#b19379','#74685d');line(c,[-3.6,-4.55,.8,-6,3.6,-5.52],'#ccb08d',.8);}
else{paint(c,'M-3.6-4Q-5.1-7.4-2.4-8.8Q0-10.2 3.1-8.1L3.6-6.3Q.7-7.4-.2-6.4L-2.3-4Z','#555454');paint(c,'M-5.1-6.4L-2.8-9.3Q-.6-10.9 1.7-9.85L3.45-7.3L6.6-6.55Q.4-5.2-6.45-5.65Z','#c2a976','#817058',.48);}
el(c,2.35,-4.9,.42,.45,'#484846');c.restore();
let h=[-2.8-sx*step*.58,yt+8.1];if(wave)h=[5.7+Math.sin(st.clock*11)*1.45,yt-5.4];else if(mode==='shovel')h=[mix(hx,bx,.23),mix(hy,by,.23)];else if(mode==='water'||mode==='read'||mode==='tend')h=[6.5+cy,-11.2];else if(mode==='laundry')h=[7.1,yt+.6+cy];else if(mode==='rake')h=[-.3+cy,-11.8];else if(mode==='umbrella')h=[3.2,-15];
if(!wave&&mode==='shovel'){line(c,[hx,hy,bx,by],'#8c775d',1.4);c.save();c.translate(bx,by);c.rotate(Math.atan2(by-hy,bx-hx));paint(c,'M-2-.9L.4-2.6L4.75-3.5L4.75 3.1Q.8 4-1.75 1.1Z','#92a8ac','#5b727b',.55);c.restore();}
if(!wave&&mode==='rake'){let ax=11+6*Math.cos(q);line(c,[-2,-15,ax,.1],'#8c765b',1.2);line(c,[ax-2.5,0,ax+2.7,.4],'#776e59',.7);for(let j=-2;j<=2;j++)line(c,[ax+j,.25,ax+j-.7,2],'#766f5f',.49);}
if(!wave&&mode==='water'){c.save();c.translate(8.5,-8+cy*.45);c.rotate(.3);paint(c,'M-3.5-3L2.8-3.3L3.75 1.8Q.45 4.3-3.25 2.2Z','#799b90','#526e68');paint(c,'M2.3-.55L8.8-4.4L9.2-3.25L3.3 1.1Z','#83a399','#5f7f72',.45);paint(c,'M-2.7-2.9Q-2.2-7 1.9-3.1',null,'#7e9d91',.9);c.restore();}
if(mode==='read'){c.save();c.translate(6,-11.3);c.rotate(-.14);paint(c,'M-4.9-1.65Q-2.45-2-.2-.1Q2.45-2.05 5.3-2.2L4.55 1.9Q1.65 2.2-.55 3.35Q-3 1.7-5.4 1.65Z','#e2d7b9','#668378',.68);let f=Math.max(0,Math.sin(st.clock*1.11))**12;if(f>.02)line(c,[-.3,2.7,-.4-2*f,-.45-2*f,2-3*f,-.6-2.5*f],'#fff0d2',.8);c.restore();}
if(mode==='laundry'){c.save();c.translate(9,yt+cy);paint(c,'M-1.6-1.7Q3.2-2.3 7.3-1.7L7.5 6.1Q2.9 6.8-.7 5.45Z','#ded2b6','#a99f8c');line(c,[-.4,3.75,7,4.2],'#abbfba',1);c.restore();}
limb(c,tx-1.2,yt+.7,h[0],h[1],wave?-1:1,coat);
if(!indoors&&w.season!=='winter'&&['rain','storm'].includes(w.weather)){line(c,[3,-13,3.1,-28],'#686668',.86);c.save();c.translate(3,-28);paint(c,'M-12.8 1.9Q-9.6-7.5.2-8.2Q10.3-8.15 14.8 1.9Q11-.5 8.8 1.7Q6.25-.6 3.1 1.7Q-.2-.5-3.1 1.7Q-6.55-.4-9 1.75Q-11.1.2-12.8 1.9Z','#ae6970','#6d5860',.65);paint(c,'M.1-7.85Q-3.9-4.3-4.1 1.05M1.2-7.85Q5.5-4.8 8.75 1.03',null,'#cd9087',.57);c.restore();}}
function draw(c,world=w){w=world;g=geo(w);const [x,y,width,height]=g.window,k=g.scale;c.save();c.beginPath();c.rect(x,y,width,height);c.clip();
const night=w.night===true||Number.isFinite(w.daylight)&&w.daylight<.27||w.timeOfDay==='night';const gr=c.createLinearGradient(0,y,0,y+height);gr.addColorStop(0,night?'#a57a50':'#676d6c');gr.addColorStop(1,night?'#e4bd80':'#a9a18a');c.fillStyle=gr;c.fillRect(x,y,width,height);c.fillStyle=night?'#caa574':'#979589';c.fillRect(x+width*.05,y+height*.08,width*.19,height*.84);
const clock=st.clock,stage=clock%59;st.indoors=stage<17||stage>50?'read':stage<24||stage>43?'walk':stage<34?'laundry':'tend';
const nearWin=stage<17||stage>=50?.34:stage<24?mix(.34,.66,sm((stage-17)/7)):stage<=43?.66:mix(.66,.34,sm((stage-43)/7));
line(c,[x+width*.80,y,x+width*.80,y+height*.19],night?'#8e7655':'#78786c',Math.max(.5,width*.011));el(c,x+width*.80,y+height*.26,width*.058,height*.1,night?'#ffdd92':'#c1a978');
c.save();c.translate(x+width*nearWin,y+height*1.06);c.scale((stage>43&&stage<50?-1:1)*height/32,height/32);person(c,st.indoors,(clock*.36)%1,clock*5.2,st.roomWave>0,true);c.restore();
if(st.indoors==='read'){c.fillStyle='#83715f';c.fillRect(x+width*.34,y+height*.82,width*.31,height*.04);}
if(g.frame!==false){c.lineWidth=Math.max(.75,height*.053);c.strokeStyle='#645d54';c.strokeRect(x,y,width,height);}c.restore();
const dx=point(g.path,.5).len/N;for(let i=0;i<N;i++){let p=point(g.path,(i+.5)/N),v=snow[i],bank=pileSpot(i);if(v>.01){el(c,p.x,p.y+.8*k,dx*(.17+.50*v),(.25+1.6*v)*k,'#d6dfdf');el(c,p.x-dx*.08,p.y+.3*k,dx*(.11+.36*v),(.2+1.01*v)*k,'#f3f2e8');}if(piles[i]>.025){let n=Math.sqrt(piles[i]);el(c,bank.x,bank.y,4.8*n*k,1.8*n*k,'#afc0c2');el(c,bank.x-.5*k,bank.y-.85*n*k,4.1*n*k,1.7*n*k,'#eef0e9');}if(w.season==='autumn'){const home=point(g.path,.68),f=cl(st.rakeCycles*.018,0,.85);el(c,mix(p.x,home.x+i%3,f),mix(p.y,home.y,f),1.4*k,.63*k,i%2?'#b67d53':'#a78a5e',i*.53);}}
for(const pot of g.pots||[]){const [px,py]=pot;c.save();c.translate(px,py);c.scale(k,k);paint(c,'M-2.8-3.8L2.8-3.8L1.9-.05L-1.8 0Z','#ae8169','#8b6c59',.44);if(w.season!=='winter'){for(let j=-1;j<=1;j++){line(c,[j*.3,-3.4,j*1.45,-6.2-Math.min(1.7,st.wateringCycles*.03)],'#7b9168',.56);el(c,j*1.45,-6.3-Math.min(1.7,st.wateringCycles*.03),1,.71,'#d28c78');}}c.restore();}
const p=point(g.path,st.t);el(c,p.x,p.y+.7*k,5.3*k,1.15*k,'rgba(53,61,54,.22)');c.save();c.translate(p.x,p.y);c.scale(st.direction*k,k);person(c,st.mode==='sweep'?'rake':st.mode,st.phase,st.stride,st.wave>0,false);c.restore();
for(const f of particles){let u=f.age/f.life;el(c,mix(f.x,f.tx,u),mix(f.y,f.ty,u)-4*f.arc*u*(1-u),f.size,f.size*(f.load?.8:1.5),f.load?'#fbf8ed':'#a1c8cd');}}
function tap(x,y,world=w){w=world;g=geo(w);if(inside(x,y,g.window)||inside(x,y,g.door)){st.roomWave=2.3;return '屋里的住户向你挥手';}const p=point(g.path,st.t),n=near(g.path,x,y),personTap=Math.abs(p.x-x)<9*g.scale+2&&y>p.y-34*g.scale&&y<p.y+3*g.scale;
if(!personTap&&!inside(x,y,g.yard)&&n.d>5.8*g.scale)return false;const name=action(w,Math.max(...snow));job(name,personTap?st.t:n.t);st.wave=1.2;return name==='shovel'?'住户向你挥手，开始清理路上的积雪':name==='rake'?'住户拿起竹耙，清扫落叶':name==='water'?'住户提起水壶浇花':name==='umbrella'?'行人撑伞向你挥手':'住户向你挥手，继续照顾花草';}
function summary(){return {residents:2,indoor:st.indoors,yardActivity:st.mode,nextActivity:st.intent,shovelCycles:st.shovelCycles,clearedSnow:st.clearedSnow,snowPiles:piles.reduce((a,b)=>a+b,0),wateringCycles:st.wateringCycles,rakeCycles:st.rakeCycles,localSnow:snow[st.cell],yardPosition:st.t,windowWave:st.roomWave>0,yardWave:st.wave>0,clock:st.clock};}
return {step,draw,tap,summary,save:()=>({version:1,rng:r,state:{...st},snow:snow.slice(),piles:piles.slice()})};}
(globalThis.window||globalThis).PondVillage={create:newState,defaults};
})();
