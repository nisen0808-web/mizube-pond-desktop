(function wildlifeModule(){
'use strict';
const TAU=2*Math.PI,clamp=(x,a,b)=>Math.max(a,Math.min(b,x));
const kinds=['turtle','fish','shrimp','bird','dragonfly','butterfly','grasshopper'];
const label={turtle:'乌龟',fish:'锦鲤',shrimp:'小虾',bird:'小鸟',dragonfly:'蜻蜓',butterfly:'蝴蝶',grasshopper:'蚂蚱'};
const wet=new Set(['turtle','fish','shrimp']);
const mature={turtle:980,fish:540,shrimp:450,bird:470,dragonfly:400,butterfly:390,grasshopper:430};
const breeding={turtle:1100,fish:520,shrimp:450,bird:810,dragonfly:720,butterfly:630,grasshopper:670};
const capacity={turtle:5,fish:19,shrimp:10,bird:5,dragonfly:7,butterfly:8,grasshopper:6};
const velocity={turtle:6.4,fish:17,shrimp:4,bird:33,dragonfly:20,butterfly:10,grasshopper:2.1};
const beat={turtle:1.8,fish:3.7,shrimp:4.2,bird:6.4,dragonfly:29,butterfly:7.6,grasshopper:1.1};
const scaleBase={turtle:.99,fish:1.01,shrimp:.86,bird:.81,dragonfly:.69,butterfly:.71,grasshopper:.66};
const number=(x,f)=>Number.isFinite(x)?x:f;
// One set of trimmed painted cels is shared by the water and bank renderers.
// The filmstrip is warped in image space, so fins, ears and tails move without
// redrawing their painted edges at desktop resolution every frame.
const paintedAnimals=(()=>{
 const layers=new Map();
 function layer(name){
  if(layers.has(name))return layers.get(name);
  if(typeof Image==='undefined')return null;
  const image=new Image(),entry={image,base:null,frames:new Array(12)};
  layers.set(name,entry);image.decoding='async';
  image.src=globalThis.PondSpriteURLs?.[name]||globalThis.POND_SPRITES?.[name]||'sprites/'+name+'.png';
  return entry;
 }
 function get(name,phase){
  const asset=layer(name);
  if(!asset?.image?.naturalWidth||!asset.image.complete)return null;
  const image=asset.image;
  if(!asset.base){
   const scale=Math.min(1,420/Math.max(image.naturalWidth,image.naturalHeight));
   const base=document.createElement('canvas');
   base.width=Math.max(1,Math.round(image.naturalWidth*scale));base.height=Math.max(1,Math.round(image.naturalHeight*scale));
   const ctx=base.getContext('2d');ctx.imageSmoothingQuality='high';ctx.drawImage(image,0,0,base.width,base.height);
   asset.base=base;
  }
  const phaseIndex=((Math.floor(phase*12/TAU)%12)+12)%12;
  if(asset.frames[phaseIndex])return asset.frames[phaseIndex];
  const base=asset.base,w=base.width,h=base.height,pad=Math.ceil(Math.max(w,h)*(name.startsWith('koi-')?.09:.033))+2;
  const frame=document.createElement('canvas');frame.width=w+pad*2;frame.height=h+pad*2;
  const ctx=frame.getContext('2d'),angle=phaseIndex*TAU/12;
  // Partition into exact destination rows/columns: adjacent strips share edges.
  if(name==='sparrow'){
   const joint=h*.66,fold=(1-Math.cos(angle))*.32;
   const scan=y=>Math.round(y+Math.max(0,joint-y)*fold);
   for(let y=0;y<h;y++){
    const dest=scan(y),span=scan(y+1)-dest;if(span<=0)continue;
    const drift=Math.max(0,1-y/joint)*Math.sin(angle)*w*.034;
    ctx.drawImage(base,0,y,w,1,pad+drift,pad+dest,w,span);
   }
  }else if(name.startsWith('squirrel')||name.startsWith('koi-')){
   for(let x=0;x<w;x++){
    const side=x/(w-1||1),tail=Math.max(0,1-side/.59)**1.65;
    const rise=name.startsWith('koi-')?(Math.sin(angle-3.4*side)*.21+.027*Math.sin(2*angle-5*side))*h*tail:Math.sin(angle+.62*side)*h*(name.endsWith('-run')?.021:.028)*tail;
    ctx.drawImage(base,x,0,1,h,x+pad,pad+rise,1,h);
   }
  }else{
   for(let y=0;y<h;y++){
    const pos=y/(h-1||1);
    let shift;
    if(name.startsWith('turtle')){
     const leg=Math.max(0,(pos-.51)/.49)**1.75;
     shift=name.endsWith('-tucked')?0:Math.sin(angle+2*pos)*w*.025*leg;
    }else{
     const ears=Math.max(0,1-pos/.42)**1.8;
     shift=Math.sin(angle+.22)*w*.022*ears;
    }
    ctx.drawImage(base,0,y,w,1,pad+shift,pad+y,w,1);
   }
  }
  const data={frame,width:w,height:h,pad};
  asset.frames[phaseIndex]=data;return data;
 }
 function draw(c,name,phase,width,anchorX,anchorY){
  const data=get(name,phase);if(!data)return false;
  const k=width/data.width;
  c.drawImage(data.frame,-anchorX*width-data.pad*k,-anchorY*data.height*k-data.pad*k,data.frame.width*k,data.frame.height*k);
  return true;
 }
 return {get,draw};
})();
globalThis.PondAnimalArt=paintedAnimals;
function contactShadow(c,x,y,width,height,strength,ink='35,64,53'){
 c.save();c.translate(x,y);c.scale(width,height);
 const brush=c.createRadialGradient(0,0,.04,0,0,1);
 brush.addColorStop(0,'rgba('+ink+','+strength+')');brush.addColorStop(.56,'rgba('+ink+','+strength*.55+')');brush.addColorStop(1,'rgba('+ink+',0)');
 c.fillStyle=brush;c.fillRect(-1,-1,2,2);c.restore();
}
// Water is composited over the painted animal in the same coordinates as the pond.
// A separate transparent tile keeps the distortion and reflected light inside its silhouette.
let poolTile;
function headCel(data){
 if(data.head)return data.head;
 const crop=document.createElement('canvas');
 crop.width=data.frame.width;crop.height=data.frame.height;
 const p=crop.getContext('2d');
 p.drawImage(data.frame,0,0);p.globalCompositeOperation='destination-in';
 const x=data.pad,y=data.pad,w=data.width,h=data.height;
 const forward=p.createLinearGradient(x+w*.73,0,x+w*.90,0);
 forward.addColorStop(0,'transparent');forward.addColorStop(.62,'rgba(0,0,0,.55)');forward.addColorStop(1,'black');
 p.fillStyle=forward;p.fillRect(0,0,crop.width,crop.height);
 const surface=p.createLinearGradient(0,y+h*.47,0,y+h*.69);
 surface.addColorStop(0,'black');surface.addColorStop(1,'transparent');
 p.fillStyle=surface;p.fillRect(0,0,crop.width,crop.height);
 const crown=document.createElement('canvas');crown.width=crop.width;crown.height=crop.height;
 const cp=crown.getContext('2d');cp.drawImage(data.frame,0,0);cp.globalCompositeOperation='destination-in';
 cp.translate(x+w*.46,y+h*.21);cp.scale(w*.37,h*.21);
 const crest=cp.createRadialGradient(0,0,0,0,0,1);
 crest.addColorStop(0,'rgba(0,0,0,.85)');crest.addColorStop(.56,'rgba(0,0,0,.62)');crest.addColorStop(1,'transparent');
 cp.fillStyle=crest;cp.fillRect(-3,-7,6,14);
 p.globalCompositeOperation='source-over';p.drawImage(crown,0,0);
 data.head=crop;return crop;
}
function waterStroke(c,x,y,s,dir,action,t){
 const pulse=(Math.sin(t*1.6)+1)*.5;
 c.save();c.translate(x,y);c.scale(s*dir,s);
 c.lineWidth=.5;c.strokeStyle='rgba(208,236,223,'+(.16*action)+')';
 c.beginPath();c.moveTo(-9,1.2);c.bezierCurveTo(-13,2.3,-20,2.4,-24,4.4+pulse);
 c.moveTo(-9,-1.5);c.bezierCurveTo(-15,-1.7,-21,-2.5,-27,-4.2-pulse);c.stroke();
 c.lineWidth=.46;c.strokeStyle='rgba(240,244,218,'+(.35*action)+')';
 c.beginPath();c.ellipse(0,0,3.5+pulse,1.1,0,.25,2.18);c.stroke();c.restore();
}
function drawUnderwater(c,w,a,t,s,d){
 const turtle=a.kind==='turtle',closed=turtle&&a.tuck>.15;
 const name=turtle?(closed?'turtle-tucked':'turtle'):['koi-red','koi-gold','koi-ink','koi-red'][a.variant%4];
 const data=paintedAnimals.get(name,a.phase);if(!data)return false;
 const nearFood=a.nibble>0||a.follow>0;
 const idleDepth=.37+.22*Math.sin(a.id*1.93+.3)+.10*Math.sin(t*.16+a.id*.8);
 const depth=clamp(idleDepth-(nearFood?.21:0)+(closed?.28:0),.10,.88);
 const nose=turtle&&!closed?clamp(.4+.55*Math.cos(t*.33+a.id*.42)+(nearFood?.38:0),0,1):0;
 const yaw=Math.cos(a.heading),side=yaw<0?-1:1;
 const drift=Math.sin(t*1.2+a.phase*.13+a.id)*.24*s;
 const x=a.x,y=a.y+drift;
 const near=clamp((d-.46)/.36,0,1),curve=near*near*(3-2*near);
 const sizeInWorld=turtle?Math.min(42,(closed?28:40)*s):Math.min(41,(13.5+23*curve)*size(a));
 const width=sizeInWorld/Math.max(.05,s);
 const k=width/data.width,ax=turtle?(closed?.49:.46):.50,ay=turtle?.57:.52;
 const spriteX=-width*ax-data.pad*k,spriteY=-data.height*k*ay-data.pad*k;
 const spriteW=data.frame.width*k,spriteH=data.frame.height*k;
 const projection=turtle?.59:.70+.16*d;
 const radius=Math.ceil(Math.max(13,s*(width*.7+5))),px=Math.min(4.9,Math.max(1.5,Math.abs(c.getTransform?.().a)||2));
 const sidePx=Math.ceil(2*radius*px);
 if(!poolTile||poolTile.canvas.width<sidePx){
  const tile=document.createElement('canvas');tile.width=tile.height=Math.ceil(sidePx/32)*32;
  poolTile={canvas:tile,ctx:tile.getContext('2d')};
 }
 const g=poolTile.ctx,bx=x-radius,by=y-radius;
 g.setTransform(1,0,0,1,0,0);g.clearRect(0,0,sidePx,sidePx);g.setTransform(px,0,0,px,-bx*px,-by*px);
 function paint(surface){
  g.save();g.translate(x,y);
  if(turtle){
   g.scale(s*side,s);g.rotate(Math.sin(a.heading)*side*.23);g.scale(.83+.17*Math.abs(yaw),projection);
  }else{
   g.scale(s,s*projection);g.rotate(a.heading);if(yaw<0)g.scale(1,-1);
  }
  g.drawImage(surface?headCel(data):data.frame,spriteX,spriteY,spriteW,spriteH);g.restore();
 }
 paint(false);
 g.save();g.globalCompositeOperation='source-atop';
 // Light travelling through blue water cools the pale scales first and mutes their outline.
 const waterTint=w.season==='winter'?'#51849a':w.season==='autumn'?'#547d78':'#247e98';
 g.fillStyle=waterTint;g.globalAlpha=turtle?.16+depth*.18:(.07+depth*.16)*(1-.52*curve);g.fillRect(bx,by,radius*2,radius*2);
 g.fillStyle='#254f57';g.globalAlpha=.03+depth*.12;g.fillRect(bx,by,radius*2,radius*2);
 const plate=w.plate,pw=plate&&(plate.naturalWidth||plate.width),ph=plate&&(plate.naturalHeight||plate.height);
 if(pw&&ph){
  g.globalAlpha=((turtle?.13:.09)+depth*.18+(1-d)*.08)*(turtle?1:1-.41*curve);
  const extent=2*radius,offsetX=.7*Math.sin(t*.57+a.id),offsetY=.75*Math.sin(t*.63);
  g.drawImage(plate,(bx+offsetX)*pw/1600,(by+offsetY)*ph/450,extent*pw/1600,extent*ph/450,bx,by,extent,extent);
 }
 // Broken refraction highlights drift past the swimmer in screen space, independently of its strokes.
 const spacing=5.1+2.4*d,shift=Math.sin(t*.54+x*.026)*1.65;
 const y0=Math.floor((by-shift)/spacing)*spacing+shift;
 g.globalAlpha=(turtle?.17:.14)*(1-depth*.60);g.strokeStyle='#c7ede0';g.lineWidth=.62+.38*d;
 for(let ry=y0;ry<y+radius;ry+=spacing){
  const q=t*.88+ry*.29+x*.013;
  g.beginPath();g.moveTo(bx,ry+Math.sin(q)*1.15);
  g.bezierCurveTo(x-radius*.36,ry+Math.sin(q+.9)*1.9,x+radius*.53,ry+Math.sin(q+2.1)*1.45,x+radius,ry+Math.sin(q+3.2)*1.2);g.stroke();
 }
 g.restore();
 if(nose>.025){
  g.save();g.globalAlpha=nose*.86;paint(true);g.restore();
 }
 g.setTransform(1,0,0,1,0,0);
 const alpha=turtle?.81-.18*depth+.11*nose:(.70+.28*curve)-.20*depth;
 c.save();c.globalAlpha*=alpha;
 c.drawImage(poolTile.canvas,0,0,sidePx,sidePx,bx,by,sidePx/px,sidePx/px);c.restore();
 if(nose>.38){
  const dx=(.5-.04*(1-Math.abs(yaw)))*width*s*side;
  waterStroke(c,x+dx,y+Math.sin(a.heading)*Math.abs(dx)*.21-2.8*s,s,side,nose,t+a.id);
  c.save();c.strokeStyle='rgba(190,224,216,'+(.13*nose)+')';c.lineWidth=.47;
  const age=(t*.23+a.id*.37)%1,rr=sizeInWorld*(.49+age*.23);
  c.beginPath();c.ellipse(x,y+1.4*s,rr,rr*.18,0,.36,2.96);c.stroke();
  c.globalAlpha=.65;c.beginPath();c.ellipse(x,y+1.4*s,rr*1.08,rr*.23,0,3.39,5.95);c.stroke();c.restore();
 }
 return true;
}

const pathMap=new Map();
function shape(c,d,fill,edge,weight=.8){
 let p=pathMap.get(d);if(!p){p=new Path2D(d);pathMap.set(d,p);}
 if(fill){c.fillStyle=fill;c.fill(p);}if(edge){c.strokeStyle=edge;c.lineWidth=weight;c.stroke(p);}
}
function oval(c,x,y,rx,ry,color,angle=0){c.fillStyle=color;c.beginPath();c.ellipse(x,y,rx,ry,angle,0,TAU);c.fill();}
function line(c,points,color,width=.7){c.beginPath();c.moveTo(points[0],points[1]);for(let i=2;i<points.length;i+=2)c.lineTo(points[i],points[i+1]);c.strokeStyle=color;c.lineWidth=width;c.stroke();}
const scutes=[
 ['M-24-4 Q-19-8-15-8 L-10-4 L-9 2 L-15 6 L-24 4 Q-27 1-24-4Z','#879556'],
 ['M-14-8 L-9-13 L-2-12 L3-6 L1 1 L-5 4 L-10 1 L-11-4Z','#9fab64'],
 ['M3-7 L8-12 L15-10 L19-4 L16 2 L9 5 L2 1Z','#b1ad68'],
 ['M19-4 L23-7 Q28-4 27 1 L23 7 L17 6 L16 2Z','#93924e'],
 ['M-24-6 Q-21-14-12-16 L-10-14 L-15-9Z','#b2ad68'],
 ['M-10-16 Q-3-20 5-17 L8-13 L3-8 L-2-13 L-8-13Z','#bdba73'],
 ['M8-16 Q18-16 23-9 L19-5 L16-11 L9-13Z','#a3a35b'],
 ['M-23 5 L-15 7 L-11 12 L-12 16 Q-21 14-24 9Z','#78894e'],
 ['M-14 7 L-9 3 L-5 5 L1 2 L7 6 L4 12 L-4 16 L-10 12Z','#879453'],
 ['M5 13 L9 6 L16 3 L17 7 L22 9 Q18 16 8 17Z','#939450']
];
function leg(c,x,y,fore,side,swing,tuck){
 c.save();c.translate(x-tuck*(fore?2:-2),y*(1-.25*tuck));c.scale(1,side);
 c.rotate((fore?-.37:.32)+swing*(fore?.43:.33));c.scale(1-.54*tuck,1-.51*tuck);
 const color=side<0?'#607855':'#819363';
 if(fore){
  shape(c,'M-2-3 Q4-5 9 0 Q13 4 17 5 Q19 6 18 9 Q16 12 12 11 Q8 10 5 8 Q1 8-3 4Z',color,'#425948',1);
  shape(c,'M2-1 Q7-1 10 4 Q13 6 16 6 M5 4 Q9 5 11 8',null,'#d3bf7e',.85);
  line(c,[15,9,18.5,11],'#ded0a2',.8);line(c,[16,8,20,9],'#d7c995',.75);line(c,[15.7,7,19.3,7.7],'#d1c392',.65);
 }else{
  shape(c,'M1-3 Q-4-6-9-1 L-15 4 Q-18 6-16 8 Q-12 11-8 8 L-2 5 Q2 3 1-3Z',color,'#445b49',.95);
  shape(c,'M-2-1 Q-8 0-12 5 M-12 6 L-15 7',null,'#c4b579',.8);
  line(c,[-14,6,-18,7.8],'#d4c79b',.75);line(c,[-15,5,-18,5.5],'#d4c79b',.65);
 }
 c.restore();
}
function turtle(c,a,t){
 const tuck=Math.sin(Math.min(1,a.tuck/.55)*Math.PI/2),s=Math.sin(a.phase);
 c.save();c.translate(-24,2);c.rotate(Math.sin(a.phase*.57)*.11);
 shape(c,'M3-4 Q-6-2-12 2 Q-17 5-21 3 Q-13 9-5 6 L3 4Z','#839063','#4b634f',.95);c.restore();
 for(const side of [-1,1]){leg(c,-17,side*11,false,side,s*side,tuck);leg(c,16,side*12,true,side,-s*side,tuck);}
 c.save();c.translate(28-17*tuck,-.65+Math.sin(t*1.23+a.id)*.36);c.rotate(Math.sin(a.phase*.4)*.07+a.look*.11);
 shape(c,'M-9-5 Q1-5 5-9 Q12-12 18-7 Q22-4 23 0 Q23 5 18 7 Q12 10 6 7 Q2 5-9 8Z','#89976b','#455e4b',1.05);
 shape(c,'M4 4 Q11 8 21 2 Q19 8 13 8 Q6 8 2 5Z','#c3bd86');
 shape(c,'M-4-2 Q2-1 8-5 Q14-8 20-4 M-1 4 Q4 5 10 2',null,'#dfcb84',1.1);
 shape(c,'M-1 1 Q3 2 9-1',null,'#d9a568',1.6);oval(c,15,-4.1,1.85,1.46,'#2d423c');
 oval(c,15.5,-4.6,.54,.45,'#f9e1ad');oval(c,21.4,-.6,.68,.44,'#455d4e');shape(c,'M15 3 Q18 4 21.5 2',null,'#506350',.66);c.restore();
 shape(c,'M-32 1 C-32-9-27-17-16-20 C-8-23 5-23 16-19 C26-15 32-7 31 2 C30 13 18 21 3 22 C-14 24-30 17-32 5Z','#6b794d','#405743',1.4);
 shape(c,'M-28-1 C-26-11-20-16-10-18 C2-21 15-18 23-11 C33-1 26 11 17 16 C7 21-7 20-17 16 C-23 13-29 7-28-1Z','#919958','#d4c88a',1.35);
 for(const [d,col] of scutes)shape(c,d,col,'#687649',.88);
 for(let i=0;i<27;i++){const rad=i*TAU/27,x=-.8+29.8*Math.cos(rad),y=19.3*Math.sin(rad);line(c,[x,y,x+1.9*Math.cos(rad),y+1.5*Math.sin(rad)],i<13?'#597248':'#dad08e',.86);}
 shape(c,'M-19-4 Q-15-6-13-3 M-7-8 Q-4-11-1-8 M5-4 Q10-9 13-6 M-11 8 Q-6 7-3 9 M7 11 Q11 8 14 8 M-4-15 Q2-16 5-14',null,'#d4c585',.72);
 shape(c,'M-27-7 Q-21-15-14-17 M-8-19 Q2-21 10-18',null,'#e7d69e',.95);
 shape(c,'M-25 11 Q-17 20-6 21 M13 20 Q23 16 28 9',null,'#536945',.9);
}
const koiColors=[['#f1dfbb','#d17451','#a85643','#f8e8cc','#c69f73'],['#edbd72','#bd794d','#9b6b49','#efd9a1','#c49b63'],['#d4d7c2','#849790','#526b6b','#e8e6c9','#a0aa94'],['#e8cca4','#bf6c50','#9c5644','#eadabc','#bd9a70']];
function koi(c,a){
 const p=koiColors[a.variant%4],s=Math.sin(a.phase)*3.8;
 c.save();c.translate(-16,0);c.rotate(s*.045);
 shape(c,'M2-2 Q-4-2-8-4 Q-14-8-20-9 Q-18-3-12 0 Q-15 2-20 5 Q-13 6-7 4 Q-1 2 2 2Z',p[3],p[4],.65);
 shape(c,'M-4 0 Q-12-2-16-5 M-5 1 Q-10 1-15 4',null,p[4],.52);c.restore();
 for(const side of [-1,1]){c.save();c.translate(8,side*3);c.scale(1,side);c.rotate(Math.sin(a.phase+.45)*.13);
 shape(c,'M0-1 Q-6 1-10 8 Q-9 11-5 9 Q0 7 3 2Z',p[3],p[4],.61);shape(c,'M0 2 Q-3 4-7 8 M-1 1 Q-5 3-8 6',null,p[4],.42);c.restore();}
 c.beginPath();c.moveTo(23,0);c.bezierCurveTo(23,-3,17,-6.6,10,-6.9);c.bezierCurveTo(-2,-8.5,-10,-3.3+s*.2,-19,-1.7+s*.60);c.quadraticCurveTo(-23,s,-20,1.8+s*.6);c.bezierCurveTo(-9,2.8+s*.2,-2,7.5,10,6.7);c.bezierCurveTo(16,6.2,23,3,23,0);c.closePath();const body=c.createLinearGradient(0,-7,0,7);
 body.addColorStop(0,p[4]);body.addColorStop(.24,p[0]);body.addColorStop(.53,p[3]);body.addColorStop(.73,p[0]);body.addColorStop(1,p[4]);
 c.fillStyle=body;c.fill();c.strokeStyle=p[4];c.lineWidth=.72;c.stroke();
 c.save();c.clip();
 if(a.variant!==2){
 shape(c,'M9-8 Q13-6 12-3 Q11-1 14 1 Q17 3 15 7 L6 9 Q8 5 6 2 Q4-1 7-3 Q9-5 5-8Z',p[1]);
 shape(c,'M-8-7 Q-1-6 1-3 Q3 1 0 3 Q-2 4-2 7 L-8 4 Q-5 1-8 0 Q-12-2-13-4Z',p[1]);
 if(!a.variant)shape(c,'M16-6 Q22-5 22-2 Q19-1 16-3Z',p[2]);shape(c,'M-18-3 Q-14-3-13 0 Q-15 3-18 2Z',p[2]);
 }else shape(c,'M-17-1 Q-10-4 2-4 Q10-5 17-2 Q13-1 10 0 Q2-1-2 0 Q-8 2-13 1Z',p[1]);
 const light=Math.sin(a.phase*.32+a.id)*14;
 c.save();c.translate(light,0);
 shape(c,'M-19 9 Q-9 3-8-1 T1-9 M-9 9 Q1 4 4 3 T14-8',null,'rgba(213,236,217,.42)',1.4);
 c.restore();
 shape(c,'M-9-2 Q0-6 8-5 M14-4 Q18-3 21-1',null,p[3],.75);
 for(const x of [-3,0,3,6,9]){line(c,[x,2.6,x+1,2],p[4],.5);line(c,[x+1,-2,x+1.8,-2.5],p[3],.46);}c.restore();
 shape(c,'M-7-.4 Q-1-3 7-2.3 Q4 0-5 1Z',p[1],p[4],.42);shape(c,'M14-4 Q12 .5 14.5 4',null,p[4],.65);
 oval(c,18.6,-3.3,1,.85,'#38524b');oval(c,18.7,3,.7,.55,'#617564');shape(c,'M21.3 1.5 Q24 3 25 2.5 M21-1.4 Q23-3 25-2.8',null,p[4],.5);
}
function shrimp(c){
 shape(c,'M10-1 Q8-5 4-4 Q-4-6-9-2 Q-13 1-13 5 Q-10 4-8 2 Q-5 1-2 2 Q3 5 8 2 L13 0Z','#b1a27e','#788773',.7);
 for(let x=-8;x<=4;x+=3){line(c,[x,-2,x+1,1],'#7e8d76',.5);line(c,[x+1,2,x,4.6,x+1,5],'#91a083',.5);}
 shape(c,'M9-1 Q16-6 22-3 M8-2 Q14-7 18-7 M-12 4 Q-15 4-15 7 L-11 6',null,'#b4ac8f',.55);oval(c,8.3,-2.4,.94,.72,'#4c6254');
}
const birds=[['#568a8a','#486b75','#d89e69','#deceaa'],['#80927e','#5e7669','#d5b486','#e2d3ae'],['#617588','#505f6a','#c8967c','#ddc9ae']];
function bird(c,a){
 const p=birds[a.variant%3],beat=Math.sin(a.phase);
 if(!a.landed){c.save();c.translate(-.4,-2);c.rotate(-.46+beat*.69);shape(c,'M1 2 C-2-1-5-8-10-15 Q-14-20-20-22 Q-20-18-16-13 Q-14-9-11-8 Q-13-9-15-8 Q-11-3-6-1Z',p[1],'#4b625e',.65);c.restore();}
 shape(c,'M-4-.5 Q-13-1-19-5 L-15-.5 L-19 0 Q-13 2-6 3Z',p[1],'#4c6561',.6);
 shape(c,'M-10 1 Q-7-4-2-4 Q3-4 5-9 Q8-12 12-9 Q15-8 14-4 Q14 .5 9 3 Q4 9-3 7 Q-8 6-10 1Z',p[0],'#4b625e',.75);
 shape(c,'M-7 4 Q-1 5 3 1 Q8 2 10-3 Q14-4 13-1 Q6 9-2 7Z',p[2]);
 shape(c,'M7-4 Q10-1 13-4 Q11 .3 7 1Z',p[3]);shape(c,'M13-7 L22-5 L14-4Z','#53635b');
 if(a.landed){shape(c,'M2-3 Q-3-4-10-1 L-13 1 Q-9 3-6 3 Q-1 3 3-.5Z',p[1],'#4e6864',.6);
 shape(c,'M-.5-2 Q-4-.5-10 0 M-1 .3 Q-5 2-8 2',null,'#9dab9b',.6);shape(c,'M-3 6 L-4 9 L-7 9 M2 6 L3 9 L6 9 M3 9 L1 10',null,'#7a6c54',.64);
 }else{c.save();c.translate(.4,0);c.rotate(-.13+beat*.85);shape(c,'M4 1 C-4 2-5 6-11 12 Q-15 17-20 17 Q-18 13-16 9 L-19 11 Q-15 4-10 1 Q-6-3 0-3Z',p[1],'#4c6561',.7);shape(c,'M-3 1 Q-9 4-15 12 M-4 3 Q-7 8-12 12',null,'#9aafa0',.7);c.restore();}
 oval(c,11.5,-6.6,1.13,.98,'#354b48');oval(c,11.8,-6.95,.33,.3,'#faf0cb');
}
function dragonfly(c,a){
 const w=.46+Math.abs(Math.sin(a.phase))*.54;
 for(const s of [-1,1]){c.save();c.scale(1,s*w);
 shape(c,'M1 0 Q-4-4-11-11 Q-13-15-9-14 Q-2-11 3-1Z','rgba(226,238,216,.78)','#859e95',.58);
 shape(c,'M0 1 Q-6-1-15-6 Q-17-9-14-10 Q-7-9 1-2Z','rgba(222,236,214,.69)','#91a49a',.55);
 shape(c,'M2-1 L-9-12 M0-1 L-13-8',null,'#aab9aa',.45);c.restore();}
 shape(c,'M2 0 Q-4 1-16 0 L-18-1 Q-8-2 1-2Z',a.variant%2?'#c48a60':'#699c99','#617e70',.49);
 for(const x of [-4,-7,-10,-13])line(c,[x,-1.6,x,-.12],'#c8ba96',.59);oval(c,2,-.6,3,2.1,'#658a7c');oval(c,5.1,-.6,2,2,'#587b71');
}
function butterfly(c,a){
 const flap=.27+Math.abs(Math.sin(a.phase))*.73,col=a.variant%2?'#e8a270':'#f1ca78';
 for(const side of [-1,1]){c.save();c.scale(1,side*flap);
 shape(c,'M1 0 C3-6 10-14 14-14 Q17-9 13-5 Q9-1 2 1Z',col,'#837756',.8);
 shape(c,'M1 0 Q-2-6-7-7 Q-10-4-7 0 Q-5 3 1 1Z',col,'#897956',.75);
 shape(c,'M12-13 Q15-15 15-12 L14-8 L12-9 L11-8 L10-10Z','#827553');
 shape(c,'M2 0 Q8-7 12-10 M3-1 L10-4 M-1 0 L-6-4',null,'#b88f5b',.54);oval(c,12.4,-11,.95,.61,'#ffe9b0');c.restore();}
 line(c,[-5,.5,3,-.5,5,-1],'#6b644b',1.18);
 shape(c,'M4-1 Q5-3 7-3 M4 0 Q7 .5 7 1',null,'#797051',.52);
}
function grasshopper(c){shape(c,'M-11 0 Q-3-5 5-3 Q8-5 10-2 Q12 1 8 2 Q0 3-10 1Z','#99a56c','#718458',.63);shape(c,'M-9 0 L2-3 L5-1 L-8 1Z','#b8b579');shape(c,'M0 1 L-5 6 L-10 6 M1 0 L-3-4 L-8 4 M7 1 L9 4 L12 4 M9-3 L15-7 M8-3 L11-8',null,'#718858',.76);oval(c,8.5,-2,.72,.68,'#465b48');}
const render={turtle,fish:koi,shrimp,bird,dragonfly,butterfly,grasshopper};
const size=a=>scaleBase[a.kind]*a.size*(.49+.51*Math.min(1,Math.sqrt(Math.max(0,a.age)/mature[a.kind])));
function create(options={}){
 const saved=options.saved?.version===1?options.saved:null;
 let rng=(number(saved?.rng,number(options.seed,0x8250b74))>>>0)||107,serial=0,elapsed=number(saved?.elapsed,0),fed=number(saved?.fed,0),hitId=-1,ring=0;
 function rand(){rng=(Math.imul(rng,1664525)+1013904223)>>>0;return rng/4294967296;}
 const between=(a,b)=>a+(b-a)*rand(),animals=[],brood={},births={};
 function spawn(kind,x,y,baby=false){const a={kind,id:++serial,x,y,tx:x,ty:y,baseY:y,heading:between(-Math.PI,Math.PI),age:baby?0:between(.92,1.9)*mature[kind],size:between(.87,1.12),variant:Math.floor(rand()*4),phase:between(0,TAU),tuck:0,look:0,timer:0,speed:0,energy:0,cooldown:0,nibble:0,interest:0,follow:0,feedX:x,feedY:y,landed:false,targetPerch:false,perch:0,hop:0,validated:false,sex:serial%2?'f':'m'};animals.push(a);return a;}
 const initial={turtle:[[1241,381],[1114,284]],fish:[[905,400],[998,415],[761,306],[471,287],[526,296],[843,311],[920,325],[1063,287],[661,294]],shrimp:[[408,352],[435,348],[976,374],[1164,352]],bird:[[136,275],[1222,88]],dragonfly:[[560,267],[1153,287],[814,275]],butterfly:[[179,253],[1419,205],[128,238]],grasshopper:[[141,347],[1472,302]]};
 for(const k of kinds){brood[k]=breeding[k]*between(.48,.82);births[k]=0;}
 if(saved&&Array.isArray(saved.animals)){
  for(const v of saved.animals.slice(0,90)){if(!v||!kinds.includes(v.kind)||!Number.isFinite(v.x)||!Number.isFinite(v.y))continue;
   const a=spawn(v.kind,clamp(v.x,8,1592),clamp(v.y,12,440));for(const k of ['id','age','phase','heading','tx','ty','energy','baseY','size','variant','timer','speed','perch'])if(Number.isFinite(v[k]))a[k]=v[k];
   a.sex=v.sex==='m'?'m':'f';a.landed=!!v.landed;a.targetPerch=!!v.targetPerch;a.size=clamp(a.size,.75,1.2);a.age=clamp(a.age,0,1e9);a.variant=Math.abs(Math.floor(a.variant))%4;serial=Math.max(serial,a.id);
  }
  for(const k of kinds){brood[k]=clamp(number(saved.brood?.[k],breeding[k]),0,breeding[k]*1.2);births[k]=Math.max(0,number(saved.births?.[k],0));}
  const away=clamp((Date.now()-number(saved.savedAt,Date.now()))/1000,0,36*3600);for(const a of animals)a.age+=away;elapsed+=away;rng=(number(saved.rng,rng)>>>0)||107;
 }
 if(!animals.length){for(const k of kinds)for(const [x,y] of initial[k])spawn(k,x,y);
  animals[0].age=1560;animals[0].size=1.12;animals[0].heading=3;animals[1].age=245;animals[1].size=.84;animals[1].heading=2.38;
  animals.find(a=>a.kind==='bird').startOnPerch=true;
  animals.filter(a=>a.kind==='fish').forEach((a,i)=>{a.heading=i<2?2.78:i%3===0?-.62:2.6+(i%4)*.22;a.age=i>=2&&i%3===0?310:770;a.variant=[0,3,1,2,1,0,3,0,2][i];});
 }
 function water(w,x,y){if(x<20||x>1580||y<112||y>441)return false;return typeof w.water==='function'?!!w.water(x,y):y>=220&&y<=415;}
 function bank(w,x){return typeof w.waterY==='function'?clamp(number(w.waterY(x),210),90,400):210;}
 function waterPoint(a,w,wide){for(let i=0;i<40;i++){const local=!wide&&i<25,span=a.kind==='turtle'?150:a.kind==='shrimp'?50:175;const x=local?clamp(a.x+between(-span,span),25,1575):between(50,1550),y=local?clamp(a.y+between(-50,50),135,427):between(194,415);if(water(w,x,y))return {x,y};}return {x:a.x,y:a.y};}
 function goal(a,w){
  a.targetPerch=false;
  if(wet.has(a.kind)){const p=waterPoint(a,w,false);a.tx=p.x;a.ty=p.y;a.timer=between(4,a.kind==='turtle'?17:11);return;}
  const ps=w.perches||[];if(a.kind==='bird'&&ps.length&&rand()<.58){const p=ps[Math.floor(rand()*ps.length)],x=p.x??p[0],y=p.y??p[1];if(Number.isFinite(x)&&Number.isFinite(y)){a.tx=x;a.ty=y-3*size(a);a.targetPerch=true;a.timer=60;return;}}
  const span=a.kind==='bird'?420:a.kind==='grasshopper'?32:84;a.tx=clamp(a.x+between(-span,span),24,1576);
  if(a.kind==='bird'){a.ty=clamp(a.y+between(-60,52),35,bank(w,a.tx)-12);a.timer=between(6,14);}
  else if(a.kind==='dragonfly'){a.ty=clamp(bank(w,a.tx)+between(-10,65),80,355);a.timer=between(1.5,4);}
  else if(a.kind==='butterfly'){a.ty=clamp(a.baseY+between(-44,27),78,378);a.timer=between(2.3,6.4);}
  else{a.ty=clamp(a.baseY+between(-4,4),110,425);if(water(w,a.tx,a.ty))a.ty=bank(w,a.tx)-4;a.timer=between(3,9);}
 }
 function grow(seconds,w){
  elapsed+=seconds;for(const a of animals)a.age+=seconds*(1+Math.min(.35,a.energy*.04));
  for(const k of kinds){
   const group=animals.filter(a=>a.kind===k);if(group.length>=capacity[k]||w.season==='winter'&&k!=='shrimp')continue;
   const adults=group.filter(a=>a.age>=mature[k]);if(!adults.some(a=>a.sex==='m')||!adults.some(a=>a.sex==='f'))continue;
   brood[k]-=seconds*(w.season==='spring'?1.4:1)*(1+Math.min(.35,group.reduce((n,a)=>n+a.energy,0)*.025));if(brood[k]>0)continue;
   const mom=adults[Math.floor(rand()*adults.length)],a=spawn(k,mom.x,mom.y,true);a.heading=mom.heading+between(-.42,.42);a.tx=mom.tx;a.ty=mom.ty;a.timer=1.8;
   births[k]++;brood[k]=breeding[k]*between(.87,1.15);
  }
 }
 function advanceDays(days,w={}){let seconds=clamp(number(days,0),0,180)*60;while(seconds>0){const part=Math.min(60,seconds);grow(part,w);seconds-=part;}}
 function feed(x,y,w={}){if(!water(w,x,y))return;for(const a of animals)if(a.kind==='turtle'){a.feedX=x;a.feedY=y;a.follow=46;a.look=1;}}
 function nearest(a,list){let found=null,distance=Infinity;for(const f of list){if(!f||!Number.isFinite(f.x)||!Number.isFinite(f.y)||number(f.life,1)<=0)continue;
  const d=Math.hypot(a.x-f.x,(a.y-f.y)*1.4);if(d<distance){distance=d;found=f;}}return found;}
 function step(dt,w={}){
  dt=clamp(number(dt,0),0,.17);if(dt<=0)return;const t=number(w.time,elapsed),food=Array.isArray(w.food)?w.food:[];
  grow(dt*clamp(number(w.timeScale,1),0,240),w);ring=Math.max(0,ring-dt);
  for(const a of animals){const aquatic=wet.has(a.kind),k=a.kind;
   if(!a.validated){if(aquatic&&!water(w,a.x,a.y)){const p=waterPoint(a,w,true);a.x=p.x;a.y=p.y;}if(k==='grasshopper'&&water(w,a.x,a.y)){a.y=bank(w,a.x)-3;a.baseY=a.y;}a.validated=!aquatic||water(w,a.x,a.y);}
   a.timer-=dt;for(const key of ['tuck','nibble','interest','cooldown','follow'])a[key]=Math.max(0,a[key]-dt);a.look=Math.max(0,a.look-dt*.48);a.hop=Math.max(0,a.hop-dt*1.6);
   if(a.startOnPerch&&w.perches?.length){
    const p=w.perches[0];a.x=p.x??p[0];a.y=(p.y??p[1])-3*size(a);
    a.landed=true;a.perch=18;a.startOnPerch=false;a.heading=0;
   }
   if(a.landed){a.perch-=dt;a.phase+=dt;if(a.perch>0)continue;a.landed=false;a.targetPerch=false;a.tx=clamp(a.x+between(-160,160),24,1576);a.ty=Math.max(44,a.y-45);a.timer=4;}
   if(a.timer<=0||!a.targetPerch&&Math.hypot(a.tx-a.x,a.ty-a.y)<6)goal(a,w);
   const meal=aquatic&&k!=='shrimp'&&!a.cooldown?nearest(a,food):null;let tx=a.tx,ty=a.ty;
   if(meal&&water(w,meal.x,meal.y)){tx=meal.x;ty=meal.y;if(k==='turtle'){a.feedX=tx;a.feedY=ty;a.follow=46;}
    if(Math.hypot(a.x-tx,a.y-ty)<(k==='turtle'?14:10)){a.nibble=1.1;a.cooldown=3;a.follow=0;a.energy=clamp(a.energy+.75,0,8);fed++;if(!Object.isFrozen(meal))meal.life=0;}
   }else if(a.follow){tx=a.feedX;ty=a.feedY;if(Math.hypot(a.x-tx,a.y-ty)<14){a.follow=0;a.look=1;}}
   if(k==='butterfly'||k==='dragonfly'){ty+=Math.sin(t*(k==='butterfly'?2.8:1.9)+a.id)*5;tx+=Math.cos(t*1.7+a.id)*6;}
   if(k==='fish'&&!meal&&a.interest<.1){
    let neighbor=null,best=95;
    for(const b of animals){
     if(b.kind!=='fish'||a===b)continue;
     const gap=Math.hypot(a.x-b.x,(a.y-b.y)*1.55);
     if(gap<best){neighbor=b;best=gap;}
    }
    if(neighbor){
     const desiredGap=14*size(a),separation=Math.max(0,(desiredGap-best)/desiredGap);
     const px=neighbor.x+Math.cos(neighbor.heading)*25,py=neighbor.y+Math.sin(neighbor.heading)*14;
     tx=tx*.76+px*.24+(a.x-neighbor.x)*separation*6;
     ty=ty*.76+py*.24+(a.y-neighbor.y)*separation*6;
    }
   }
   const desired=Math.atan2((ty-a.y)*1.4,tx-a.x),turn=(k==='turtle'?1.1:k==='fish'?1.85:2.7)*(meal||a.follow?2.1:1);
   a.heading+=clamp(Math.atan2(Math.sin(desired-a.heading),Math.cos(desired-a.heading)),-turn*dt,turn*dt);
   let v=velocity[k]*(.72+.23*(1+Math.sin(a.phase*.23+a.id)))*(w.season==='winter'&&aquatic?.64:1);
   if(k==='turtle'&&a.tuck>0)v*=.06;if(meal||a.follow)v*=k==='turtle'?4.2:2.05;if(a.interest>1&&k!=='turtle')v*=1.8;if(k==='grasshopper')v*=a.hop>0?18:.32;
   a.speed+=(v-a.speed)*Math.min(1,dt*2.8);
   const nx=a.x+Math.cos(a.heading)*a.speed*dt,ny=a.y+Math.sin(a.heading)*a.speed*.71*dt;
   if(k==='grasshopper'?!water(w,nx,ny):!aquatic||water(w,nx,ny)){a.x=clamp(nx,12,1588);a.y=clamp(ny,16,435);}else{goal(a,w);a.heading=Math.atan2((a.ty-a.y)*1.4,a.tx-a.x);}
   if(k==='bird'&&a.targetPerch&&Math.hypot(a.x-a.tx,a.y-a.ty)<7){a.x=a.tx;a.y=a.ty;a.landed=true;a.targetPerch=false;a.speed=0;a.perch=between(3.5,10);}
   if(k==='grasshopper'&&!a.hop&&rand()<dt*.1)a.hop=1;
   const cadence=k==='fish'?.75+.26*Math.sin(a.id*2.6)+.10*Math.sin(t*.41+a.id):1;
   a.phase+=dt*beat[k]*cadence*(k==='turtle'&&a.tuck>0?.12:meal?1.45:1);
  }
 }
 function draw(c,w={}){
  const t=number(w.time,elapsed),level=a=>wet.has(a.kind)?a.kind==='turtle'?1:0:2;
  const ordered=animals.slice().sort((a,b)=>level(a)-level(b)||a.y-b.y);
  for(const a of ordered){
   const k=a.kind,aquatic=wet.has(k),turt=k==='turtle',fish=k==='fish';
   if(aquatic&&!water(w,a.x,a.y)||(w.season==='winter'||w.weather==='storm')&&['butterfly','dragonfly','grasshopper'].includes(k))continue;
   let y=a.y;
   if(!aquatic&&!a.landed){
    if(k==='bird')y+=Math.sin(a.phase*.37)*2;
    if(k==='butterfly')y+=Math.sin(a.phase*.43)*2.2;
    if(k==='grasshopper')y-=Math.sin(a.hop*Math.PI)*8;
   }
   c.save();c.lineJoin='round';c.lineCap='round';
   if(aquatic){
    if(w.waterPath)c.clip(w.waterPath);
    const d=clamp((y-bank(w,a.x))/(445-bank(w,a.x)),0,1);
    const perspective=.27+.81*Math.sqrt(d);
    const s=size(a)*perspective;
    contactShadow(c,a.x-1.8*s,y+(turt?2.6:3.4)*s,(turt?18:fish?15:5)*s,(turt?4.0:fish?2.6:1.2)*s,turt?.19:fish?.16:.06,'19,59,69');
    if(a.nibble>.05||a.id===hitId&&ring>0){
     const remain=a.nibble>.05?a.nibble/1.1:ring/2;
     c.strokeStyle='rgba(226,239,209,'+(.51*remain)+')';c.lineWidth=.7;
     c.beginPath();c.ellipse(a.x,y,(14+26*(1-remain))*s,(3.3+7.5*(1-remain))*s,0,.09,TAU-.51);c.stroke();
    }
    if((turt||fish)&&drawUnderwater(c,w,a,t,s,d)){c.restore();continue;}
    c.translate(a.x,y);c.scale(s,s*(fish?.46+.23*d:.33+.26*d));c.rotate(a.heading);
    c.globalAlpha*=turt?.49:fish?.36+.19*d:.23+.18*d;
   }else{
    const s=size(a)*(k==='bird'?(a.landed?.37:a.y<154?.22:.34):k==='dragonfly'?.55:k==='butterfly'?.62:.6);
    c.translate(a.x,y);
    if(k==='bird'||k==='grasshopper'){c.scale(Math.cos(a.heading)<0?-s:s,s);c.rotate(a.landed?0:Math.sin(a.heading)*.28);}
    else{c.scale(s,s);if(k==='butterfly'){c.rotate(-.38+Math.sin(a.phase*.16)*.32);if(Math.cos(a.heading)<0)c.scale(-1,1);}else c.rotate(a.heading);}
   }
   if(k==='bird'&&!a.landed&&paintedAnimals.draw(c,'sparrow',a.phase,37,.48,.80)){c.restore();continue;}
   render[k](c,a,t);c.restore();
  }
 }
 function tap(x,y,w={}){
  let hit=null,best=1;for(const a of animals){if(wet.has(a.kind)&&!water(w,a.x,a.y))continue;const wetScale=wet.has(a.kind)?.27+.81*Math.sqrt(clamp((a.y-bank(w,a.x))/(445-bank(w,a.x)),0,1)):1;
   const r=(a.kind==='turtle'?39:a.kind==='fish'?21:a.kind==='bird'?16:12)*size(a)*wetScale,d=Math.hypot(x-a.x,(y-a.y)*(wet.has(a.kind)?1.4:1))/Math.max(10,r);if(d<best){best=d;hit=a;}}
  if(!hit)return '';hitId=hit.id;ring=2;hit.look=1;
  if(hit.kind==='turtle'){hit.tuck=2.15;hit.speed*=.22;return hit.age<mature.turtle*.68?'小龟把头缩进了龟壳。':'乌龟缩了缩头，过一会儿又探了出来。';}
  hit.heading=Math.atan2((hit.y-y+.2)*1.4,hit.x-x+.2);hit.tx=clamp(hit.x+(x<hit.x?1:-1)*70,25,1575);hit.ty=clamp(hit.y+(hit.kind==='bird'?-35:Math.sin(hit.heading)*32),35,420);hit.interest=2.6;hit.timer=2.5;hit.landed=false;hit.targetPerch=false;if(hit.kind==='grasshopper')hit.hop=1;
  return {fish:'锦鲤摆了摆尾巴。',shrimp:'小虾轻轻一闪，退回了浅水。',bird:'小鸟振翅飞开了。',dragonfly:'蜻蜓换了个方向。',butterfly:'蝴蝶振起了双翅。',grasshopper:'蚂蚱从草间跳了起来。'}[hit.kind];
 }
 function save(){return {version:1,savedAt:Date.now(),rng,elapsed,fed,brood:{...brood},births:{...births},animals:animals.map(a=>({id:a.id,kind:a.kind,x:a.x,y:a.y,tx:a.tx,ty:a.ty,age:a.age,variant:a.variant,size:a.size,baseY:a.baseY,phase:a.phase,heading:a.heading,sex:a.sex,energy:a.energy,timer:a.timer,speed:a.speed,landed:a.landed,perch:a.perch,targetPerch:a.targetPerch}))};}
 function summary(){const counts={},young={};for(const k of kinds){counts[k]=0;young[k]=0;}for(const a of animals){counts[a.kind]++;if(a.age<mature[a.kind])young[a.kind]++;}return {counts,young,births:{...births},fed,elapsed,turtles:animals.filter(a=>a.kind==='turtle').map(a=>({id:a.id,x:a.x,y:a.y,age:a.age,ageDays:a.age/60,adult:a.age>=mature.turtle,scale:size(a),tucked:a.tuck>0,feeding:a.nibble>0}))};}
 return {step,draw,tap,feed,advanceDays,save,summary};
}
const api=Object.freeze({create,names:Object.freeze(label)});if(typeof window!=='undefined')window.PondWildlife=api;if(typeof module!=='undefined')module.exports=api;
})();
