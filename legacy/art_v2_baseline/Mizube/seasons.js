/* Atmospheric animation for the hand-painted Mizube panorama. Native units 1600 × 450. */
(() => {
  'use strict';
  const W=1600,H=450,TAU=Math.PI*2;
  const clamp=(n,a,b)=>Math.min(b,Math.max(a,n));
  const palettes={
    spring:{shine:'#edf2c5',light:'#a8ddd4',shadow:'#447c83',stem:'#698356',head:'#b6aa73'},
    summer:{shine:'#fff2c6',light:'#a8dcd9',shadow:'#386d7d',stem:'#64824f',head:'#ad9c60'},
    autumn:{shine:'#ffe7b7',light:'#bdd6cb',shadow:'#537981',stem:'#aa885d',head:'#c4a273'},
    winter:{shine:'#f5f6e7',light:'#c7e6e2',shadow:'#769298',stem:'#b8a38c',head:'#dfd8c9'}
  };
  function makeRandom(key) {
    let state=2166136261;
    for(const character of String(key))state=Math.imul(state^character.charCodeAt(0),16777619);
    return ()=>{state=(state+0x6d2b79f5)|0;let n=Math.imul(state^(state>>>15),1|state);
      n^=n+Math.imul(n^(n>>>7),61|n);return ((n^(n>>>14))>>>0)/4294967296;};
  }
  function isWater(world,x,y) {
    if(x<0||y<0||x>W||y>H)return false;
    if(typeof world.water==='function')return Boolean(world.water(x,y));
    return y>=(typeof world.waterY==='function'?world.waterY(x):212) && y<432;
  }
  function paintedLine(c,x,y,length,weight,curve) {
    c.beginPath();c.moveTo(x,y);
    c.bezierCurveTo(x+length*.24,y-curve,x+length*.72,y+curve*.8,x+length,y);
    c.bezierCurveTo(x+length*.67,y+curve*.8+weight*.32,x+length*.27,y-curve+weight,x,y);c.fill();
  }
  function create({seed='mizube-atmosphere'}={}) {
    const rand=makeRandom(seed),between=(min,max)=>min+(max-min)*rand();
    const glints=Array.from({length:178},()=>({x:between(5,W-5),y:between(150,449),phase:rand()*TAU,
      pace:between(.28,.74),len:between(5,31),thickness:between(.38,1.09),shade:rand()}));
    const airborne=Array.from({length:60},()=>({x:between(0,W),y:between(0,H),phase:rand()*TAU,
      depth:between(.3,1),rot:rand()*TAU,vary:rand(),size:between(.75,1.48),floating:false,settled:0}));
    const shelves=Array.from({length:24},()=>({x:between(40,1560),span:between(8,38),phase:rand()}));
    const makeDrop=(fresh)=>{
      const land=between(138,H+15);return {x:between(-85,W+55),y:fresh?between(-190,-12):between(-150,land),land,depth:between(.3,.98)};
    };
    const drops=Array.from({length:117},()=>makeDrop(false));
    const blades=Array.from({length:4},()=>Array.from({length:13},()=>({
      side:between(-13,13),lean:between(-11,10),height:between(7,22),tone:rand(),headed:rand()>.80})));
    let t=0,breeze=0,rain=0,flash=0,thunderAt=between(2,7),bolt=null,mask=null,bank=null,edges=null;
    let rings=[];
    function geometry(w) {
      if(edges)return;
      edges=[];
      for(let x=0;x<=W;x+=8){let lo=H+1,hi=-1;for(let y=90;y<=H;y+=4)if(isWater(w,x,y)){lo=Math.min(lo,y);hi=y;}
        edges.push({x,lo,hi});}
      if(!w.waterPath&&typeof Path2D!=='undefined'){
        mask=new Path2D();
        // Individual wet spans preserve shoreline coves and islands.
        for(let y=90;y<H;y+=3){let x0=-1;for(let x=0;x<=W+4;x+=4){
          const inside=x<W&&isWater(w,x,y+1.5);
          if(inside&&x0<0)x0=x;
          if(!inside&&x0>=0){mask.rect(x0,y,x-x0,3.1);x0=-1;}
        }}
      }
      if(Array.isArray(w.reeds))bank=w.reeds.map((p,i)=>({x:p.x??p[0],y:p.y??p[1],blades:blades[i%4]}));
      else bank=[.12,.29,.78,.94].map((ratio,i)=>{
        const local=edges.filter(e=>Math.abs(e.x-W*ratio)<62&&e.hi<H-8&&e.hi>278&&e.hi-e.lo>26);
        local.sort((a,b)=>Math.abs(a.x-W*ratio)-Math.abs(b.x-W*ratio));
        return local.length?{x:local[0].x,y:local[0].hi+2,blades:blades[i]}:null;
      }).filter(Boolean);
    }
    function ripple(x,y,strength=1) {
      if(!Number.isFinite(x)||!Number.isFinite(y))return;
      if(rings.length>=64)rings.shift();
      const k=clamp(strength,.07,2);
      rings.push({x,y,k,age:0,life:.61+Math.sqrt(k)*1.53,phase:rand()*TAU});
    }
    function reset(p){p.x=between(-19,W+15);p.y=between(-20,-3);p.floating=false;p.settled=0;}
    function lightning() {
      const x=between(490,1370),end=between(56,128),main=[[x,-12]];
      for(let n=1;n<=7;n++)main.push([main[n-1][0]+between(-13,12),-12+(end+12)*n/7]);
      return [main,[main[3],[main[3][0]-12,main[3][1]+10],[main[3][0]-23,main[3][1]+19]]];
    }
    function step(dt,w={}) {
      geometry(w);dt=clamp(Number(dt)||0,0,.18);t+=dt;
      const season=w.season||'spring',weather=w.weather||'clear';
      const gust=(weather==='storm'?1:weather==='wind'?.82:.09)+clamp(Number(w.wind)||0,-2,2);
      breeze+=(gust-breeze)*(1-Math.exp(-dt*.95));
      rain+=((weather==='storm'?1:weather==='rain'?.58:0)-rain)*(1-Math.exp(-dt*1.6));
      for(const ring of rings)ring.age+=dt;rings=rings.filter(r=>r.age<r.life);
      flash=Math.max(0,flash-dt);
      if(weather==='storm'){thunderAt-=dt;if(thunderAt<=0){bolt=lightning();flash=.54;thunderAt=between(11,24);}}
      else thunderAt=Math.min(thunderAt,5);
      for(const p of airborne){
        p.rot+=dt*(.51+p.depth*.72);
        if(p.floating){p.settled+=dt;p.x+=dt*(1.3+breeze);
          if(p.settled>3.3||!isWater(w,p.x,p.y)||season==='winter')reset(p);continue;}
        p.x+=dt*(3.4+p.depth*3+breeze*(5.6+p.depth*16)+Math.sin(p.phase+t*(.51+p.depth*.19))*3.5);
        const fall=season==='winter'?8.8:season==='autumn'?7.8:season==='summer'?2.6:6.1;
        p.y+=dt*(fall*(.56+p.depth)+Math.sin(t*.76+p.phase)*1.4);
        if((season==='autumn'||season==='spring')&&p.depth>.52&&p.y>205+p.depth*100&&isWater(w,p.x,p.y)){p.floating=true;p.settled=0;}
        if(p.y>H+7||p.x>W+23||p.x<-25)reset(p);
      }
      if(rain>.015&&season!=='winter')for(let i=0;i<Math.ceil(rain*drops.length);i++){
        const d=drops[i],v=185+d.depth*170;d.x+=v*(.04+breeze*.12)*dt;d.y+=v*dt;
        if(d.y>=d.land||d.x>W+23){if(i%3===0&&isWater(w,d.x,d.land))ripple(d.x,d.land,.1+d.depth*.12);Object.assign(d,makeDrop(true));}
      }
    }
    function drawWater(c,w={}) {
      geometry(w);const p=palettes[w.season]||palettes.spring,sun=w.sun||{x:901};
      const plate=w.plate,iw=plate&&(plate.naturalWidth||plate.videoWidth||plate.width),ih=plate&&(plate.naturalHeight||plate.videoHeight||plate.height);
      c.save();const waterMask=w.waterPath||mask;if(waterMask)c.clip(waterMask);
      for(let i=0;i<glints.length;i++){
        const g=glints[i],x=g.x+Math.sin(t*.22+g.phase)*2.6;if(!isWater(w,x,g.y))continue;
        const pulse=clamp((Math.sin(t*g.pace+g.phase*3.2)+.42)/1.42,0,1),near=clamp((g.y-153)/300,0,1);
        const length=g.len*(.48+near*.67)*(1+.14*Math.cos(g.phase+t*.47)+Math.abs(breeze)*.1),y=g.y+Math.sin(t*.58+g.phase)*.48;
        if(iw&&ih&&i%2===0){c.globalAlpha=.27;const offset=Math.sin(t*(.89+g.pace)+g.phase)*(1+Math.abs(breeze)*.72);
          c.drawImage(plate,x/W*iw,y/H*ih,length/W*iw,(1+near)/H*ih,x+offset,y+.3,length,1+near);}
        if(pulse<.05)continue;
        const bright=Math.exp(-(((x-sun.x)/(200+near*183))**2));
        c.fillStyle=g.shade<.26?p.shadow:bright>.28?p.shine:p.light;
        c.globalAlpha=pulse*(g.shade<.26?.15:.19+bright*.23)*(1-rain*.24);
        paintedLine(c,x,y,length*(.4+pulse*.6),g.thickness*(.69+near*.55),Math.sin(t*.64+g.phase)*.61);
        if(g.shade>.7&&pulse>.5){c.globalAlpha*=.61;paintedLine(c,x+length*.3,y+1.6+near,length*.42,g.thickness*.56,.36);}
      }
      if(w.season==='winter')for(const s of shelves){
        const e=edges[Math.min(edges.length-1,Math.round(s.x/8))];if(e.hi-e.lo<24)continue;
        const lower=s.phase<.4,y=lower?e.hi-.6:e.lo+1,d=lower?-1:1;
        c.fillStyle='#dceee9';c.globalAlpha=.42;c.beginPath();
        c.moveTo(s.x-s.span*.52,y);c.lineTo(s.x-s.span*.21,y+d*1.6);c.lineTo(s.x+s.span*.07,y+d*2.4);
        c.lineTo(s.x+s.span*.57,y);c.lineTo(s.x+s.span*.24,y-d*1.15);c.closePath();c.fill();}
      c.lineCap='round';
      for(const ring of rings){if(!isWater(w,ring.x,ring.y))continue;
        const a=ring.age/ring.life,R=(3+Math.sqrt(ring.k)*28)*(1-(1-a)**1.4),ratio=.19+clamp((ring.y-150)/H,0,.45)*.25;
        const opacity=(1-a)*clamp(a*13,0,1)*(.57+Math.min(ring.k,1)*.38);
        for(let i=0;i<(ring.k>.48?3:2);i++){const radius=R*(1-i*.21);if(radius<.65)continue;
          const angle=ring.phase+i*.48;c.globalAlpha=opacity/(1+i*.36);c.strokeStyle=i===1?p.shadow:p.shine;c.lineWidth=.47+(1-a)*.8;
          c.beginPath();c.ellipse(ring.x,ring.y,radius,radius*ratio,0,angle,angle+3.83-i*.34);c.stroke();
          if(i===0){c.globalAlpha*=.68;c.beginPath();c.ellipse(ring.x,ring.y,radius,radius*ratio,0,angle+4.29,angle+5.72);c.stroke();}}}
      c.restore();
    }
    function drawReeds(c,w,p) {
      for(const stand of bank)for(const b of stand.blades){
        const x=stand.x+b.side,y=stand.y-Math.abs(b.side)*.075;
        const h=b.height*(w.season==='winter'?.82:1),lean=b.lean+breeze*h*.13+Math.sin(t*(.7+b.tone*.21)+stand.x*.018+b.tone)*(.51+Math.abs(breeze)*1.72);
        const tx=x+lean,ty=y-h;c.fillStyle=b.tone<.37?p.head:p.stem;c.globalAlpha=b.headed?.79:.67;
        c.beginPath();c.moveTo(x-.56,y);c.quadraticCurveTo(x+lean*.23-.5,y-h*.59,tx,ty);c.quadraticCurveTo(x+lean*.34+.64,y-h*.52,x+.56,y);c.fill();
        if(b.headed){c.lineCap='round';c.strokeStyle=w.season==='winter'?'#a89680':'#856f52';c.lineWidth=1.5;c.beginPath();c.moveTo(tx,ty+.6);c.lineTo(tx+lean*.09,ty-3.2);c.stroke();}
      }
    }
    function drawAir(c,w={}) {
      geometry(w);c.save();
      const s=w.season||'spring';drawReeds(c,w,palettes[s]||palettes.spring);
      if(rain>.012){
        const veil=c.createLinearGradient(0,0,0,H);veil.addColorStop(0,'rgba(61,78,99,.25)');veil.addColorStop(.73,'rgba(65,80,91,.04)');veil.addColorStop(1,'rgba(80,95,101,.11)');
        c.globalAlpha=rain;c.fillStyle=veil;c.fillRect(0,0,W,H);
        if(s!=='winter'){const n=Math.ceil(rain*drops.length),slope=.04+breeze*.12;
          for(let group=0;group<3;group++){c.strokeStyle=group===2?'#eef1df':'#cddfdb';c.lineWidth=.52+group*.18;c.globalAlpha=rain*(.25+group*.09);c.beginPath();
            for(let i=group;i<n;i+=3){const d=drops[i],len=4.8+d.depth*(6+rain*3.8);c.moveTo(d.x,d.y);c.lineTo(d.x-len*slope,d.y-len);}c.stroke();}}
        if(flash>0&&bolt){
          const decay=(flash/.54)**3,glow=c.createRadialGradient(bolt[0][0][0],0,2,bolt[0][0][0],0,655);
          glow.addColorStop(0,'rgba(247,241,215,.36)');glow.addColorStop(1,'rgba(219,227,228,0)');c.globalAlpha=decay;c.fillStyle=glow;c.fillRect(0,0,W,H);
          bolt.forEach((line,i)=>{c.strokeStyle='#fcf4da';c.lineWidth=i?.60:1.04;c.globalAlpha=decay*(i?.54:.78);c.beginPath();c.moveTo(...line[0]);for(const pt of line.slice(1))c.lineTo(...pt);c.stroke();});
        }
      }
      const count=s==='winter'?Math.min(56,Math.ceil(rain*56)):s==='summer'?10:s==='autumn'?20:16;
      for(let i=0;i<count;i++){
        const f=airborne[i],sz=f.size*(.52+f.depth*.63);
        if(s==='winter'){c.globalAlpha=.36+f.depth*.45;c.fillStyle=f.depth>.63?'#fff9e7':'#d2e6e5';c.beginPath();c.moveTo(f.x-sz*.76,f.y);c.quadraticCurveTo(f.x,f.y-sz*1.52,f.x+sz*.87,f.y-sz*.47);c.quadraticCurveTo(f.x+sz*.71,f.y+sz*.94,f.x,f.y+sz*1.04);c.fill();continue;}
        if(s==='summer'){const dusk=w.dusk===true||Number(w.dusk)>.4;c.fillStyle=dusk?'#ffe78d':'#eee6c3';c.globalAlpha=dusk?.23+.64*Math.max(0,Math.sin(t*.86+f.phase*5))**2:.41;paintedLine(c,f.x,f.y,sz*(dusk?2.55:1.74),sz*.78,.4);continue;}
        c.save();c.translate(f.x,f.y);c.rotate(f.floating?Math.sin(f.phase)*.23:Math.sin(f.rot)*.9+f.phase);
        const width=sz*(s==='spring'?1.94:2.6),height=width*(f.floating?.29:.72)*(.58+.42*Math.abs(Math.cos(f.rot)));
        c.globalAlpha=f.floating?.61*clamp(3.3-f.settled,0,1):.54+f.depth*.29;
        c.fillStyle=s==='spring'?(f.vary>.6?'#f9e6d0':'#ecb9af'):(f.vary<.4?'#dfb263':f.vary<.77?'#bb784b':'#ac6750');
        c.beginPath();c.moveTo(-width,0);c.bezierCurveTo(-width*.44,-height*1.37,width*.65,-height,width,.14*height);
        if(s==='spring')c.bezierCurveTo(width*.46,-height*.05,width*.7,height*.62,width*.35,height*.78);
        c.quadraticCurveTo(-width*.2,height*1.03,-width,0);c.fill();
        if(s==='autumn'){c.globalAlpha*=.67;c.strokeStyle='#947456';c.lineWidth=.4;c.beginPath();c.moveTo(-width*1.24,.13);c.quadraticCurveTo(0,-height*.24,width*.55,0);c.stroke();}c.restore();
      }
      c.restore();
    }
    return {step,drawWater,drawAir,ripple};
  }
  globalThis.PondAtmosphere=Object.freeze({create});
})();
