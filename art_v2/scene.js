(() => {
'use strict';
const W=1600,H=450,DAY=75, key='mizube-biyori-2';
const $=id=>document.getElementById(id), stage=$('stage'), canvas=$('living'), paper=$('paper'), ctx=canvas.getContext('2d'), ground=paper.getContext('2d',{alpha:false});
const seasons=['spring','summer','autumn','winter'],weathers=['clear','wind','rain','storm'];
const name={spring:'春',summer:'夏',autumn:'秋',winter:'冬',auto:'自动',clear:'晴',wind:'风',rain:'雨／雪',storm:'雷雨'};
const valid=(x,choices,otherwise)=>choices.includes(x)?x:otherwise;
const clamp=(n,low,high)=>Math.max(low,Math.min(high,n));
function read(){try{return JSON.parse(localStorage.getItem(key)||'{}')||{};}catch{return {};}}
const saved=read(),opts=saved.opts||{};let seed=Number.isInteger(saved.seed)?saved.seed:612068;
let day=Math.max(0,Number(saved.day)||0),rate=valid(Number(opts.rate),[1,6,24],1);
let seasonMode=valid(opts.season,['auto',...seasons],'auto'),weatherMode=valid(opts.weather,['auto',...weathers],'auto');
if(Number.isFinite(saved.stamp))day+=clamp((Date.now()-saved.stamp)/1000,0,1800)*rate/DAY;
function polygon(points){const p=new Path2D();p.moveTo(...points[0]);for(const pair of points.slice(1))p.lineTo(...pair);p.closePath();return p;}
// The wet edge follows the stone wall, then turns along the sloping garden and the near bank.
const boundary=[[118,277],[355,269],[706,267],[986,269],[1162,276],[1310,290],[1460,307],[1595,335],[1595,450],[526,450],[431,438],[362,419],[290,406],[249,385],[197,374],[161,350],[140,334],[123,318]];
function water(x,y){let v=false;for(let i=0,j=boundary.length-1;i<boundary.length;j=i++){const [ax,ay]=boundary[i],[bx,by]=boundary[j];if((ay>y)!==(by>y)&&x<(bx-ax)*(y-ay)/(by-ay)+ax)v=!v;}return v;}
const waterPath=polygon(boundary);
const shoreMap={rabbitPath:[[93,373],[118,390],[156,403],[200,406],[242,415],[280,425],[326,439]],branchPath:[[74,177],[86,155],[104,124],[119,100],[132,79],[156,61],[181,48],[202,33],[219,27]],beds:[[130,410,55,17],[216,427,50,16],[304,441,44,8],[49,402,29,17]]};
const villageMap={window:[1352,170,44,51],door:[1267,168,23,56],path:[[1170,246],[1220,252],[1280,258],[1360,265],[1432,267],[1502,269]],scale:1.18,yard:[1155,229,374,47],pots:[[1511,260],[1518,262]],pile:[1247,258]};
const railMap={path:[[0,223.3],[400,222.9],[812,222.3],[1150,221.8],[1600,221.5]],scale:1.37,gap:23,firstFrontFraction:.43,reflection:{axis:269,opacity:.22,vertical:.81,clip:waterPath},crossing:{x:1147,y:222,lights:[[1135,169],[1159,169]]},occluders:[polygon([[0,0],[269,0],[216,33],[166,70],[140,110],[126,161],[120,204],[113,236],[0,236]]),polygon([[1223,157],[1261,146],[1294,130],[1294,87],[1264,80],[1496,16],[1564,87],[1550,91],[1550,141],[1600,160],[1600,256],[1465,259],[1252,242],[1251,167]]),polygon([[300,111],[305,111],[306,233],[300,233]]),polygon([[1074,111],[1079,111],[1079,229],[1073,229]]),polygon([[1143,129],[1149,129],[1149,231],[1143,231]])]};
const world={water,waterPath,waterY:x=>x<1100?269:269+.115*(x-1100),shore:shoreMap,village:villageMap,rail:railMap,perches:[{x:162,y:49},{x:229,y:19},{x:351,y:20}],reeds:[[199,394],[307,437],[1479,445],[1560,397]],sun:{x:348,y:93},paintCanopy:false,food:[],wind:.2,time:0,season:'spring',weather:'clear'};
let ready=false,pausedForCapture=false,fauna,shore,rail,village,air,palette,t=0,last=0,paintAt=0,saveAt=0,infoAt=0,shownSeason='',menuTimer=0,toastTimer=0,sampling=false;
let detailLoaded=false,detailRequested=false;
const detailPlate=new Image();
function paintLandscape(){
 if(!world.plate)return;
 const useDetail=detailLoaded&&canvas.width>2172;
 const w=useDetail?Math.min(canvas.width,7680):world.plate.width;
 const h=useDetail?Math.round(w*9/32):world.plate.height;
 if(paper.width!==w||paper.height!==h){paper.width=w;paper.height=h;}
 ground.save();
 ground.drawImage(useDetail&&world.season==='spring'?detailPlate:world.plate,0,0,w,h);
 if(useDetail&&world.season!=='spring'){
  ground.globalCompositeOperation='luminosity';
  ground.globalAlpha=world.season==='winter'?.19:.65;
  ground.drawImage(detailPlate,0,0,w,h);
 }
 ground.restore();
}
detailPlate.onload=()=>{detailLoaded=true;paintLandscape();};
function climate(){
 world.season=seasonMode==='auto'?seasons[Math.floor(day/6)%4]:seasonMode;
 const cycle=['clear','clear','wind','clear','rain','clear','wind','clear','clear','storm','clear','wind'];
 const winterCycle=['rain','wind','clear','rain','clear','rain','storm','clear']; const pattern=world.season==='winter'?winterCycle:cycle;
 world.weather=weatherMode==='auto'?pattern[Math.floor(day*1.7)%pattern.length]:weatherMode;
 world.time=t;world.snowing=world.season==='winter'&&['rain','storm'].includes(world.weather);
 world.night=false;world.wind=.17+.16*Math.sin(t*.115)+(world.weather==='wind'?.59:world.weather==='storm'?.8:0);
 world.growthRate=rate;world.timeScale=rate*60/DAY;
 if(palette&&shownSeason!==world.season){shownSeason=world.season;world.plate=palette.get(world.season);paintLandscape();}
}
function size(){const b=stage.getBoundingClientRect(),pixels=Math.min(7680,Math.max(64,Math.round(b.width*(window.devicePixelRatio||1)/32)*32));if(canvas.width!==pixels){canvas.width=pixels;canvas.height=pixels*9/32;paintLandscape();}if(pixels>2172&&!detailRequested){detailRequested=true;detailPlate.src=window.POND_HD_PLATE||'plate-detail.jpg';}}
function state(){return {ready,hdReady:detailLoaded,day,time:t,season:world.season,weather:world.weather,food:world.food.length,fauna:fauna?.summary(),shore:shore?.summary(),rail:rail?.summary(),village:village?.summary(),pixelWidth:canvas.width,pixelHeight:canvas.height};}
function step(dt){t+=dt;day+=dt*rate/DAY;climate();air.step(dt,world);fauna.step(dt,world);shore.step(dt,world);rail.step(dt,world);village.step(dt,world);window.PondLens?.step(dt,rate);
 for(const f of world.food){f.life-=dt;f.x+=Math.sin(t*.7+f.seed)*.43*dt;}world.food=world.food.filter(f=>f.life>0);
 if(!pausedForCapture&&!$('notebook').hidden&&t-infoAt>.65){infoAt=t;refresh();}
}
function draw(){ctx.setTransform(canvas.width/W,0,0,canvas.height/H,0,0);ctx.clearRect(0,0,W,H);air.drawWater(ctx,world);rail.draw(ctx,world);village.draw(ctx,world);fauna.draw(ctx,world);
 for(const f of world.food){ctx.fillStyle=f.seed>.5?'#c79858':'#e7c487';ctx.beginPath();ctx.ellipse(f.x,f.y,1.9,1.15,.22,0,Math.PI*2);ctx.fill();}shore.draw(ctx,world);air.drawAir(ctx,world);}
function advance(seconds){if(!ready)return;for(let rest=clamp(seconds,0,3);rest>.00001;){const dt=Math.min(.1,rest);step(dt);rest-=dt;}draw();}
function persist(){if(!ready||pausedForCapture)return;try{localStorage.setItem(key,JSON.stringify({seed,day,stamp:Date.now(),opts:{season:seasonMode,weather:weatherMode,rate},fauna:fauna.save(),shore:shore.save(),rail:rail.save(),village:village.save(),lens:window.PondLens?.save()}));}catch{}}
function loop(now){requestAnimationFrame(loop);if(!ready||pausedForCapture||document.hidden||now-paintAt<31.5)return;const dt=last?Math.min(.25,(now-last)/1000):.033;last=paintAt=now;advance(dt);if(now-saveAt>20000){saveAt=now;persist();}}
function note(s){if(!s||pausedForCapture)return;$('toast').textContent=s;$('toast').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').hidden=true,1900);}
function feed(x,y){if(!ready)return '';const a=fauna.summary().turtles[0]||{x:970,y:326};if(!water(x,y)){x=clamp(a.x+59,585,1340);y=clamp(a.y+11,259,425);if(!water(x,y)){x=976;y=326;}}if(world.food.length>80)world.food.splice(0,20);
 for(let i=0;i<12;i++){const angle=i*2.4,r=Math.sqrt(i)*2.8;world.food.push({x:x+Math.cos(angle)*r,y:y+Math.sin(angle)*r*.5,life:18+i*.3,seed:(i*.28)%1});}
 fauna.feed(x,y,world);air.ripple(x,y,1.3);return '饲料落在水面上了';}
function tap(x,y){if(!ready)return '';if(sampling&&water(x,y)){sampling=false;window.PondLens?.open(x,y);return '已取水样';}
 let reply=rail.tap(x,y,world)||village.tap(x,y,world)||shore.tap(x,y,world)||fauna.tap(x,y,world);
 if(!reply&&water(x,y))reply=feed(x,y);else if(reply&&water(x,y))air.ripple(x,y,.5);
 note(reply);draw();return reply||'';}
function choose(kind,v){if(kind==='season')seasonMode=valid(v,['auto',...seasons],seasonMode);else weatherMode=valid(v,['auto',...weathers],weatherMode);climate();if(ready)draw();refresh();persist();return name[v]||'';}
function obs(){if(!ready)return '';const a=fauna.summary(),s=shore.summary();return '龟 '+a.counts.turtle+' 只 · 鱼 '+a.counts.fish+' 尾 · 兔 '+s.rabbits+' 只 · 松鼠 '+s.squirrels+' 只 · 花 '+s.flowers+' 株（开花 '+s.blooming+' 株）';}
function modelAction(c){if(!c)return '';if(c.action==='feed')return feed();if(c.action==='season'||c.action==='weather')return choose(c.action,c.value);if(c.action==='observe')return obs();return '';}
function command(s){const q=String(s).trim();if(/扫雪|下雪|大雪|飘雪/.test(q)){choose('season','winter');choose('weather','rain');village.tap(villageMap.path[1][0],villageMap.path[1][1],world);return '雪落下来了，看看民宅门口。';}
 if(/电车|火车|列车/.test(q)){rail.summon();return '已招呼下一班电车';}if(/投喂|喂|吃饭/.test(q))return feed();if(/取水|水样|显微|微生物/.test(q)){window.PondLens?.open(976,326);return '打开了水滴观察镜';}if(/观察|多少|种群/.test(q))return obs();
 for(const [term,k,v] of [['春','season','spring'],['夏','season','summer'],['秋','season','autumn'],['冬','season','winter'],['雷','weather','storm'],['雨','weather','rain'],['风','weather','wind'],['晴','weather','clear']])if(q.includes(term)){choose(k,v);return '已切换到'+name[v];}return '可以说“喂乌龟”“叫电车”“下雪”或“取水样”。';}
function refresh(){$('dateLine').textContent='池边第 '+(Math.floor(day)+1)+' 天　·　'+name[world.season]+'　·　'+(world.snowing?'雪':name[world.weather]);$('population').textContent=obs();$('rate').value=String(rate);
 for(const b of document.querySelectorAll('button[data-kind]'))b.setAttribute('aria-pressed',String(b.dataset.value===(b.dataset.kind==='season'?seasonMode:weatherMode)));}
function panel(open){$('notebook').hidden=!open;$('menuToggle').setAttribute('aria-expanded',String(open));if(open)refresh();}
for(const [row,k,vs] of [['seasonRow','season',['auto',...seasons]],['weatherRow','weather',['auto',...weathers]]])for(const v of vs){const b=document.createElement('button');b.textContent=name[v];b.dataset.kind=k;b.dataset.value=v;b.onclick=()=>choose(k,v);$(row).append(b);}
$('menuToggle').onclick=()=>panel(true);$('close').onclick=()=>panel(false);$('feed').onclick=()=>note(feed());$('train').onclick=()=>note(command('电车'));$('sample').onclick=()=>{panel(false);sampling=true;note('请点一下想观察的水面');};$('rate').onchange=e=>{rate=Number(e.target.value);persist();};
$('model').onchange=async e=>{const input=e.target;if(!input.checked){window.PondAssistant?.disconnect();return;}try{await window.PondAssistant.connect(modelAction);$('answer').textContent='本机模型已连接';}catch{input.checked=false;$('answer').textContent='请先运行 assistant.cmd，启动本机 Ollama。';}};
$('talk').onsubmit=async e=>{e.preventDefault();const q=$('message').value.trim();if(!q)return;$('message').value='';if(!$('model').checked){$('answer').textContent=command(q);return;}try{const r=await PondAssistant.ask(q,{season:world.season,weather:world.weather,observations:obs()});$('answer').textContent=[r.reply,modelAction(r)].filter(Boolean).join(' ');}catch{$('answer').textContent='本机模型未响应。';}};
canvas.addEventListener('click',e=>{const b=canvas.getBoundingClientRect();tap((e.clientX-b.left)*W/b.width,(e.clientY-b.top)*H/b.height);});
document.addEventListener('pointermove',()=>{if(pausedForCapture)return;document.body.classList.add('awake');clearTimeout(menuTimer);menuTimer=setTimeout(()=>document.body.classList.remove('awake'),2400);},{passive:true});
document.addEventListener('keydown',e=>{if(e.key==='Escape'){panel(false);sampling=false;return;}if(e.target.matches('input,textarea,select'))return;if(e.key.toLowerCase()==='m')panel($('notebook').hidden);if(e.key.toLowerCase()==='f')note(feed());});
window.addEventListener('resize',()=>{size();if(ready)draw();});window.addEventListener('pagehide',persist);document.addEventListener('visibilitychange',()=>{if(document.hidden)persist();else last=paintAt=0;});
window.PondScene=Object.freeze({get state(){return state();},get ready(){return ready;},tap,feed,command,season:v=>choose('season',v),weather:v=>choose('weather',v),captureStep:advance,freezeForCapture(){pausedForCapture=true;panel(false);document.body.classList.remove('awake');$('toast').hidden=true;},resume(){pausedForCapture=false;last=paintAt=0;},getState:state});
const image=new Image();image.onload=()=>{palette=PondPaint.create(image,{water});fauna=PondWildlife.create({seed,saved:saved.fauna});shore=PondShore.create({seed:seed+9,saved:saved.shore});air=PondAtmosphere.create({seed:seed+17});rail=PondRail.create({seed:seed+27,saved:saved.rail});village=PondVillage.create({seed:seed+31,saved:saved.village});window.PondLens?.load(saved.lens);size();climate();ready=true;step(.04);draw();refresh();requestAnimationFrame(loop);};image.onerror=()=>note('背景未载入，请解压完整文件夹。');image.src=window.POND_PLATE;
})();
