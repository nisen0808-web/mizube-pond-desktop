/* A small persistent pond-water notebook, created only after taking a sample. */
(() => {
 'use strict';
 const types=[['轮虫','#ad7851',165,285],['草履虫','#548c81',120,205],['新月藻','#708e4e',145,245]];
 const patches=new Map(),tau=2*Math.PI;
 const finite=(n,d=0)=>Number.isFinite(n)?n:d, bound=(v,a,b)=>Math.max(a,Math.min(b,v));
 let active=null,dlg,stage,counts,prevFocus,raf=0,simClock=0,lastPaint=0,lastCount=-1;
 function random(p){p.rng=(Math.imul(p.rng,1664525)+1013904223)>>>0;return p.rng/4294967296;}
 function organism(p,t,adult){return {t,seed:random(p),age:adult?types[t][2]*(.32+1.4*random(p)):0,due:types[t][3]*(.8+.6*random(p)),anchor:random(p)*tau,r:.14+.69*Math.sqrt(random(p))};}
 function keyAt(x,y){return bound(Math.floor(finite(x)/1600*8),0,7)+','+bound(Math.floor(finite(y)/450*4),0,3);}
 function sample(key){
  if(patches.has(key))return patches.get(key);
  const [x,y]=key.split(',').map(Number),p={key,rng:(73856121^Math.imul(x+1,19349663)^Math.imul(y+1,83492791))>>>0,births:0,cells:[]};
  for(let t=0;t<3;t++){const n=t===0?1+Math.floor(random(p)*2):2+Math.floor(random(p)*3);for(let i=0;i<n;i++)p.cells.push(organism(p,t,true));}
  patches.set(key,p);return p;
 }
 function step(dt,rate=1){
  let rem=Math.min(259200,bound(finite(dt),0,86400)*bound(finite(rate,1),0,600));
  for(let round=0;rem>0&&round<36;round++){const inc=round===35?rem:Math.min(60,rem);rem-=inc;
   for(const p of patches.values()){const n=p.cells.length;for(let i=0;i<n;i++){const c=p.cells[i];c.age+=inc;if(c.age<c.due||p.cells.length>=24)continue;
    const young=organism(p,c.t,false);young.anchor=c.anchor+.12+random(p)*.2;young.r=bound(c.r-.07+random(p)*.14,.14,.83);
    if(c.t!==0)c.age=0;c.due=c.age+types[c.t][3]*(.84+random(p)*.55);p.cells.push(young);p.births++;
   }}
  }
 }
 function save(){return {version:1,patches:[...patches.values()].map(p=>({...p,cells:p.cells.map(c=>({...c}))}))};}
 function load(data){
  if(data?.version!==1||!Array.isArray(data.patches))return;patches.clear();
  for(const p of data.patches.slice(0,32)){if(!p||!/^[0-7],[0-3]$/.test(p.key)||!Array.isArray(p.cells))continue;
   const cells=p.cells.slice(0,24).filter(c=>c&&Number.isInteger(c.t)&&types[c.t]&&['age','due','seed','anchor','r'].every(k=>Number.isFinite(c[k]))).map(c=>({t:c.t,age:bound(c.age,0,1e10),due:bound(c.due,1,1e10),seed:bound(c.seed,0,1),anchor:c.anchor,r:bound(c.r,.08,.85)}));
   if(cells.length)patches.set(p.key,{key:p.key,rng:finite(p.rng,1)>>>0,births:Math.max(0,finite(p.births)|0),cells});
  } if(active)active=sample(active.key);
 }
 function el(tag,parent,text,cls){const e=document.createElement(tag);if(text)e.textContent=text;if(cls)e.className=cls;parent.appendChild(e);return e;}
 function build(){
  if(dlg)return;
  const style=el('style',document.head);
  style.textContent=[
   '#pond-sample{width:min(620px,91vw);max-height:95vh;border:1px solid #626758;border-radius:8px;padding:0;background:#f4efe1;color:#303d36;box-shadow:0 8px 50px #19362b50;font:15px/1.45 "Microsoft YaHei UI",sans-serif;z-index:3000}',
   '#pond-sample::backdrop{background:#203a374e}#pond-sample .pl-head{display:flex;align-items:center;justify-content:space-between;padding:15px 20px 13px;border-bottom:1px solid #9f9a88}#pond-sample h2{margin:0;font:600 22px/1.15 SimSun,"Songti SC",serif;letter-spacing:.08em}',
   '#pond-sample button{background:transparent;color:#394a40;border:1px solid #9d9e8a;border-radius:20px;padding:4px 13px;font:inherit;cursor:pointer}#pond-sample .pl-body{display:grid;grid-template-columns:minmax(0,1.8fr) minmax(110px,1fr);align-items:center;gap:12px;padding:10px 20px 18px}',
   '#pond-sample canvas{display:block;position:static;inset:auto;width:100%;height:auto;max-height:62vh;aspect-ratio:1;object-fit:contain;pointer-events:none}#pond-sample .pl-place{font-weight:600;margin:0 0 9px}#pond-sample ul{padding:0;margin:0;list-style:none}#pond-sample li{display:flex;gap:7px;align-items:center;border-top:1px solid #bcb6a4;padding:7px 0}#pond-sample li i{width:9px;height:9px;display:inline-block;border:1px solid #55685c;border-radius:50%}#pond-sample li span{margin-left:auto;font-variant-numeric:tabular-nums}#pond-sample .pl-hint{font-size:12px;color:#57665b;margin:10px 0 0}',
   '@media(max-width:480px){#pond-sample .pl-body{gap:4px;padding:8px 12px}#pond-sample .pl-head{padding:12px}#pond-sample h2{font-size:19px}}'
  ].join('');
  dlg=el('dialog',document.body);dlg.id='pond-sample';dlg.setAttribute('aria-labelledby','pl-title');
  const header=el('div',dlg,'','pl-head'),title=el('h2',header,'一滴池水');title.id='pl-title';const btn=el('button',header,'收起');btn.type='button';btn.onclick=close;
  const body=el('div',dlg,'','pl-body');stage=el('canvas',body);stage.setAttribute('aria-label','轮虫、草履虫和新月藻的水样');
  const side=el('section',body);el('p',side,'本处水样','pl-place');const list=el('ul',side);counts=types.map(t=>{const li=el('li',list);el('i',li).style.background=t[1];li.appendChild(document.createTextNode(t[0]));return el('span',li,'0');});el('p',side,'幼体会长大，水样里的种群也会繁衍。','pl-hint');
  dlg.addEventListener('click',e=>{if(e.target===dlg){const r=dlg.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)close();}e.stopPropagation();});
  for(const k of ['pointerdown','pointerup','dblclick'])dlg.addEventListener(k,e=>e.stopPropagation());
  dlg.addEventListener('cancel',e=>{e.preventDefault();close();});
  dlg.addEventListener('close',()=>{if(dlg.open)return;active=null;cancelAnimationFrame(raf);raf=0;if(prevFocus?.isConnected)prevFocus.focus({preventScroll:true});});
 }
 function oval(g,x,y,a,b,fill,line){g.beginPath();g.ellipse(x,y,a,b,0,0,tau);if(fill){g.fillStyle=fill;g.fill();}if(line){g.strokeStyle=line;g.stroke();}}
 function curve(g,c,color,w=1,fill){g.beginPath();g.moveTo(c[0],c[1]);for(let i=2;i<c.length;i+=6)g.bezierCurveTo(...c.slice(i,i+6));if(fill){g.fillStyle=fill;g.fill();}g.strokeStyle=color;g.lineWidth=w;g.stroke();}
 function rotifer(g,t){const ink='#86654e';
  curve(g,[-15,1,-11,-2,-13,-7,-4,-8,2,-10,9,-7,12,-4,15,-2,14,4,10,6,4,10,-6,8,-11,5,-14,4,-15,3,-15,1],ink,1.1,'#dec8a6ce');
  curve(g,[-8,-4,-4,-7,1,-4,5,-6,8,-7,9,-4,11,-3],'#a88867',.7);oval(g,0,2,4.8,3.3,'#bd855e96');oval(g,6+.6*Math.sin(t*3),0,2.1,2.6,'#8a6654');
  for(let i=0;i<6;i++)oval(g,-6+Math.cos(i*.9)*2.3,1+Math.sin(i*.9)*2,.65,.65,'#b99a6f');
  for(const s of [-1,1]){curve(g,[-12,0,-16,s,-18,-2,-21,s*3],ink,.75);oval(g,13.6,s*3.7,2.1,3.2,'#ddd4bd',ink);
   for(let n=0;n<6;n++){const a=-1.2+n*.46;g.beginPath();g.moveTo(14+Math.cos(a),s*3.7+Math.sin(a)*2.8);g.lineTo(16+Math.cos(a)*1.4+.6*Math.sin(8*t+n),s*3.7+Math.sin(a)*4.6);g.lineWidth=.52;g.strokeStyle='#92775e';g.stroke();}}
 }
 function ciliate(g,t){const pen='#668a7f';
  curve(g,[-15,-.5,-15,-6,-4,-8,6,-6,10,-6,16,-4,15,1,14,6,8,8,3,6,-1,4,-3,7,-8,4,-12,4,-15,2,-15,-.5],pen,1.05,'#c2d9c9d9');
  for(let j=0;j<29;j++){const a=tau*j/29,cs=Math.cos(a),sn=Math.sin(a),beat=.38*Math.sin(t*7+j*.83);g.beginPath();g.moveTo(14*cs,5.9*sn);g.lineTo(16*cs-sn*beat,7.3*sn+cs*beat);g.lineWidth=.53;g.strokeStyle='#668979';g.stroke();}
  curve(g,[-4,0,-1,-3,4,-3,5,-.5,6,2,0,2.8,-4,0],'#699085',.63,'#749e8d');
  oval(g,-8,-.4,1.2+.4*Math.sin(t*2),1.5,'#e3eedb',pen);oval(g,9,2,1.1,1.3,'#e3eedb',pen);curve(g,[8,4,4,5,3,2,0,3],'#71988d',.6);
 }
 function desmid(g){const pen='#66854f';
  curve(g,[-17,4,-12,-5,-5,-7,0,-7,8,-6,14,-2,17,4,13,2,7,0,0,-.6,-7,-.6,-13,1,-17,4],pen,1,'#b2cb82d9');
  for(const s of [-1,1]){curve(g,[s*2,-4,s*6,-5,s*11,-1,s*15,2],'#78995d',.72);for(let j=0;j<4;j++)oval(g,s*(2.6+j*2.5),-3.6+j*.62,.75,.75,'#749155');}
  oval(g,0,-3.4,1.4,1.2,'#d3d9a0','#829d6a');
 }
 function draw(){
  if(!active||!stage)return;const px=Math.round(bound((stage.clientWidth||300)*Math.min(window.devicePixelRatio||1,2),180,770));if(stage.width!==px||stage.height!==px)stage.width=stage.height=px;
  const g=stage.getContext('2d'),s=px/320;g.setTransform(s,0,0,s,0,0);g.clearRect(0,0,320,320);g.save();g.beginPath();g.arc(160,160,147,0,tau);g.clip();
  const grad=g.createRadialGradient(127,117,15,159,160,153);grad.addColorStop(0,'#f7f2d8');grad.addColorStop(.65,'#e4ead0');grad.addColorStop(1,'#b1c7ad');g.fillStyle=grad;g.fillRect(0,0,320,320);
  for(let i=0;i<60;i++){const a=i*2.399963+active.key.charCodeAt(0),r=Math.sqrt((i+.3)/60)*145;oval(g,160+Math.cos(a)*r+.8*Math.sin(simClock*.18+i),160+Math.sin(a)*r,i%7===0?2.2:.66,i%7===0?.65:.53,i%7===0?'#a4ac8295':'#8eaa8366');}
  g.lineCap='round';g.lineJoin='round';
  for(const c of active.cells){const speed=c.t===1?.11:c.t===0?.034:.018,a=c.anchor+simClock*speed*(.45+c.seed),r=c.r*136,wob=c.t===1?8:3;
   const x=160+Math.cos(a)*r+wob*Math.sin(a*2.1+c.seed*9),y=160+Math.sin(a)*r+wob*Math.cos(a*2.4+c.seed*11),growth=.44+.56*bound(c.age/types[c.t][2],0,1);
   g.save();g.translate(x,y);g.rotate(c.t===2?c.seed*tau+simClock*.036:a+Math.PI*.5+.15*Math.sin(simClock*.83+c.seed*8));g.scale(growth,growth);
   if(c.t===0)rotifer(g,simClock+c.seed*8);else if(c.t===1)ciliate(g,simClock+c.seed*5);else desmid(g);g.restore();}
  g.restore();g.lineWidth=1.5;for(const ring of [[147,'#6b7c67'],[150.5,'#b5b5a0']]){g.beginPath();g.arc(160,160,ring[0],0,tau);g.strokeStyle=ring[1];g.stroke();}
  if(simClock-lastCount>.4||lastCount<0){const ct=[0,0,0];for(const c of active.cells)ct[c.t]++;counts.forEach((el,i)=>el.textContent=String(ct[i]));lastCount=simClock;}
 }
 function frame(now){if(!active)return;if(now-lastPaint>40){simClock+=Math.min(.12,(now-lastPaint)*.001);lastPaint=now;draw();}raf=requestAnimationFrame(frame);}
 function open(x,y){build();active=sample(keyAt(x,y));lastCount=-1;lastPaint=performance.now();if(!dlg.open){prevFocus=document.activeElement;if(dlg.showModal)dlg.showModal();else dlg.setAttribute('open','');}draw();cancelAnimationFrame(raf);raf=requestAnimationFrame(frame);}
 function close(){if(!dlg?.open)return;active=null;cancelAnimationFrame(raf);raf=0;if(dlg.close)dlg.close();else dlg.removeAttribute('open');}
 window.PondLens=Object.freeze({open,close,step,save,load});
})();
