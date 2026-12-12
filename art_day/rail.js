(function railModule() {
'use strict';
const tau=Math.PI*2;
const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
const num=(v,d)=>Number.isFinite(v)?v:d;
const defaultRoute=[[0,177],[430,174],[810,173],[1190,170],[1600,170]];
const lines=[
 {key:'blue',label:'海蓝通勤列车',body:'#c9d4c8',upper:'#e6e1c3',lower:'#527c92',stripe:'#80a6a9',roof:'#87918b',glass:'#698b91',length:87,height:23,speed:67,cars:2},
 {key:'green',label:'青叶普通列车',body:'#6b947d',upper:'#e7d8ac',lower:'#537c69',stripe:'#bcab75',roof:'#7a8981',glass:'#72979a',length:96,height:24,speed:58,cars:2},
 {key:'red',label:'朱红乡间支线',body:'#c3765d',upper:'#c9755d',lower:'#ab584c',stripe:'#dbc394',roof:'#838780',glass:'#789298',length:97,height:24,speed:51,cars:1}
];
const ink='#495e58',routeCache=new WeakMap(),maskCache=new WeakMap(),negativeCache=new WeakMap();
function route(points){
 points=Array.isArray(points)&&points.length>=2?points:defaultRoute;
 if(routeCache.has(points))return routeCache.get(points);
 const nodes=points.map(p=>Array.isArray(p)?p:[p.x,p.y]).filter(p=>p.every(Number.isFinite)),segments=[];
 let length=0;
 for(let i=1;i<nodes.length;i++){const [x,y]=nodes[i-1],dx=nodes[i][0]-x,dy=nodes[i][1]-y,n=Math.hypot(dx,dy);if(n>.01){segments.push({x,y,ux:dx/n,uy:dy/n,d:length,end:length+n});length+=n;}}
 if(!segments.length)return route(defaultRoute);
 function point(s){const a=s<0?segments[0]:segments.find(a=>s<=a.end)||segments[segments.length-1];return {x:a.x+(s-a.d)*a.ux,y:a.y+(s-a.d)*a.uy};}
 let clip=null;
 function corridor(){if(clip)return clip;clip=new Path2D();for(const sign of [-1,1])for(let j=0;j<nodes.length;j++){const i=sign===-1?j:nodes.length-1-j,n=nodes[i],a=segments[Math.min(i,segments.length-1)],x=n[0]+sign*a.uy*450,y=n[1]-sign*a.ux*450;if(sign===-1&&!j)clip.moveTo(x,y);else clip.lineTo(x,y);}clip.closePath();return clip;}
 const result={length,point,corridor};routeCache.set(points,result);return result;
}
function cfg(world={}){
 const r=world.rail||{},cross=r.crossing||(r.path?null:{x:1185,y:171});
 return {route:route(r.path),scale:clamp(num(r.scale,1.18),.25,3.2),gap:clamp(num(r.gap,11),.5,360),speed:clamp(num(r.speed,1),.1,8),first:clamp(num(r.firstFrontFraction,.625),0,1),cross:Array.isArray(cross)?{x:cross[0],y:cross[1]}:cross,clip:r.clip,occluders:r.occluders||[],reflection:r.reflection,water:world.waterPath};
}
function pathShape(p){
 if(!Array.isArray(p))return p;if(maskCache.has(p))return maskCache.get(p);
 const out=new Path2D();p.forEach((q,i)=>{const v=Array.isArray(q)?q:[q.x,q.y];if(i)out.lineTo(v[0],v[1]);else out.moveTo(v[0],v[1]);});out.closePath();maskCache.set(p,out);return out;
}
function mask(c,o){
 c.clip(o.route.corridor());if(o.clip)c.clip(pathShape(o.clip));
 for(const a of o.occluders){if(!a)continue;const p=pathShape(a);let neg=negativeCache.get(p);if(!neg){neg=new Path2D();neg.rect(-6000,-6000,12000,12000);neg.addPath(p);negativeCache.set(p,neg);}c.clip(neg,'evenodd');}
}
function poly(c,xy,fill,edge,width=.65){c.beginPath();c.moveTo(xy[0],xy[1]);for(let i=2;i<xy.length;i+=2)c.lineTo(xy[i],xy[i+1]);c.closePath();if(fill){c.fillStyle=fill;c.fill();}if(edge){c.strokeStyle=edge;c.lineWidth=width;c.stroke();}}
function line(c,xy,color,width=.7){c.beginPath();c.moveTo(xy[0],xy[1]);for(let i=2;i<xy.length;i+=2)c.lineTo(xy[i],xy[i+1]);c.strokeStyle=color;c.lineWidth=width;c.stroke();}
function rect(c,x,y,w,h,r,fill,edge,width=.6){c.beginPath();r=Math.min(r,w/2,h/2);c.moveTo(x+r,y);c.arcTo(x+w,y,x+w,y+h,r);c.arcTo(x+w,y+h,x,y+h,r);c.arcTo(x,y+h,x,y,r);c.arcTo(x,y,x+w,y,r);c.closePath();if(fill){c.fillStyle=fill;c.fill();}if(edge){c.lineWidth=width;c.strokeStyle=edge;c.stroke();}}
function circle(c,x,y,r,color){c.fillStyle=color;c.beginPath();c.arc(x,y,r,0,tau);c.fill();}
function wheel(c,x,angle){rect(c,x-6,-4.7,12,2.7,.9,'#5e6a62',ink);for(const xx of [x-3.65,x+3.65]){circle(c,xx,-2.55,2.55,'#485854');circle(c,xx,-2.55,1.72,'#899389');for(let j=0;j<3;j++){const a=angle+j*tau/3;line(c,[xx,-2.55,xx+1.5*Math.cos(a),-2.55+1.5*Math.sin(a)],'#68756d',.48);}circle(c,xx,-2.55,.47,'#c2b396');}}
function windowBay(c,x,y,w,p,no,wave,t){
 const h=7.4;rect(c,x,y,w,h,.8,p.upper,'#526c68',.72);
 rect(c,x+.65,y+.65,w-1.3,h-1.3,.45,p.glass);
 c.save();c.clip();poly(c,[x,y,x+w,y,x+w,y+2,x,y+5],'#adc4b5');
 if(no%3!==0){
  const dx=x+w*(no%2?.45:.63),dy=y+4.1;
  circle(c,dx,dy,1.05,'#62716a');poly(c,[dx-2.2,y+h,dx-1.4,dy+1,dx+.7,dy+.65,dx+2,y+h],'#687d76');
  if(wave&&no%3===1)line(c,[dx+.85,dy+1.5,dx+2,dy+.5,dx+2.75+.53*Math.sin(t*13.5),dy-1.4],'#d9b78c',.78);
 }
 if(no%4===0)poly(c,[x+w*.75,y,x+w*.95,y,x+w*.30,y+h,x+w*.13,y+h],'rgba(233,240,219,.46)');
 if(p.key!=='blue')line(c,[x+.5,y+2.9,x+w-.5,y+2.9],'#65847c',.55);
 c.restore();
}
function door(c,x,top,h,p){
 rect(c,x,top,7.3,h,.6,p.body,'#718278',.6);
 for(const n of [0,1])rect(c,x+.7+n*3.25,top+1.3,2.5,5,.36,p.glass,'#75897f',.4);
 line(c,[x+3.64,top+.5,x+3.64,top+h-.35],'#819185',.5);
 line(c,[x+.5,top+h-.7,x+6.65,top+h-.7],'#c2bda0',.56);
}
function cab(c,r,top,p,head){
 const isBlue=p.key==='blue',low=-4.6,nose=isBlue?2.4:1;
 poly(c,[r-9,top,r-3.8,top+.2,r+.5,top+2.1,r+nose,low-2,r+.2,low+.5,r-8.6,low+.7],p.upper,ink,.71);
 poly(c,[r-7.1,top+2.1,r-3,top+2.4,r-.8,top+3.8,r,top+10.3,r-7.1,top+10.0],'#58787a','#4b6867',.56);
 poly(c,[r-6.8,top+2.5,r-3,top+2.8,r-1.7,top+3.65,r-6.7,top+6.05],'#a6bfad');
 line(c,[r-4,top+2.6,r-3.65,top+10],'#a3b7aa',.55);line(c,[r-6.2,top+9.5,r-4.9,top+7.1],'#536a66',.5);
 poly(c,[r-7.9,low-6.9,r+1,low-7.3,r+nose-.3,low-2.45,r-7.5,low-2.1],p.lower);
 rect(c,r-7.1,top+.2,4.7,1.4,.35,'#566a60');line(c,[r-6.6,top+.82,r-3.45,top+.82],'#eddd9f',.4);
 for(const xx of [r-6.05,r+.05]){circle(c,xx,low-4.65,1.05,'#6d7f70');circle(c,xx,low-4.65,.72,head?'#fff0a8':'#bd7155');}
 rect(c,r-4.2,low+.2,3.5,1.35,.42,'#5a6b60');
}

/* The painted rolling stock shares the train artwork's coordinates. The source
   rectangle is measured once so that transparent margins cannot lift the wheels. */
const illustratedStock=new Map();
function tightIllustration(image){
 const wide=image.naturalWidth,high=image.naturalHeight;
 const full={x:0,y:0,w:wide,h:high};
 try{
  const scan=document.createElement('canvas'),down=Math.min(1,750/wide,350/high);
  scan.width=Math.max(1,Math.round(wide*down));scan.height=Math.max(1,Math.round(high*down));
  const g=scan.getContext('2d',{willReadFrequently:true});
  g.drawImage(image,0,0,scan.width,scan.height);
  const rgba=g.getImageData(0,0,scan.width,scan.height).data;
  const rows=new Uint32Array(scan.height),cols=new Uint32Array(scan.width);
  for(let y=0,i=3;y<scan.height;y++)for(let x=0;x<scan.width;x++,i+=4)
   if(rgba[i]>55){rows[y]++;cols[x]++;}
  const l=cols.findIndex(n=>n>=2),r=cols.findLastIndex(n=>n>=2),t=rows.findIndex(n=>n>=2),b=rows.findLastIndex(n=>n>=3);
  if(l<0||r-l<10||b-t<3)return full;
  const left=Math.max(0,(l-1)*wide/scan.width),top=Math.max(0,(t-1)*high/scan.height);
  return {x:left,y:top,w:Math.min(wide-left,(r-l+3)*wide/scan.width),h:Math.min(high-top,(b-t+3)*high/scan.height)};
 }catch{return full;}
}
function daylightPaint(image,key){
 // The original car sheets were lit by sunset. Apply the meadow's cooler
 // ambient light once when the asset loads, retaining its painted alpha.
 let surface;
 if(typeof OffscreenCanvas==='function')surface=new OffscreenCanvas(image.naturalWidth,image.naturalHeight);
 else if(typeof document!=='undefined'){surface=document.createElement('canvas');surface.width=image.naturalWidth;surface.height=image.naturalHeight;}
 if(!surface)return image;
 const c=surface.getContext('2d');if(!c)return image;
 c.drawImage(image,0,0);
 const height=surface.height,grade=c.createLinearGradient(0,height*.10,0,height*.90);
 grade.addColorStop(0,'rgba(193,217,220,.075)');
 grade.addColorStop(.46,key==='blue'?'rgba(245,243,215,.114)':'rgba(233,231,197,.07)');
 grade.addColorStop(.62,key==='blue'?'rgba(206,224,216,.09)':'rgba(193,210,200,.06)');
 grade.addColorStop(.74,key==='blue'?'rgba(143,189,211,.18)':'rgba(144,174,178,.08)');
 grade.addColorStop(1,'rgba(159,173,168,.052)');
 c.globalCompositeOperation='source-atop';c.fillStyle=grade;c.fillRect(0,0,surface.width,height);
 if(key==='blue'){
  // The local car has a sky-blue band in daylight. Lift the blue paint
  // selectively, keeping the metal trim, glazing and wheel assemblies intact.
  const band=c.createLinearGradient(0,0,0,height);
  band.addColorStop(0,'rgba(27,190,241,0)');band.addColorStop(.622,'rgba(27,190,241,0)');
  band.addColorStop(.637,'rgba(29,198,247,.76)');band.addColorStop(.760,'rgba(31,196,247,.76)');
  band.addColorStop(.785,'rgba(27,190,241,0)');band.addColorStop(1,'rgba(27,190,241,0)');
  c.globalCompositeOperation='screen';c.fillStyle=band;c.fillRect(0,0,surface.width,height);
  c.globalCompositeOperation='destination-in';c.drawImage(image,0,0);
 }
 c.globalCompositeOperation='source-over';return surface;
}
function illustratedCar(key){
 if(illustratedStock.has(key))return illustratedStock.get(key);
 const frame={image:null,box:null,pending:false};illustratedStock.set(key,frame);
 if(typeof Image!=='function')return frame;
 const image=new Image(),asset='train-'+key;
 frame.pending=true;
 image.onload=()=>{frame.box=tightIllustration(image);frame.image=daylightPaint(image,key);frame.pending=false;};
 image.onerror=()=>{frame.pending=false;};
 image.src=globalThis.POND_SPRITES?.[asset]||'sprites/'+asset+'.png';
 return frame;
}
if(typeof Image==='function')lines.forEach(p=>illustratedCar(p.key));
function passengerGreeting(c,cx,cy,s,t){
 c.save();c.translate(cx,cy);c.scale(s,s);
 // Existing passengers are part of the painted carriage. Animate only the
 // sleeve and open palm of one of them within its own window.
 const beat=Math.sin(t*9.5),handX=1.58+.34*beat;
 c.beginPath();c.rect(-.68,-3.0,3.08,4.0);c.clip();
 c.fillStyle='#898579';c.beginPath();c.moveTo(-.63,-.22);
 c.quadraticCurveTo(-.26,-.49,.03,-.21);c.lineTo(.84,.04);c.lineTo(handX-.33,-1.27);
 c.lineTo(handX+.16,-1.13);c.lineTo(1.31,.63);c.quadraticCurveTo(1.11,.88,.74,.76);
 c.lineTo(-.38,.37);c.closePath();c.fill();
 c.fillStyle='#c9a88e';c.beginPath();c.moveTo(handX-.28,-1.05);c.lineTo(handX-.29,-1.53);
 c.quadraticCurveTo(handX-.53,-2.05,handX-.38,-2.10);c.lineTo(handX-.04,-1.89);
 c.lineTo(handX-.06,-2.45);c.quadraticCurveTo(handX+.09,-2.68,handX+.16,-2.37);
 c.lineTo(handX+.26,-2.48);c.quadraticCurveTo(handX+.41,-2.58,handX+.40,-2.31);
 c.lineTo(handX+.48,-1.91);c.quadraticCurveTo(handX+.46,-1.42,handX+.07,-1.07);
 c.closePath();c.fill();c.restore();
}
function paintStock(c,p,no,total,wave,t){
 const sprite=illustratedCar(p.key);
 if(!sprite.image)return sprite.pending;
 const {image,box}=sprite,tail=total>1&&no===total-1,mid=no>0&&!tail;
 // Coupled car ends lose their projection. The outside cab retains its full shape.
 const crops=total===1?[0,1]:mid?[.09,.905]:[.032,1];
 const x=box.x+crops[0]*box.w,width=(crops[1]-crops[0])*box.w,h=p.length*box.h/box.w;
 const far=-p.length*.5,top=-h-.16;
 c.save();
 if(tail)c.scale(-1,1);
 c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high';
 c.fillStyle='rgba(38,52,47,.21)';c.beginPath();c.ellipse(.4,.38,p.length*.46,.89,0,0,tau);c.fill();
 c.drawImage(image,x,box.y,width,box.h,far,top,p.length,h);
 if(total>1){
  const links=mid?[-1,1]:[-1];
  for(const sign of links){
   const end=sign*p.length*.5;
   c.save();c.translate(end,-h*.18);c.scale(sign,1);
   poly(c,[-.20,-h*.46,.66,-h*.45,1.56,-h*.411,1.56,-h*.095,.62,-h*.068,-.18,-h*.078],'#555b56');
   line(c,[.49,-h*.436,.43,-h*.325,.55,-h*.207,.45,-h*.098],'#878779',.30);
   line(c,[1.04,-h*.410,.96,-h*.307,1.05,-h*.190,.95,-h*.113],'#6a7067',.27);
   poly(c,[-.72,.4,1.7,.3,1.8,1.31,-.7,1.38],'#566263');
   line(c,[0,-h*.23,.3,-h*.15,1.03,-h*.07,1.2,.32],'#696c63',.56);
   line(c,[.15,.46,1.5,.46],'#a8a498',.28);
   c.restore();
  }
 }
 if(wave&&no===(total>1?0:total-1)){
  const windows=globalThis.POND_TRAIN_WINDOWS?.[p.key]||(p.key==='blue'?[.647,.53]:p.key==='green'?[.528,.542]:[.741,.467]);
  const unit=clamp(h/25,.52,1.12),u=(windows[0]-crops[0])/(crops[1]-crops[0]);
  passengerGreeting(c,far+p.length*u,top+h*windows[1],unit,t);
 }
 c.restore();return true;
}

function car(c,p,no,total,angle,wave,t){
 if(paintStock(c,p,no,total,wave,t))return;
 const l=p.length,r=l/2,x=-r,top=-p.height,blue=p.key==='blue';
 c.fillStyle='rgba(55,72,64,.18)';c.beginPath();c.ellipse(0,.35,l*.49,1.5,0,0,tau);c.fill();
 rect(c,x+2,-6.7,l-4,4.2,.9,'#626e64',ink);rect(c,-15,-5.4,22,3.6,.65,'#8a9285',ink,.53);wheel(c,x+12,angle);wheel(c,r-13,angle);
 for(let j=-13;j<6;j+=3.3)line(c,[j,-4.55,j,-2.75],'#a9ad9d',.45);
 poly(c,[x,top+1.5,x+2.4,top,r-3,top,r-.3,top+1.8,r,-5,r-3,-3.85,x+2,-4,x,-5.2],p.body,ink,.9);
 poly(c,[x+.55,top+1.5,x+2.3,top+.55,r-2,top+.55,r-1.5,-11.5,x+.55,-11.5],p.upper);
 poly(c,[x+.65,-8.5,r-1,-8.5,r-1,-4.9,x+.7,-4.9],p.lower);
 if(blue)poly(c,[x,-13.25,r-1,-13.25,r-1,-9.5,x,-9.5],p.lower);
 line(c,[x+.6,blue?-13.6:-10.5,r-1,blue?-13.6:-10.5],p.stripe,p.key==='red'?1.6:.92);
 poly(c,[x-.6,top+.4,x+2.4,top-3,x+6,top-4.35,r-6,top-4.35,r-1,top-3.1,r+.5,top+.4],p.roof,ink,.78);
 line(c,[x+5,top-3.55,r-4.8,top-3.55],'#b9bda9',.62);
 for(const pos of blue?[.14,.65]:[.16,.43,.71]){
  const xx=x+l*pos,w=blue?13:7;rect(c,xx,top-6.25,w,2.8,.7,'#abb2a2','#73837a',.58);
  for(let j=1.5;j<w-1;j+=2.5)line(c,[xx+j,top-5.6,xx+j-.65,top-4.15],'#89978a',.46);
 }
 if(no===(blue?1:0)){
  const xx=blue?-5:10,yy=top-5.05;
  line(c,[xx-5,yy,xx+5,yy],ink,1.1);
  if(blue){line(c,[xx-3,yy,xx+5.7,yy-4,xx,yy-7.4],ink,.88);line(c,[xx-1.5,yy,xx+6.7,yy-4,xx+1,yy-7.4],'#8e9c8c',.45);}
  else line(c,[xx-3.4,yy,xx-6,yy-3.5,xx-1,yy-7.15,xx+5.3,yy-3.5,xx+1.4,yy],ink,.8);
  line(c,[xx-4.6,yy-7.7,xx+4.1,yy-7.7],ink,.78);
 }
 // Each livery uses a different window/door rhythm.
 const bays=blue?[-27,-16,-6,12,22]:p.key==='red'?[-33,-21,-9,4,18]:[-32,-21,-10,4,19];
 const bw=blue?7.9:9.25;bays.forEach((xx,i)=>windowBay(c,xx,top+2.1,bw,p,no*8+i,wave,t));
 if(blue){door(c,x+6.4,top+1.7,p.height-6.7,p);door(c,3.3,top+1.7,p.height-6.7,p);}
 else door(c,blue?2.8:10.9,top+1.9,p.height-6.8,p);
 if(no===total-1){c.save();c.scale(-1,1);cab(c,r,top,p,false);c.restore();}
 else{line(c,[x+.35,top+2,x+.35,-5],'#69786f',1.5);rect(c,x-3,-7.1,3.6,1.35,.4,'#5c6b63');}
 if(no===0)cab(c,r,top,p,true);else line(c,[r-.45,top+2.1,r-.45,-5.2],'#6d7d73',1.45);
 rect(c,-6,-9.2,4.75,1.9,.55,'#decba0');line(c,[-5.2,-8.17,-2.25,-8.17],'#88917c',.35);
 for(const dx of [-30,-25,-20])line(c,[dx,-6.4,dx+2.4,-6.4],'#a5aa96',.45);
}
function create({seed=1472,saved}={}){
 const from=saved?.version===1&&Number.isFinite(saved.distance);
 let active=from?!!saved.active:true,trip=from?Math.max(0,saved.trip|0):0,passes=from?Math.max(0,saved.passes|0):0;
 let distance=from?saved.distance:NaN,dir=from?(saved.direction===1?1:-1):1,wait=from?num(saved.wait,0):0,t=from?num(saved.time,0):0;
 let queued=false,wave=0,signal=0,scene=null,surface=null,pen=null,hitPen=null,lastWet=null,lastWetFn=null;
 const sequence=seed%7===1?[0,2,1]:[0,1,2];
 function kind(){return lines[sequence[trip%3]];}
 function count(){const p=kind();return p.key==='red'&&Math.floor(trip/3)%2?p.cars+1:p.cars;}
 function set(world={}){
  const o=cfg(world),p=kind(),n=count(),body=p.length*o.scale,gap=2.8*o.scale;
  if(!Number.isFinite(distance))distance=o.route.length*(dir<0?1-o.first:o.first);
  const along=d=>dir>0?distance-d:o.route.length-distance+d;
  const cars=Array.from({length:n},(_,i)=>{
   const s=along(i*(body+gap)+body*.5),m=o.route.point(s),a=o.route.point(s+dir*body*.34),b=o.route.point(s-dir*body*.34),flip=a.x<b.x?-1:1;
   return {x:m.x,y:m.y,rot:Math.atan2((a.y-b.y)*flip,(a.x-b.x)*flip),flip,visible:s>=-body*.56&&s<=o.route.length+body*.56};
  });
  return scene={o,p,cars,head:o.route.point(along(0)),visible:active&&cars.some(v=>v.visible)};
 }
 function step(dt,world={}){
  const s=set(world),o=s.o,p=s.p;dt=clamp(num(dt,0),0,1);t+=dt;wave=Math.max(0,wave-dt);signal=Math.max(0,signal-dt);
  if(active){
   distance+=p.speed*o.speed*dt*clamp(o.route.length/1250,.62,1.16);
   if(distance>o.route.length+(count()*p.length+(count()-1)*2.8)*o.scale+3){active=false;passes++;wait=queued?1.4:o.gap*(.91+.1*(passes%3));queued=false;}
  }else if((wait-=dt)<=0){trip++;dir=-dir;distance=-1.4*o.scale;active=true;wait=0;}
  set(world);
 }
 function summon(){signal=4.5;if(active)queued=true;else wait=Math.min(wait,.55);return active?'道口亮起信号，下一班车会紧接着来。':'道口亮起信号，列车即将驶入。';}
 function paint(c,s){
  for(let i=s.cars.length-1;i>=0;i--){
   const a=s.cars[i];if(!a.visible)continue;c.save();c.translate(a.x,a.y);c.rotate(a.rot);c.scale(a.flip*s.o.scale,s.o.scale);
   car(c,s.p,i,s.cars.length,distance/(2.55*s.o.scale),wave,t);c.restore();
  }
 }
 function reflected(c,s,w){
  const rf=s.o.reflection;if(!rf||!s.visible)return;
  const visible=s.cars.filter(a=>a.visible),span=s.p.length*s.o.scale*.57;
  const x0=Math.max(-20,Math.floor(Math.min(...visible.map(a=>a.x))-span-4)),x1=Math.min(1620,Math.ceil(Math.max(...visible.map(a=>a.x))+span+4));
  const y0=Math.floor(Math.min(...visible.map(a=>a.y))-44*s.o.scale-4),y1=Math.ceil(Math.max(...visible.map(a=>a.y))+4);
  const width=x1-x0,height=y1-y0;if(width<=0||height<=0)return;
  if(!surface){
   if(typeof OffscreenCanvas==='function')surface=new OffscreenCanvas(1,1);
   else if(typeof document!=='undefined')surface=document.createElement('canvas');else return;
   pen=surface.getContext('2d');
  }
  const ratio=2,buffW=Math.ceil(width*ratio/64)*64,buffH=Math.ceil(height*ratio/32)*32;
  if(surface.width<buffW||surface.height<buffH){surface.width=Math.max(surface.width,buffW);surface.height=Math.max(surface.height,buffH);}
  pen.setTransform(1,0,0,1,0,0);pen.clearRect(0,0,surface.width,surface.height);pen.setTransform(ratio,0,0,ratio,-x0*ratio,-y0*ratio);
  pen.save();pen.lineJoin='round';pen.lineCap='round';mask(pen,s.o);paint(pen,s);pen.restore();
  const axis=num(rf.axis,209),stretch=clamp(num(rf.vertical,.86),.3,1.8),alpha=clamp(num(rf.opacity,.25),0,.75);
  c.save();
  let wet=rf.clip||s.o.water;
  if(!wet&&typeof w.water==='function'){
   if(lastWetFn!==w.water){lastWetFn=w.water;lastWet=new Path2D();for(let x=0;x<1600;x+=7){let start=null;for(let y=130;y<455;y+=3){const valid=y<450&&w.water(x+3.5,y);if(valid&&start===null)start=y;if(!valid&&start!==null){lastWet.rect(x,start,7,y-start);start=null;}}}}
   wet=lastWet;
  }
  if(wet)c.clip(pathShape(wet));
  const parentAlpha=c.globalAlpha;
  for(let sy=0;sy<height;){
   const band=Math.min(height-sy,1.4+.88*(1+Math.sin(sy*1.23))),dy=axis+(axis-y0-sy-band)*stretch;
   const dx=(Math.sin(dy*.44+t*1.05)+.52*Math.sin(sy*.97-t*.72))*(1.3+.009*sy);
   const gap=.18+.42*(1+Math.sin(sy*.62+t*.52));
   c.globalAlpha=parentAlpha*alpha*(.75+.22*Math.sin(sy*.68-t*.58));
   c.save();c.translate(x0+dx,dy+band*stretch);c.scale(1,-1);c.drawImage(surface,0,sy*ratio,width*ratio,band*ratio,0,0,width,Math.max(.28,band*stretch-gap));c.restore();sy+=band;
  }
  c.restore();
 }
 function draw(c,w={}){
  const s=set(w),o=s.o;c.save();c.lineJoin='round';c.lineCap='round';
  if(s.visible){reflected(c,s,w);c.save();mask(c,o);paint(c,s);c.restore();}
  const cr=o.cross;if(cr&&Array.isArray(cr.lights)&&(signal>.01||active&&Math.abs(cr.x-s.head.x)<(count()*s.p.length+100)*o.scale)){
   const i=Math.floor(t*1.7)%cr.lights.length,light=cr.lights[i];if(light){const x=light.x??light[0],y=light.y??light[1];circle(c,x,y,3.1,'rgba(238,124,58,.23)');circle(c,x,y,1.7,'#ed8558');circle(c,x-.3,y-.4,.65,'#ffe7ac');}
  }
  c.restore();
 }
 function tap(x,y,w={}){
  const s=set(w),o=s.o,cr=o.cross;
  if(cr&&Math.abs(x-cr.x)<18*o.scale&&y>cr.y-63*o.scale&&y<cr.y+12*o.scale)return summon();
  if(!s.visible)return '';
  if((o.clip||o.occluders.length)&&typeof document!=='undefined'){
   hitPen??=document.createElement('canvas').getContext('2d');
   const inside=p=>hitPen.isPointInPath(pathShape(p),x,y);
   if(o.clip&&!inside(o.clip)||o.occluders.some(p=>p&&inside(p)))return '';
  }
  for(const a of s.cars){const dx=x-a.x,dy=y-a.y,co=Math.cos(a.rot),si=Math.sin(a.rot),xx=(dx*co+dy*si)/o.scale,yy=(-dx*si+dy*co)/o.scale;
   if(a.visible&&Math.abs(xx)<s.p.length*.51&&yy>=-s.p.height-5&&yy<2){wave=3.6;signal=3;return '窗边的乘客朝水塘挥了挥手。';}}
  return '';
 }
 function summary(){if(!scene)set({});return {active,visible:scene.visible,kind:scene.p.key,name:scene.p.label,passes,trip,direction:dir,queued,front:{...scene.head},cars:scene.cars.map(a=>({x:a.x,y:a.y,visible:a.visible})),carCount:count(),wave:wave>0,signal:signal>0,wait:Math.max(0,wait)};}
 function save(){return {version:1,active,trip,passes,direction:dir,wait,distance:num(distance,0),time:t};}
 return {step,draw,tap,summon,summary,save};
}
const api=Object.freeze({create});if(typeof window!=='undefined')window.PondRail=api;if(typeof module!=='undefined')module.exports=api;
})();
