/* Grass-bank plants, rabbits and tree squirrels, in 1600 × 450 scene coordinates. */
(() => {
  'use strict';
  const DAY_SECONDS = 75, TAU = Math.PI * 2;
  const clamp = (n, lo, hi) => Math.max(lo, Math.min(hi, n));
  const lerp = (a, b, n) => a + (b-a)*n;
  const ease = n => n*n*(3-2*n);
  const defaultShore = {
    rabbitPath:[[143,328],[202,345],[271,351],[338,365],[405,374],[455,379]],
    branchPath:[[140,249],[147,224],[160,195],[176,169],[202,158],[232,149],[262,133],[288,127]],
    beds:[[135,350,63,10],[252,363,63,12],[357,379,68,11],[415,388,38,8]],
  };
  const palettes = {
    spring:{stem:'#678357',dark:'#496c54',leaf:'#a8b777',bloom:['#fff1ca','#ecc1ad','#bcc5d6','#f2d287'],heart:'#c8954f'},
    summer:{stem:'#607e4f',dark:'#416649',leaf:'#a0b270',bloom:['#e99781','#fff0ba','#94b9d4','#d7a9c0'],heart:'#d6a349'},
    autumn:{stem:'#887353',dark:'#626647',leaf:'#aa985a',bloom:['#d4aec1','#efcd78','#c18b82','#f8e3b5'],heart:'#a66f40'},
    winter:{stem:'#9a8c85',dark:'#76756e',leaf:'#aaa799',bloom:['#dbd3c4','#c9b9a7','#b5acaf','#e2d7c6'],heart:'#a39486'}
  };
  const cache = new Map();
  function shape(ctx, data, fill, line, width=.9) {
    let path=cache.get(data);
    if(!path){path=new Path2D(data);cache.set(data,path);}
    if(fill){ctx.fillStyle=fill;ctx.fill(path);}
    if(line){ctx.strokeStyle=line;ctx.lineWidth=width;ctx.lineJoin='round';ctx.lineCap='round';ctx.stroke(path);}
  }
  function ellipse(ctx,x,y,rx,ry,color,angle=0) {
    ctx.fillStyle=color;ctx.beginPath();ctx.ellipse(x,y,Math.max(.01,rx),Math.max(.01,ry),angle,0,TAU);ctx.fill();
  }
  function wash(ctx,x0,y0,x1,y1,light,mid,dark){
    const brush=ctx.createLinearGradient(x0,y0,x1,y1);
    brush.addColorStop(0,light);brush.addColorStop(.55,mid);brush.addColorStop(1,dark);return brush;
  }
  function rabbitEar(ctx, x,y,angle,length,shade,lining) {
    ctx.save();ctx.translate(x,y);ctx.rotate(angle);ctx.scale(1,length);
    shape(ctx,'M-2.6 1C-5-6-6-17-3.4-24C-2.2-27.3-.1-28 1.4-25.2C4.1-19.3 3.9-9.2 2.2-1Z',shade,'#685449',.8);
    shape(ctx,'M-1.5-4C-3.3-12.1-3.8-20.2-1.9-23.8C.1-22.2 1.6-13.4.6-6Z',lining);
    shape(ctx,'M-2.8-16.9Q-3.5-22.6-2.1-25.2',null,'#f3d9b5',.63);
    ctx.restore();
  }
  function rabbit(ctx, animal, now, hop) {
    const pale=animal.coat===0, fur=pale?'#dbc3a1':'#b29375', dark=pale?'#9f7e62':'#806957',
      rear=pale?'#b59a7e':'#927a65', cream=pale?'#f3e4c9':'#ead6b4', ink='#69564a';
    const sniff=animal.alert>0?Math.sin(now*8)*.8:Math.sin(now*2.1+animal.phase)*.5;
    const eat=!hop && animal.alert<=0 ? Math.pow(Math.max(0,Math.sin(now*.49+animal.phase)),6) : 0;
    ctx.scale(1+hop*.065,1-hop*.04);
    /* The rear feet fold forward at rest; the hind legs extend behind on a jump. */
    ctx.save();ctx.translate(-9,-6);ctx.rotate(hop*.76);
    shape(ctx,'M0-7C-7-7-10-1-8 3C-13 4-16 5-15 7C-13 8-6 8-1 6C5 4 9 0 8-3Z',rear,ink,.8);ctx.restore();
    shape(ctx,'M-17-17C-21-21-28-20-29-15Q-31-9-26-8Q-23-5-18-8Z',cream,'#9a806c',.75);
    shape(ctx,'M-27.4-15Q-25-19-20.8-18.1',null,'#f7ead0',1.2);
    shape(ctx,'M-21-8C-25-14-23-23-16-28C-8-33 2-30 7-25C11-22 16-22 18-17C21-9 14-5 7-4C-3-1-14-2-21-8Z',wash(ctx,-5,-29,1,-2,pale?'#e8d4b1':'#c6ab8d',fur,rear),ink,.88);
    shape(ctx,'M-21-13C-19-23-14-26-8-26C-4-27-1-24-1-21C-8-23-14-18-14-10L-16-7Q-20-8-21-13Z',rear);
    shape(ctx,'M-16-6C-10-4-5-4 2-6C8-9 11-16 15-17C18-13 15-6 10-4Q0 0-10-1Z',cream);
    shape(ctx,'M-18-8Q-19-18-11-21M-16-20L-13-22M-12-24L-8.5-24.5',null,dark,.86);
    shape(ctx,'M-14-25l3-1.6m3.5.2 3-.1m2.5 1.1 1.5.8',null,cream,.9);
    shape(ctx,'M-7-18l2.2-1.3m-.2 3.2 1.9-1.1m2.1-1.9 2-.7m-1.7 4.1 2.8-1.8m1.4-2.2 1.7-.6',null,pale?'#c0a188':'#a88b72',.54);
    ctx.save();ctx.translate(-7,-6);ctx.rotate(hop*.8);
    shape(ctx,'M-6-1Q-6-6 1-8Q10-7 7-3L1 1Q7-.4 10 1Q13 3 8 4L-3 4Q-9 4-6-1Z',fur,ink,.88);
    shape(ctx,'M2.4 2Q6.8 1 7.7 2.7M.1 2.6L3.7 2.6',null,'#9c816d',.63);ctx.restore();
    ctx.save();ctx.translate(12,-10);ctx.rotate(-hop*.54);
    shape(ctx,'M-4-3Q-1-5 2-3Q3 1 2 5L6 6Q8 8 5 8.5L-.6 8Q-3 7-3 4Z',cream,ink,.73);ctx.restore();
    ctx.save();ctx.translate(10,-24+eat*3+sniff*.3);ctx.rotate(eat*.55-hop*.06);
    const twitch=animal.alert>0?Math.sin(now*12)*.12:Math.pow(Math.max(0,Math.sin(now*1.23+animal.phase)),14)*.18;
    rabbitEar(ctx,0,-3,-.27+twitch-hop*.40,.81,rear,'#c49a92');
    rabbitEar(ctx,4,-3,.05-twitch*.52-hop*.41,.97,fur,'#d5a49a');
    shape(ctx,'M-5-4C-1-10 6-10 11-7Q16-4 17 1L21 3Q21.5 6 18 8Q15 10 11 9C7 14 0 10-4 7Q-7 4-5-4Z',fur,ink,.9);
    shape(ctx,'M18 1.9Q16 4 11 5Q8 6 7 9.4Q11 12 15.6 9L19.4 7.5Q21.3 5.4 20 3.2Z',cream);
    shape(ctx,'M.7 7Q3 9 6 8.5M0 5l2.5 1',null,rear,.8);
    const blinking=Math.cos(now*1.41+animal.phase)>.998;
    if(blinking){shape(ctx,'M8.7-3.2Q10.1-2 11.8-3.1',null,'#443e35',1);}
    else{ellipse(ctx,10.2,-3.25,1.78,2.12,'#443e35',-.14);ellipse(ctx,10.75,-4, .57,.57,'#fff4d8');}
    ellipse(ctx,20.2,3.6,1.45,.9,'#97766b',-.12);
    shape(ctx,'M18.6 6q-1.4 1.7-3.3 1.25M16 5.4l7.4-.8m-7 2.2 6.2.9',null,'#a78d76',.54);
    ctx.restore();
  }
  function squirrel(ctx,a,now,leap) {
    const fur=a.coat===0?'#ad613b':'#bd7449', chest='#edc99a', shadow='#894c37', outline='#704733';
    const chew=Math.sin(now*4+a.phase),sit=1-leap;
    /* Tail anchored at the rump. Large outer brush contours keep it readable against foliage. */
    ctx.save();ctx.translate(-6,-9);ctx.rotate(Math.sin(now*1.65+a.phase)*.053-leap*.33);
    shape(ctx,'M1 1C-7 5-22 5-27-4C-34-17-24-36-14-37C-7-40-2-37-3-34C3-35 8-31 5-29C10-27 8-22 4-20Q6-25 .8-25Q1-21-4-20Q-9-20-10-18C-5-19-6-16-9-15C-16-11-18-4-13-2Q-6 3-1-4Z',wash(ctx,-22,-36,-7,4,'#d2905f',fur,shadow),outline,.88);
    shape(ctx,'M-23.8-10C-25-23-16.5-33-10-34Q-13-30-13-27Q-7.8-31-.7-29.2Q-6.7-28-10.4-24.7Q-10-24.8-7.4-24.2C-13-20.3-19.5-16-20.5-9.2Z','#cf8b59');
    shape(ctx,'M-26.2-5.5Q-28.3-13-24.8-20.2M-22.6-17Q-20-25-15-28M-23.5-4Q-21.2.7-15.9 1.7M-17.5-12.4Q-14.7-17.6-11.6-18.9',null,shadow,.9);
    shape(ctx,'M-24-22.7Q-20-30.8-15.8-32.4M-21.6-22Q-19.8-26-16.8-28.1M-10-33.3Q-6-35.1-3.3-33.7',null,'#e4ab76',.93);
    ctx.restore();
    ctx.save();ctx.rotate(leap*.26);
    shape(ctx,'M-10-1C-18-2-19-11-15-17Q-11-24-3-23Q3-27 5-31C11-32 14-24 11-16L8-8Q5-1-2 0Z',wash(ctx,-5,-25,5,-2,'#ce8d60',fur,shadow),outline,.9);
    shape(ctx,'M-8.6-22.6l2.8-.7m.9.6 2.2-.4m-9.3 4.3 2-1.3m1.5-.7 1.4-.5',null,'#db9c72',.57);
    shape(ctx,'M4-27Q8-29 11-26Q14-20.5 8.4-12.9Q4.9-6.2-.8-5.7Q-2.5-9 1-15Z',chest);
    shape(ctx,'M-15.6-8.2Q-16.3-16.3-10.4-18.1Q-4.6-19.8-.6-15',null,shadow,.9);
    ctx.save();ctx.translate(-6,-4);ctx.rotate(leap*.93);
    shape(ctx,'M-6-4Q-3-10 2-7Q5-5 4-2L1.5.8L9.6 1.4Q13 3.8 8.4 4.8L-3 4Q-9 2-6-4Z',fur,outline,.85);
    shape(ctx,'M4.5 3l5.5.6M3.5 1.9l4.9.45',null,'#86543e',.57);ctx.restore();
    ctx.save();ctx.translate(6,-18);ctx.rotate(-leap*.3);
    shape(ctx,'M0 0Q3-1 4 1L6 4L11 1L11 3Q10.4 4.6 6 7Q4.6 8.2 2.9 6.2L-.9 3Z',fur,outline,.7);ctx.restore();
    ctx.save();ctx.translate(7,-29+sit*.25*chew);ctx.rotate(-leap*.13+Math.sin(now*.84+a.phase)*.025);
    shape(ctx,'M-5.3-4.1Q-8.1-12.9-7-16.9L-5-14.2L-4-15.9Q-.6-10.3-.5-5.7Z',shadow,outline,.7);
    shape(ctx,'M.4-5Q-.6-14 1.6-18L2.6-14.6L4.3-17.4Q6.8-10.3 5.4-4.9Z',fur,outline,.75);
    shape(ctx,'M1.7-8Q1.4-11.8 2.3-13.6Q4.2-11 3.9-8.4Z','#d49a7e');
    shape(ctx,'M-6.9-3.7Q-5.6-8.5 1.6-9Q8-9.7 10.1-5.2L12.6-2.1L17.4.5Q17.3 3 14.1 4.1Q10.9 7.9 5.8 7.1Q-.5 9.1-5.1 5.5Q-9 2-6.9-3.7Z',fur,outline,.9);
    shape(ctx,'M16.7.3Q11.4.3 9.4 2.8Q7.3 5 4.6 4.9Q3.2 6.1 2.7 7.8Q10.1 9.8 14.1 4.1Q17 3 16.7.3Z',chest);
    ellipse(ctx,6.8,-3.6,1.7,1.85,'#442f2a');ellipse(ctx,7.35,-4.25,.5,.52,'#f9e6c1');
    ellipse(ctx,16.7,.65,1.23,.92,'#624032');shape(ctx,'M14.2 3.5q-1.2 1.4-3.3 1.45',null,outline,.6);
    ctx.restore();
    if(a.nut&&sit>.8){
      ctx.save();ctx.translate(16.3,-17.1+chew*.22);ctx.rotate(-.3);
      shape(ctx,'M-2-1.5Q-3.4 1 .2 4Q2.8 2.3 2.7-1.5Z','#b78d5d','#745138',.55);
      shape(ctx,'M-3.2-.9Q-3.4-4 0-3.8Q3-4 3.7-.9Q.3.3-3.2-.9Z','#876542');ctx.restore();
    }
    ctx.restore();
  }
  const metrics=new WeakMap();
  function track(points) {
    if(metrics.has(points))return metrics.get(points);
    const distances=[0];
    for(let i=1;i<points.length;i++)distances.push(distances[i-1]+Math.hypot(points[i][0]-points[i-1][0],points[i][1]-points[i-1][1]));
    const result={distances,length:Math.max(1,distances[distances.length-1])};metrics.set(points,result);return result;
  }
  function along(points,t) {
    const m=track(points),d=clamp(t,0,1)*m.length;
    let i=1;while(i<points.length-1&&m.distances[i]<d)i++;
    const a=points[i-1], b=points[i], n=(d-m.distances[i-1])/(m.distances[i]-m.distances[i-1]||1);
    return {x:lerp(a[0],b[0],n),y:lerp(a[1],b[1],n),angle:Math.atan2(b[1]-a[1],b[0]-a[0])};
  }
  function layout(w) {
    const s=w?.shore||defaultShore;
    return {rabbitPath:s.rabbitPath||defaultShore.rabbitPath,branchPath:s.branchPath||defaultShore.branchPath,beds:s.beds||defaultShore.beds};
  }
  function place(a,geo){
    const pts=a.kind==='rabbit'?geo.rabbitPath:geo.branchPath;
    const p=along(pts,a.t),arch=a.duration?Math.sin(Math.PI*clamp(a.elapsed/a.duration,0,1)):0;
    const scale=(a.kind==='rabbit'?.77:.74)*(a.size||1)*(.50+.5*ease(clamp(a.age/(a.kind==='rabbit'?7:11),0,1)));
    const jump=(a.kind==='rabbit'?9:5)*arch*(a.alert>0?1.35:1)*scale;
    return {...p,arch,scale,jump};
  }
  function stem(ctx,fx,fy,p,world,now) {
    const season=palettes[world.season]?world.season:'spring',pal=palettes[season],sleep=season==='winter';
    const age=p.age,grow=clamp((age+.045)/1.25,.035,1);
    const opened=clamp((age-.68)/.65,0,1);
    const dry=age>3.7,sway=Math.sin(now*.94+p.phase)*(.6+Math.min(2,Math.abs(world.wind||0))*.5);
    const h=p.height*(sleep?.66:1)*grow,w=sway*grow+p.lean*grow, color=pal.bloom[p.kind];
    const k=p.kind;
    ctx.save();ctx.translate(fx,fy);
    ctx.strokeStyle=pal.stem;ctx.lineWidth=.7+grow*.48;ctx.lineCap='round';
    ctx.beginPath();ctx.moveTo(0,0);ctx.quadraticCurveTo(w*.8-1,-h*.45,w,-h);ctx.stroke();
    if(!sleep&&!dry){
      ctx.save();ctx.translate(w*.37,-h*.29);ctx.scale(grow,grow);ctx.rotate(-.12);
      shape(ctx,'M0 0Q-6-.3-8.3-5.8Q-2.2-5.1 0 0Z',pal.dark);
      shape(ctx,'M-.6-.3L-5.9-4',null,pal.leaf,.5);
      ctx.translate(w*.31,-h*.21);shape(ctx,'M0 .6Q1.8-4.9 7.5-6.8Q7.3-1.7 0 .6Z',pal.leaf);ctx.restore();
    }
    ctx.translate(w,-h);
    if(sleep||dry){
      for(let j=-1;j<=1;j++){
        ctx.strokeStyle=pal.stem;ctx.lineWidth=.7;ctx.beginPath();ctx.moveTo(0,1);ctx.lineTo(j*1.65,-2-Math.abs(j)*.5);ctx.stroke();
        ellipse(ctx,j*1.65,-2.4-Math.abs(j)*.5,.72,1.22,pal.heart,j*.22);
      }
    }else if(opened<.12){
      ellipse(ctx,0,0,1.22*grow,2.22*grow,pal.dark,-.19);if(age>.5)ellipse(ctx,.15,-1.3,1.1*grow,1.4*grow,color,-.24);
    }else{
      ctx.save();ctx.rotate(p.phase*.26+sway*.058);
      const petals=[6,5,5,9][k],sz=(1.8+p.flowerSize)*(.3+.7*opened);
      for(let j=0;j<petals;j++){
        ctx.save();ctx.rotate(j*TAU/petals);
        ellipse(ctx,0,-sz*.68,sz*(k===3?.29:.56),sz*.94,color,.02);
        if(j%2===0&&sz>2.4)ellipse(ctx,.05,-sz*.70,sz*.11,sz*.41,'rgba(255,252,226,.47)');
        ctx.restore();
      }
      ellipse(ctx,0,0,sz*.45,sz*.41,pal.heart);ctx.restore();
    }
    ctx.restore();
  }
  function create(options={}) {
    const saved=options.saved?.version===1?options.saved:null;
    let rng=Number(saved?.rng??options.seed??18471)>>>0;
    if(!rng)rng=18471;
    function rand(){rng^=rng<<13;rng^=rng>>>17;rng^=rng<<5;return (rng>>>0)/4294967296;}
    const between=(a,b)=>lerp(a,b,rand());
    let now=Number(saved?.now)||0, day=Number(saved?.day)||0, serial=Number(saved?.serial)||1;
    let totals={rabbits:0,squirrels:0,flowers:0,...saved?.totals};
    let animals=Array.isArray(saved?.animals)?saved.animals.map(a=>({...a})):null;
    let plants=Array.isArray(saved?.plants)?saved.plants.map(p=>({...p})):[];
    let gardensInitialized=!!saved?.gardensInitialized,previousSeason=saved?.season||'spring', geo=layout();
    const storedTime=Number(saved?.storedTime);
    let catchup=storedTime>0?clamp((Date.now()-storedTime)/1000,0,3600*3):0;
    function animal(kind,t,age,sex) {
      const a={id:serial++,kind,t,age,sex,coat:Math.floor(rand()*2),size:between(.93,1.08),direction:rand()<.5?-1:1,
        wait:between(1,6),from:t,to:t,elapsed:0,duration:0,phase:rand()*TAU,burst:0,alert:0,
        nextLitter:day+between(4,8),retire:between(46,74),nut:rand()<.68};
      return a;
    }
    if(!animals) {
      animals=[animal('rabbit',.48,9,'f'),animal('rabbit',.79,4.1,'m'),animal('squirrel',.65,13,'f'),animal('squirrel',.20,6.8,'m')];
      animals[0].direction=1;animals[2].direction=1;
      animals[1].coat=1-animals[0].coat;animals[3].coat=1-animals[2].coat;
    }
    function makeSprout(bed,u,v,age,k) {
      return {id:serial++,bed,u,v,age,kind:k??Math.floor(rand()*4),height:between(9,21),flowerSize:between(.45,1.35),lean:between(-2.8,2.8),phase:rand()*TAU,seeded:false};
    }
    function initializeBeds(){
      if(gardensInitialized)return;
      geo.beds.forEach((bed,bi)=>{
        for(let j=0;j<7;j++){const ang=rand()*TAU,rad=Math.sqrt(rand())*.88;
          plants.push(makeSprout(bi,Math.cos(ang)*rad,Math.sin(ang)*rad,between(.25,3.55),(j+bi)%4));
        }
      });gardensInitialized=true;
    }
    function ecologicalTick(amount,season) {
      day+=amount;
      for(const a of animals)a.age+=amount;
      for(const kind of ['rabbit','squirrel']){
        const group=animals.filter(a=>a.kind===kind),mature=kind==='rabbit'?7:11,cap=kind==='rabbit'?5:4;
        const parents=group.filter(a=>a.age>=mature);
        const mother=parents.find(a=>a.sex==='f'&&day>=a.nextLitter);
        if(mother&&parents.some(a=>a.sex==='m')&&group.length<cap&&season!=='winter'){
          const n=animal(kind,clamp(mother.t+between(-.07,.07),.08,.92),0,group.filter(a=>a.sex==='f').length>group.length/2?'m':'f');
          animals.push(n);mother.nextLitter=day+between(8,13);totals[kind==='rabbit'?'rabbits':'squirrels']++;
        }
        /* Keep established breeding pairs until a young adult can take their place. */
        for(const old of group)if(old.age>old.retire&&parents.some(a=>a.id!==old.id&&a.sex===old.sex&&a.age<old.age))animals=animals.filter(a=>a.id!==old.id);
      }
      if(season!=='winter'){
        plants.forEach(p=>p.age+=amount*(season==='autumn'?.70:1));
        const children=[];
        for(const p of plants){
          if(!p.seeded&&p.age>=3.7){
            p.seeded=true;
            if(plants.length+children.length<64){
              let u=clamp(p.u+between(-.32,.32),-.90,.90),v=clamp(p.v+between(-.38,.38),-.85,.85);
              const radius=Math.hypot(u,v);if(radius>.97){u*=.95/radius;v*=.95/radius;}
              children.push(makeSprout(p.bed,u,v,0,p.kind));totals.flowers++;
            }
          }
        }
        plants=plants.filter(p=>p.age<5.3).concat(children);
        if(!plants.length){gardensInitialized=false;initializeBeds();}
      }
    }
    function hop(a,geo,escape) {
      const path=a.kind==='rabbit'?geo.rabbitPath:geo.branchPath;
      if(a.t<.09)a.direction=1;else if(a.t>.91)a.direction=-1;
      else if(!escape&&!a.burst&&rand()<.33)a.direction*=-1;
      a.from=a.t;
      a.to=clamp(a.t+a.direction*between(a.kind==='rabbit'?8:6,escape?31:20)/track(path).length,.035,.965);
      a.duration=a.kind==='rabbit'?between(.4,.66):between(.22,.38);
      a.elapsed=0;
    }
    function step(dt,world={}){
      if(!Number.isFinite(dt)||dt<=0)return;
      geo=layout(world);initializeBeds();
      const season=palettes[world.season]?world.season:'spring';
      previousSeason=season;
      const growth=clamp(Number.isFinite(world.growthRate)?world.growthRate:1,0,120);
      let elapsedDays=(Math.min(3*3600,dt)*growth+catchup)/DAY_SECONDS;catchup=0;
      while(elapsedDays>1e-7){const part=Math.min(.33,elapsedDays);ecologicalTick(part,season);elapsedDays-=part;}
      const frame=Math.min(dt,.2);now+=frame;
      for(const a of animals){
        a.alert=Math.max(0,a.alert-frame);
        if(a.duration){
          a.elapsed+=frame;const f=clamp(a.elapsed/a.duration,0,1);
          a.t=lerp(a.from,a.to,ease(f));
          if(f>=1){a.duration=0;a.wait=a.burst>0?between(.06,.19):between(2.6,9);if(a.burst>0)a.burst--;}
        }else if((a.wait-=frame)<=0){
          if(!a.burst)a.burst=Math.floor(between(1,4));
          hop(a,geo,a.alert>0);
        }
      }
    }
    function draw(ctx,world={}){
      geo=layout(world);initializeBeds();
      ctx.save();ctx.lineCap='round';ctx.lineJoin='round';
      const layers=[];
      for(const p of plants){
        const bed=geo.beds[p.bed%geo.beds.length];if(!bed)continue;
        layers.push({p,x:bed[0]+p.u*bed[2],y:bed[1]+p.v*bed[3]});
      }
      for(const a of animals){const pos=place(a,geo);layers.push({a,...pos});}
      layers.sort((a,b)=>a.y-b.y);
      for(const layer of layers){
        if(layer.p){stem(ctx,layer.x,layer.y,layer.p,world,now);continue;}
        const a=layer.a,r=a.kind==='rabbit',s=layer.scale;
        if(r){ellipse(ctx,layer.x-1,layer.y+1.5,(19-layer.arch*3)*s,3.2*s,'rgba(52,62,43,.16)');}
        ctx.save();ctx.translate(layer.x,layer.y-layer.jump);
        if(!r){
          let tangent=layer.angle;if(tangent>Math.PI/2)tangent-=Math.PI;if(tangent< -Math.PI/2)tangent+=Math.PI;
          ctx.rotate(clamp(tangent,-1.30,1.30)*(.68+layer.arch*.18));
        }
        const pth=r?geo.rabbitPath:geo.branchPath;
        const flip=along(pth,clamp(a.t+.005,0,1)).x<along(pth,clamp(a.t-.005,0,1)).x?-1:1;
        ctx.scale(a.direction*flip*s,s);
        if(r)rabbit(ctx,a,now,layer.arch);else squirrel(ctx,a,now,layer.arch);
        ctx.restore();
      }ctx.restore();
    }
    function plant(x,y,world) {
      if(world)geo=layout(world);initializeBeds();
      if(!Number.isFinite(x)||!Number.isFinite(y)||plants.length>=82)return false;
      let idx=-1,best=1;
      geo.beds.forEach((b,i)=>{const d=((x-b[0])/b[2])**2+((y-b[1])/b[3])**2;if(d<=best){best=d;idx=i;}});
      if(idx<0)return false;const b=geo.beds[idx];
      plants.push(makeSprout(idx,(x-b[0])/b[2],(y-b[1])/b[3],.16));totals.flowers++;
      return true;
    }
    function tap(x,y,world) {
      if(world)geo=layout(world);
      for(const a of [...animals].reverse()){
        const p=place(a,geo),r=a.kind==='rabbit',hitX=p.x+(r?0:-4)*p.scale,hitY=p.y-p.jump-(r?19:24)*p.scale;
        if(((x-hitX)/(29*p.scale+3))**2+((y-hitY)/((r?28:27)*p.scale+3))**2>1)continue;
        a.alert=3.8;a.wait=.25;a.burst=r?2:4;
        if(x<hitX)a.direction=1;else a.direction=-1;
        if(a.t<.20)a.direction=1;else if(a.t>.80)a.direction=-1;
        return r?'草兔竖起了耳朵':'松鼠抱紧松果，沿着树枝跑开了';
      }
      return plant(x,y,world)?'种下一粒野花种子':false;
    }
    function summary() {
      return {rabbits:animals.filter(a=>a.kind==='rabbit').length,squirrels:animals.filter(a=>a.kind==='squirrel').length,
        young:animals.filter(a=>a.age<(a.kind==='rabbit'?7:11)).length,flowers:plants.length,
        blooming:previousSeason==='winter'?0:plants.filter(p=>p.age>=.68&&p.age<3.7).length,
        births:{rabbit:totals.rabbits,squirrel:totals.squirrels},newFlowers:totals.flowers,day};
    }
    function save(){
      return {version:1,rng,now,day,serial,storedTime:Date.now(),season:previousSeason,gardensInitialized,totals:{...totals},
        animals:animals.map(a=>({...a})),plants:plants.map(p=>({...p}))};
    }
    return {step,draw,tap,plant,save,summary};
  }
  (typeof window!=='undefined'?window:globalThis).PondShore={create,defaultShore};
})();
