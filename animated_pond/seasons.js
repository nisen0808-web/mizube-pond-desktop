/* Pond atmosphere. All distances use the 1600 by 450 panorama's own coordinates. */
(() => {
  'use strict';
  const W = 1600, H = 450, TAU = Math.PI * 2;
  const colors = {
    spring: {light:'#eef0c6', dark:'#446f71', sky:'#b9e0cd', reed:'#67875d', tip:'#c6bd79'},
    summer: {light:'#fff2c3', dark:'#376d75', sky:'#8accc4', reed:'#638053', tip:'#af9f65'},
    autumn: {light:'#ffe4af', dark:'#647c84', sky:'#c8cdb9', reed:'#ac8655', tip:'#d0aa6c'},
    winter: {light:'#f4f6e9', dark:'#758e98', sky:'#d2e3e0', reed:'#b7a083', tip:'#ded9c5'}
  };
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(v, hi));
  function randomGenerator(seed) {
    let state = 2166136261;
    for (const c of String(seed)) state = Math.imul(state ^ c.charCodeAt(0), 16777619);
    return () => {
      state += 0x6d2b79f5;
      let v = Math.imul(state ^ (state >>> 15), 1 | state);
      v ^= v + Math.imul(v ^ (v >>> 7), 61 | v);
      return ((v ^ (v >>> 14)) >>> 0) / 4294967296;
    };
  }
  function waterAt(world, x, y) {
    if (x < 0 || x > W || y < 0 || y > H) return false;
    if (typeof world.water === 'function') return Boolean(world.water(x, y));
    const rim = typeof world.waterY === 'function' ? world.waterY(x) : 199;
    return y >= rim && y <= 418;
  }
  function create(options = {}) {
    const random = randomGenerator(options.seed ?? 'quiet-river');
    const between = (a, b) => a + (b - a) * random();
    const glints = Array.from({length: 185}, () => ({
      x:between(0,W), y:between(122,448), phase:between(0,TAU),
      width:between(6,30), weight:between(.32,1.02), speed:between(.31,.74), tint:random()
    }));
    const paper = Array.from({length:52}, () => ({
      x:between(0,W), y:between(0,H), z:between(.3,1), phase:between(0,TAU), tilt:between(0,TAU),
      length:between(.7,1.55), hue:random(), float:0, floating:false
    }));
    function drop(fresh) {
      const depth = between(.32,1);
      const target = between(150,469);
      return {x:between(-80,W+60), y:fresh ? between(-180,-12) : between(-100,target), target, depth, seed:random()};
    }
    const rainDrops = Array.from({length:128}, () => drop(false));
    const shelves = Array.from({length:25}, () => ({x:between(0,W), width:between(6,31), wave:random()}));
    const reedPatterns = Array.from({length:4}, () =>
      Array.from({length:12}, () => ({
        spread:between(-12,12), lean:between(-10,13), height:between(6,21), seed:random(), seedhead:random()>.77
      }))
    );
    const canopyBits = Array.from({length:56}, () => ({
      angle:between(0,TAU), radius:Math.sqrt(random()), length:between(1.8,5.1), phase:between(0,TAU)
    }));
    let age=0, air=0, wet=0, lightning=0, nextLightning=between(2,6), bolt=null;
    let surface=null, edges=null, stands=null, rings=[];
    function buildSurface(world) {
      if (edges) return;
      const step=6, count=Math.ceil(W/step);
      edges=Array.from({length:count+1},(_,i) => {
        const x=Math.min(i*step,W-0.01);
        let top=H+1,bottom=-1;
        for (let y=62;y<=H;y+=4) {
          if (!waterAt(world,x,y)) continue;
          if (top>H) top=y;
          bottom=y;
        }
        return {x,top,bottom};
      });
      if (typeof Path2D !== 'undefined') {
        const p=new Path2D();
        // Extend adjacent wet spans into a smooth ribbon. The separate bands also preserve islands.
        for(let y=62;y<H;y+=3) {
          let start=-1;
          for(let x=0;x<=W+4;x+=4) {
            const inside=x<W && waterAt(world,x,y+1.5);
            if(inside && start<0) start=x;
            if(!inside && start>=0){p.rect(start,y,x-start,3.1);start=-1;}
          }
        }
        surface=p;
      }
      if (Array.isArray(world.reeds)) {
        stands=world.reeds.map((p,i)=>({x:p.x ?? p[0],y:p.y ?? p[1],blades:reedPatterns[i%4]}));
      } else {
        stands=[.09,.27,.78,.94].map((at,i)=>{
          const near=edges.filter(e=>Math.abs(e.x-at*W)<65 && e.bottom<H-8 && e.bottom>272 && e.bottom-e.top>16);
          near.sort((a,b)=>Math.abs(a.x-at*W)-Math.abs(b.x-at*W));
          return near.length ? {x:near[0].x,y:near[0].bottom+1.8,blades:reedPatterns[i]} : null;
        }).filter(Boolean);
      }
    }
    function resetParticle(p) {
      p.y=between(-15,-4); p.x=between(-30,W+23); p.float=0; p.floating=false;
    }
    function ripple(x,y,strength=1) {
      if(!Number.isFinite(x) || !Number.isFinite(y)) return;
      if(rings.length>=62) rings.shift();
      const k=clamp(strength,.08,2);
      rings.push({x,y,k,age:0,life:.56+Math.sqrt(k)*1.58,phase:between(0,TAU)});
    }
    function makeBolt() {
      const x=between(W*.31,W*.89), y=between(72,139);
      const points=[[x,-15]];
      for(let i=1;i<=7;i++) points.push([points[i-1][0]+between(-12,15),-15+(y+15)*i/7]);
      const fork=[points[3],[points[3][0]-15,points[3][1]+7],[points[3][0]-21,points[3][1]+22]];
      return [points,fork];
    }
    function step(dt,world={}) {
      buildSurface(world);
      dt=clamp(Number(dt)||0,0,.18);
      const season=world.season||'spring', weather=world.weather||'clear';
      const desiredAir=clamp(Number(world.wind)||0,-2,2)+(weather==='wind'?.82:weather==='storm'?1.02:.09);
      const desiredWet=weather==='rain'?.56:weather==='storm'?1:0;
      age+=dt;
      air+=(desiredAir-air)*(1-Math.exp(-dt*.92));
      wet+=(desiredWet-wet)*(1-Math.exp(-dt*1.6));
      for(const r of rings) r.age+=dt;
      rings=rings.filter(r=>r.age<r.life);
      lightning=Math.max(0,lightning-dt);
      if(weather==='storm') {
        nextLightning-=dt;
        if(nextLightning<=0) {bolt=makeBolt();lightning=.56;nextLightning=between(9.2,25);}
      } else { nextLightning=Math.min(nextLightning,5); }
      for(const p of paper) {
        p.tilt+=dt*(.5+p.z*.65);
        if(p.floating) {
          p.float+=dt;p.x+=dt*(1.3+air*.9);p.y+=dt*Math.sin(p.phase+age*1.4)*.19;
          if(p.float>3.5||!waterAt(world,p.x,p.y)||season==='winter') resetParticle(p);
          continue;
        }
        const fall=season==='winter'?8.5:season==='autumn'?8.3:season==='spring'?6.5:2.35;
        p.x+=dt*(air*(6+p.z*16)+3+p.z*3+Math.sin(age*(.5+p.z*.24)+p.phase)*3.8);
        p.y+=dt*(fall*(.55+p.z)+Math.sin(age*.74+p.phase)*1.45);
        if((season==='spring'||season==='autumn')&&p.z>.55&&waterAt(world,p.x,p.y)&&p.y>205+p.z*105) {
          p.floating=true;p.float=0;
        }
        if(p.y>H+4||p.x>W+36||p.x< -40) resetParticle(p);
      }
      if(wet>.012 && season!=='winter') {
        const n=Math.ceil(wet*rainDrops.length);
        for(let i=0;i<n;i++) {
          const d=rainDrops[i], velocity=180+190*d.depth;
          d.y+=velocity*dt;d.x+=velocity*dt*(air*.12+.035);
          if(d.y>=d.target || d.x>W+20) {
            if(waterAt(world,d.x,d.target) && i%3===0) ripple(d.x,d.target,.11+d.depth*.09);
            Object.assign(d,drop(true));
          }
        }
      }
    }
    function inkWave(ctx,x,y,w,h,bend) {
      ctx.beginPath();ctx.moveTo(x,y);
      ctx.bezierCurveTo(x+w*.24,y-bend,x+w*.64,y+bend*.8,x+w,y-.15*h);
      ctx.bezierCurveTo(x+w*.69,y+bend*.8+h*.38,x+w*.28,y-bend+h,x,y);
      ctx.fill();
    }
    function drawRings(ctx,palette,world) {
      ctx.lineCap='round';
      for(const r of rings) {
        if(!waterAt(world,r.x,r.y)) continue;
        const progress=r.age/r.life;
        const radius=(3+Math.sqrt(r.k)*27)*(1-(1-progress)**1.4);
        const alpha=(1-progress)*Math.min(1,progress*12)*(.55+Math.min(r.k,1)*.38);
        const ratio=.19+clamp((r.y-150)/H,0,.4)*.26;
        const lines=r.k>.48?3:2;
        for(let i=0;i<lines;i++) {
          const size=radius*(1-i*.20);
          if(size<1) continue;
          ctx.beginPath();
          const a=.18+r.phase+i*.35;
          ctx.ellipse(r.x,r.y,size,size*ratio,0,a,a+3.8-i*.38);
          ctx.strokeStyle=i===1?palette.dark:palette.light;ctx.lineWidth=.55+(1-progress)*.7;
          ctx.globalAlpha=alpha*(i===1?.65:1)/(1+i*.15);ctx.stroke();
          if(i===0) {
            ctx.beginPath();ctx.ellipse(r.x,r.y,size,size*ratio,0,a+4.22,a+5.7);
            ctx.globalAlpha=alpha*.62;ctx.stroke();
          }
        }
      }
    }
    function drawShelf(ctx,palette) {
      for(const s of shelves) {
        const e=edges[Math.min(edges.length-1,Math.round(s.x/6))];
        if(e.top>H || e.bottom-e.top<25) continue;
        const bottom=s.wave<.45, y=bottom?e.bottom-.6:e.top+1, d=bottom?-1:1;
        ctx.globalAlpha=.36;ctx.fillStyle='#d8eeee';
        ctx.beginPath();ctx.moveTo(e.x-s.width*.55,y+d*.3);
        ctx.lineTo(e.x-s.width*.30,y+d*1.3);ctx.lineTo(e.x-s.width*.12,y+d*2.4);
        ctx.lineTo(e.x+s.width*.13,y+d*2.2);ctx.lineTo(e.x+s.width*.57,y+d*.1);
        ctx.lineTo(e.x+s.width*.25,y-d*1.1);ctx.closePath();ctx.fill();
        ctx.globalAlpha=.57;ctx.fillStyle=palette.light;
        inkWave(ctx,e.x-s.width*.14,y+d*2.2,s.width*.65,.66,.38);
      }
    }
    function drawWater(ctx,world={}) {
      buildSurface(world);
      const palette=colors[world.season]||colors.spring;
      const plate=world.plate;
      const iw=plate && (plate.naturalWidth||plate.videoWidth||plate.width);
      const ih=plate && (plate.naturalHeight||plate.videoHeight||plate.height);
      const sun=world.sun||{x:900,y:136};
      ctx.save();
      const waterPath=world.waterPath||surface;
      if(waterPath)ctx.clip(waterPath);
      for(let i=0;i<glints.length;i++) {
        const s=glints[i], x=s.x+Math.sin(age*.20+s.phase)*2.7;
        if(!waterAt(world,x,s.y)) continue;
        const v=Math.sin(age*s.speed+s.phase*3.2),pulse=clamp((v+.4)/1.4,0,1);
        const dep=clamp((s.y-145)/310,0,1);
        const len=s.width*(.55+dep*.65)*(1+.15*Math.sin(s.phase+age*.44)+Math.abs(air)*.10);
        const y=s.y+Math.sin(s.phase+age*.58)*.52;
        if(iw>0 && ih>0 && i%2===0) {
          const shift=Math.sin(age*(.9+s.speed)+s.phase)*(1+Math.abs(air)*.75);
          ctx.globalAlpha=.29;
          ctx.drawImage(plate,x/W*iw,y/H*ih,len/W*iw,(1.0+dep)/H*ih,x+shift,y+.35,len,1.0+dep);
        }
        if(pulse<.05) continue;
        const sunlit=Math.exp(-(((x-sun.x)/(210+dep*190))**2));
        ctx.fillStyle=s.tint<.25?palette.dark:sunlit>.30?palette.light:palette.sky;
        ctx.globalAlpha=(s.tint<.25?.14:.18+sunlit*.21)*pulse*(1-wet*.25);
        inkWave(ctx,x,y,len*(.38+pulse*.62),s.weight*(.70+dep*.54),Math.sin(s.phase+age*.66)*.63);
        if(s.tint>.68 && pulse>.49) {
          ctx.globalAlpha*=.64;
          inkWave(ctx,x+len*.35,y+1.6+dep,len*.40,s.weight*.61,.27);
        }
      }
      if(world.season==='winter')drawShelf(ctx,palette);
      drawRings(ctx,palette,world);
      ctx.restore();
    }
    function drawReeds(ctx,palette,season) {
      if(!stands) return;
      for(const stand of stands) {
        for(const b of stand.blades) {
          const x=stand.x+b.spread,y=stand.y-Math.abs(b.spread)*.065;
          const sway=Math.sin(age*(.73+b.seed*.17)+stand.x*.018+b.seed*.8);
          const h=b.height*(season==='winter'?.80:1), lean=b.lean+air*h*.14+sway*(.5+Math.abs(air)*1.7);
          const tx=x+lean,ty=y-h;
          ctx.fillStyle=b.seed<.38?palette.tip:palette.reed;
          ctx.globalAlpha=b.seedhead?.81:.67;
          ctx.beginPath();ctx.moveTo(x-.56,y);ctx.quadraticCurveTo(x+lean*.23-.5,y-h*.58,tx,ty);
          ctx.quadraticCurveTo(x+lean*.33+.62,y-h*.52,x+.56,y);ctx.fill();
          if(!b.seedhead) continue;
          ctx.save();ctx.translate(tx,ty);ctx.rotate(lean*.025);
          ctx.lineCap='round';ctx.strokeStyle=season==='winter'?'#a39076':'#8e7351';
          ctx.lineWidth=1.55;ctx.beginPath();ctx.moveTo(0,.75);ctx.lineTo(0,-2.6-b.seed*1.8);ctx.stroke();
          if(season==='winter'){ctx.strokeStyle='#f1efe2';ctx.lineWidth=.8;ctx.beginPath();ctx.moveTo(-.3,-3.6);ctx.lineTo(.2,-4.5);ctx.stroke();}
          ctx.restore();
        }
      }
    }
    function drawCanopy(ctx,world) {
      if(!Array.isArray(world.canopies)||world.paintCanopy===false||world.season==='summer')return;
      const s=world.season;
      for(const canopy of world.canopies) {
        if(!canopy.rx||!canopy.ry)continue;
        for(const f of canopyBits) {
          const x=canopy.x+Math.cos(f.angle)*f.radius*canopy.rx;
          const y=canopy.y+Math.sin(f.angle)*f.radius*canopy.ry;
          ctx.globalAlpha=s==='winter'?.43:.47;
          ctx.fillStyle=s==='winter'?'#f6f0df':s==='autumn'?(f.phase>3?'#c77841':'#ddb565'):(f.phase>3?'#f7d9c3':'#eedbc1');
          const w=f.length*(s==='winter'?1.6:1);
          inkWave(ctx,x+Math.sin(age*.5+f.phase)*.28,y,w,s==='winter'?1.7:2.3,1);
        }
      }
    }
    function drawPollen(ctx,world) {
      const season=world.season||'spring';
      const dusk=world.dusk===true || Number(world.dusk)>.4;
      const total=season==='winter'?Math.min(52,Math.round(25+wet*27)):
        season==='summer'?10:season==='autumn'?19:15;
      const list=paper.slice(0,total);
      for(const p of list) {
        const scale=p.length*(.5+p.z*.62);
        if(season==='winter') {
          ctx.fillStyle=p.z>.63?'#fffae9':'#d5e8e6';
          ctx.globalAlpha=.35+p.z*.47;ctx.beginPath();
          ctx.moveTo(p.x-scale*.72,p.y);ctx.quadraticCurveTo(p.x-.15*scale,p.y-1.7*scale,p.x+.84*scale,p.y-.68*scale);
          ctx.quadraticCurveTo(p.x+.94*scale,p.y+.88*scale,p.x,p.y+scale*1.1);ctx.fill();
          continue;
        }
        if(season==='summer') {
          const glow=dusk?Math.max(0,Math.sin(age*.82+p.phase*5))**2:0;
          ctx.fillStyle=dusk?'#ffe994':'#f1e9c4';ctx.globalAlpha=dusk?.25+glow*.65:.42;
          inkWave(ctx,p.x,p.y,scale*(dusk?2.4:1.7),scale*.8,.4);
          continue;
        }
        ctx.save();ctx.translate(p.x,p.y);ctx.rotate(p.floating?Math.sin(p.phase)*.26:Math.sin(p.tilt)*.88+p.phase);
        const w=(season==='spring'?1.9:2.6)*scale;
        const h=w*(p.floating?.29:.72)*(.55+.45*Math.abs(Math.cos(p.tilt)));
        ctx.globalAlpha=(p.floating?.62:.54+p.z*.29)*(p.floating?clamp(3.5-p.float,0,1):1);
        ctx.fillStyle=season==='spring'?(p.hue>.58?'#f9e6cf':'#edb7ab'):(p.hue<.4?'#dcab5c':p.hue<.77?'#bc784b':'#a76453');
        ctx.beginPath();ctx.moveTo(-w,0);ctx.bezierCurveTo(-w*.4,-h*1.4,w*.59,-h,w,.12*h);
        if(season==='spring')ctx.bezierCurveTo(w*.48,-h*.05,w*.70,h*.62,w*.35,h*.78);
        ctx.quadraticCurveTo(-w*.18,h*1.06,-w,0);ctx.fill();
        if(season==='autumn'){ctx.globalAlpha*=.75;ctx.strokeStyle='#89674f';ctx.lineWidth=.40;ctx.beginPath();ctx.moveTo(-w*1.25,.15);ctx.quadraticCurveTo(-.1,-h*.27,w*.55,0);ctx.stroke();}
        ctx.restore();
      }
    }
    function drawRain(ctx,world) {
      if(wet<.015)return;
      const shade=ctx.createLinearGradient(0,0,0,H);
      shade.addColorStop(0,'rgba(65,78,98,.29)');shade.addColorStop(.74,'rgba(69,85,94,.06)');shade.addColorStop(1,'rgba(85,95,103,.12)');
      ctx.globalAlpha=wet;ctx.fillStyle=shade;ctx.fillRect(0,0,W,H);
      if(world.season!=='winter') {
        const n=Math.ceil(wet*rainDrops.length), slope=air*.12+.035;
        ctx.lineCap='round';
        for(let group=0;group<3;group++) {
          ctx.beginPath();ctx.strokeStyle=group===2?'#eef1dc':'#d4e2df';
          ctx.globalAlpha=wet*(.25+group*.09);ctx.lineWidth=.51+group*.20;
          for(let i=group;i<n;i+=3){
            const d=rainDrops[i], h=4.8+d.depth*(6.3+wet*3.6);
            ctx.moveTo(d.x,d.y);ctx.lineTo(d.x-h*slope,d.y-h);
          }
          ctx.stroke();
        }
      }
      if(lightning>0 && bolt) {
        const pulse=(lightning/.56)**3;
        const glow=ctx.createRadialGradient(bolt[0][0][0],0,3,bolt[0][0][0],0,640);
        glow.addColorStop(0,'rgba(244,241,218,.42)');glow.addColorStop(1,'rgba(218,225,229,0)');
        ctx.globalAlpha=pulse;ctx.fillStyle=glow;ctx.fillRect(0,0,W,H);
        for(let i=0;i<bolt.length;i++){
          const strand=bolt[i];ctx.beginPath();ctx.moveTo(...strand[0]);for(const pt of strand.slice(1))ctx.lineTo(...pt);
          ctx.lineWidth=i===0?1.08:.63;ctx.globalAlpha=pulse*(i===0?.77:.52);ctx.strokeStyle='#faf5dd';ctx.stroke();
        }
      }
    }
    function drawAir(ctx,world={}) {
      buildSurface(world);
      ctx.save();
      drawCanopy(ctx,world);drawReeds(ctx,colors[world.season]||colors.spring,world.season);
      drawRain(ctx,world);drawPollen(ctx,world);
      ctx.restore();
    }
    return {step,drawWater,drawAir,ripple};
  }
  globalThis.PondAtmosphere=Object.freeze({create});
})();
