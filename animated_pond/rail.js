/* A short rural line in illustration coordinates. A car's origin is its rail contact point. */
(() => {
  'use strict';
  const tau=2*Math.PI;
  const clamp=(v,a,b)=>Math.min(b,Math.max(a,v));
  const finite=(v,otherwise)=>Number.isFinite(v)?v:otherwise;
  const basePath=[[1152,180.5],[1256,176.5],[1351,172.8],[1490,166.6],[1604,159.4]];
  const defaultSignal={x:1333.2,y:173.8,lights:[[1324,126],[1343.2,125.8]]};
  const stock=[
    {key:'green',name:'青叶普通列车',cars:2,l:92,h:24,velocity:39,body:'#65907a',lower:'#487666',top:'#e3d6a9',cab:'#e8dab4',accent:'#bbab78',roof:'#7b8882',glass:'#729a9a',pillars:'#d9cba3'},
    {key:'blue',name:'海蓝通勤列车',cars:3,l:84,h:23,velocity:49,body:'#d2d9cd',lower:'#467a93',top:'#d9e1d4',cab:'#c2d3c9',accent:'#76aab2',roof:'#899493',glass:'#557d8a',pillars:'#bfcfc8'},
    {key:'red',name:'朱红乡间支线',cars:1,l:94,h:24,velocity:35,body:'#bf6653',lower:'#a75149',top:'#c9715b',cab:'#c56b55',accent:'#dfc08a',roof:'#808780',glass:'#799599',pillars:'#b96051'}
  ];
  const samplePath=new Map();
  function makeRoute(points){
    let pairs=[];
    if(Array.isArray(points))for(const raw of points){
      let x=Array.isArray(raw)?raw[0]:raw?.x,y=Array.isArray(raw)?raw[1]:raw?.y;
      if(Number.isFinite(x)&&Number.isFinite(y)&&(!pairs.length||Math.hypot(x-pairs.at(-1)[0],y-pairs.at(-1)[1])>.05))pairs.push([x,y]);
    }
    if(pairs.length<2)pairs=basePath;
    const key=pairs.map(v=>v[0]+','+v[1]).join('/');
    if(samplePath.has(key))return samplePath.get(key);
    const segments=[];let length=0;
    for(let i=1;i<pairs.length;i++){
      const p=pairs[i-1],q=pairs[i],dx=q[0]-p[0],dy=q[1]-p[1],n=Math.hypot(dx,dy);
      segments.push({x:p[0],y:p[1],ux:dx/n,uy:dy/n,from:length,end:length+n});length+=n;
    }
    function point(s){
      const a=s<0?segments[0]:s>=length?segments[segments.length-1]:segments.find(k=>s<=k.end);
      return {x:a.x+(s-a.from)*a.ux,y:a.y+(s-a.from)*a.uy,ux:a.ux,uy:a.uy};
    }
    let clip=null;
    function corridor(){
      if(clip)return clip;
      clip=new Path2D();
      const width=400;
      for(const sign of [-1,1]){
        const sequence=sign<0?pairs:pairs.slice().reverse();
        sequence.forEach((v,i)=>{
          const j=sign<0?i:pairs.length-1-i;
          const tangent=segments[Math.min(j,segments.length-1)];
          const x=v[0]+tangent.uy*width*sign,y=v[1]-tangent.ux*width*sign;
          if(sign<0&&i===0)clip.moveTo(x,y);else clip.lineTo(x,y);
        });
      }
      clip.closePath();return clip;
    }
    const route={length,point,corridor};
    if(samplePath.size>16)samplePath.clear();
    samplePath.set(key,route);return route;
  }
  function coords(p){return Array.isArray(p)?p:[p?.x,p?.y];}
  function config(w={}){
    const r=w.rail||{},route=makeRoute(r.path);
    let crossing=r.crossing;
    if(!crossing)crossing=!r.path||r.defaultPlate?defaultSignal:null;
    if(Array.isArray(crossing))crossing={x:crossing[0],y:crossing[1]};
    if(crossing&&(!Number.isFinite(crossing.x)||!Number.isFinite(crossing.y)))crossing=null;
    return {route,scale:clamp(finite(r.scale,.98),.3,3),gap:clamp(finite(r.gap,13),.5,360),
      speed:clamp(finite(r.speed,1),.1,8),crossing,clip:r.clip,occluders:r.occluders,
      defaultPlate:r.defaultPlate===true||!r.path};
  }
  const ink='#445a54',glazing='#4e696a',bogie='#526061';
  function poly(c,xy,fill,edge,width=.6){
    c.beginPath();c.moveTo(xy[0],xy[1]);for(let j=2;j<xy.length;j+=2)c.lineTo(xy[j],xy[j+1]);c.closePath();
    if(fill){c.fillStyle=fill;c.fill();}if(edge){c.strokeStyle=edge;c.lineWidth=width;c.stroke();}
  }
  function line(c,xy,col,width=.7){
    c.strokeStyle=col;c.lineWidth=width;c.beginPath();c.moveTo(xy[0],xy[1]);for(let i=2;i<xy.length;i+=2)c.lineTo(xy[i],xy[i+1]);c.stroke();
  }
  function rounded(c,x,y,w,h,r,fill,edge,width=.6){
    r=Math.min(r,w/2,h/2);
    c.beginPath();c.moveTo(x+r,y);c.arcTo(x+w,y,x+w,y+h,r);c.arcTo(x+w,y+h,x,y+h,r);
    c.arcTo(x,y+h,x,y,r);c.arcTo(x,y,x+w,y,r);c.closePath();
    if(fill){c.fillStyle=fill;c.fill();}if(edge){c.lineWidth=width;c.strokeStyle=edge;c.stroke();}
  }
  function circle(c,x,y,r,col){c.fillStyle=col;c.beginPath();c.arc(x,y,r,0,tau);c.fill();}
  function wheels(c,x,angle){
    rounded(c,x-5.8,-4.6,11.6,2.8,1,bogie,ink,.5);
    for(const k of [-3.6,3.6]){
      const xx=x+k;
      circle(c,xx,-2.45,2.55,'#445452');circle(c,xx,-2.45,1.78,'#879087');
      for(let i=0;i<3;i++){
        const a=angle+i*tau/3;
        line(c,[xx,-2.45,xx+1.6*Math.cos(a),-2.45+1.6*Math.sin(a)],'#5b6b65',.47);
      }
      circle(c,xx,-2.45,.53,'#bbaf91');
    }
    line(c,[x-6,-4.5,x+6,-4.5],'#a8a997',.65);
  }
  function roof(c,x,w,h,p,k){
    const top=-h-4.7;
    poly(c,[x-1,-h+1,x+2,top+1,x+7,top,x+w-6,top,x+w-1,top+1,x+w+1,-h+1],p.roof,ink,.85);
    line(c,[x+4,top+.8,x+w-4,top+.8],'#bec0a8',.68);
    line(c,[x+1,-h+.36,x+w-1,-h+.06],'#5b6e6a',.7);
    if(k===1){
      for(const offset of [.16,.62]){
        const cx=x+w*offset;
        rounded(c,cx,top-2.4,15,3.85,.7,'#a7b2a7','#697a76',.6);
        for(let i=2;i<13;i+=2)line(c,[cx+i,top-1.85,cx+i-1,top+.35],'#778b86',.45);
      }
    }else{
      for(let i=0;i<3;i++){
        const cx=x+w*(.19+i*.25);
        rounded(c,cx,top-1.55,6,2,.65,'#b1b5a3','#73817a',.5);
      }
    }
  }
  function pantograph(c,x,y,modern){
    rounded(c,x-6,y-.4,12,1.5,.4,'#73817a',ink,.48);
    if(modern){
      line(c,[x-3,y,x+5,y-4,x-.5,y-7.15],ink,.9);
      line(c,[x-1,y-.2,x+6.35,y-4,x+.8,y-7.25],'#87938b',.45);
    }else{
      line(c,[x-4,y,x-7,y-3.2,x-1,y-7.1,x+5,y-3.35,x+1.3,y],ink,.75);
      line(c,[x-5,y-3.2,x-1,y-6.15,x+3.65,y-3.2],'#a2ab98',.45);
    }
    line(c,[x-5.4,y-7.8,x+3.4,y-7.8],ink,.75);
  }
  const carriageWindows={green:[-31,-20,-5,6,21],blue:[-28,-14,-4,10,20],red:[-33,-21,-8,5,18]};
  function windowBox(c,x,y,w,h,p,variant,no,wave,t){
    rounded(c,x,y,w,h,.85,p.pillars,ink,.60);
    const xx=x+.75,yy=y+.8,ww=w-1.5,hh=h-1.7;
    rounded(c,xx,yy,ww,hh,.45,p.glass);
    c.save();c.clip();
    poly(c,[xx,yy,xx+ww,yy,xx+ww,yy+hh*.33,xx,yy+hh*.76],variant===1?'#98b3b0':'#abc4b5',null);
    if(no%3!==0){
      const sx=xx+ww*(no%2?.42:.65),sy=yy+hh*.54;
      circle(c,sx,sy,1.16,no%4?'#626f6b':'#746d5f');
      c.beginPath();c.moveTo(sx-2.05,yy+hh+1);c.quadraticCurveTo(sx-2,sy+1,sx,sy+1.02);c.quadraticCurveTo(sx+2,sy+.9,sx+2.15,yy+hh+1);c.fillStyle=no%4?'#697c79':'#7d7b69';c.fill();
      if(wave>0&&no%3===1)line(c,[sx+1,sy+1.5,sx+2.25,sy+.3,sx+3.15+.45*Math.sin(t*12),sy-1.55],'#d5b68b',.66);
    }
    if(no%3===0||no%5===0)poly(c,[x+w*.68,y,x+w*.86,y,x+w*.30,y+h,x+w*.16,y+h],'rgba(229,238,214,.34)',null);
    line(c,[xx,yy+hh-.1,xx+ww,yy+hh-.1],'#9ca995',.48);
    c.restore();
    if(variant===0||variant===2)line(c,[x+.55,y+h*.39,x+w-.65,y+h*.39],glazing,.55);
  }
  function slidingDoor(c,x,y,h,p,k){
    rounded(c,x,y,7.25,h,.6,k===1?'#c7d3ca':p.body,'#697e72',.54);
    for(let i=0;i<2;i++){
      const xx=x+.7+i*3.18;
      rounded(c,xx,y+1.2,2.5,5.2,.48,p.glass,'#6b817b',.37);
      line(c,[xx+.35,y+2,xx+2,y+1.7],'#c0d2c0',.35);
    }
    line(c,[x+3.6,y+.65,x+3.6,y+h-.4],'#778a7d',.44);
    line(c,[x+1.2,y+h-1,x+6,y+h-1],'#c1bf9e',.45);
  }
  function frontCab(c,r,y,h,p,k,front,lit){
    const low=-4.4;
    const glassTop=y+2,glassBot=y+10.2;
    let profile;
    if(k===1)profile=[r-9,y-.6,r-3.5,y+.6,r+.4,y+4.4,r+2.8,low-2,r+1.2,low+.25,r-8,low+.9];
    else if(k===2)profile=[r-9,y-.3,r-3,y+.2,r+1.2,y+2.2,r+1.5,low-1.5,r-.35,low+.6,r-9,low+.6];
    else profile=[r-9,y-.6,r-4,y-.6,r+.6,y+2.2,r+2,low-2.4,r,low+.45,r-8.5,low+.8];
    poly(c,profile,p.cab,ink,.75);
    poly(c,[r-7,glassTop,r-2.75,glassTop+.5,r-.55,glassTop+1.8,r+.02,glassBot,r-6.9,glassBot],k===1?'#385966':'#577d7e',glazing,.64);
    poly(c,[r-6.55,glassTop+.46,r-2.5,glassTop+1,r-1.7,glassTop+1.8,r-6.5,glassTop+4.45],'#a5beb3',null);
    line(c,[r-3.75,glassTop+.6,r-3.5,glassBot-.25],'#8a9f92',.47);
    line(c,[r-6.1,glassBot-.8,r-4.7,glassBot-2.8],'#4b676a',.45);
    poly(c,[r-7.8,low-6.3,r+.8,low-6.4,r+1.4,low-2.4,r-7.5,low-1.95],k===1?'#3f7790':k===2?'#d3a977':'#5f826e',null);
    rounded(c,r-7.2,glassTop-2.4,4.55,1.45,.4,'#52685e');
    line(c,[r-6.5,glassTop-1.7,r-4.25,glassTop-1.7],'#e6d69b',.4);
    for(const xx of [r-5.9,r+.18]){
      circle(c,xx,low-4.8,1.02,'#66796c');
      circle(c,xx,low-4.8,.72,front?'#ffe7a4':'#bd7357');
      if(lit&&front){circle(c,xx,low-4.8,1.6,'rgba(255,219,132,.22)');circle(c,xx,low-4.8,.48,'#fff4c7');}
    }
    line(c,[r-6.3,low-.6,r+.7,low-1.3],'#8f9887',.65);
    rounded(c,r-4.3,low+.3,3.65,1.7,.45,'#58685f');
  }
