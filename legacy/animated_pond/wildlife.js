/* Hand-painted residents of the pond. All coordinates are in the 1600 × 450 illustration. */
(() => {
  'use strict';

  const TAU = Math.PI * 2;
  const clamp = (n, lo, hi) => Math.min(hi, Math.max(lo, n));
  const finite = (n, fallback) => Number.isFinite(n) ? n : fallback;
  const angleDiff = (a, b) => Math.atan2(Math.sin(a - b), Math.cos(a - b));
  const interpolate = (a, b, k) => a + (b - a) * k;
  const species = ['turtle', 'fish', 'shrimp', 'bird', 'dragonfly', 'butterfly', 'grasshopper'];
  const waterKinds = new Set(['turtle', 'fish', 'shrimp']);
  const limits = {turtle: 5, fish: 19, shrimp: 10, bird: 5, dragonfly: 7, butterfly: 8, grasshopper: 6};
  const maturing = {turtle: 980, fish: 540, shrimp: 450, bird: 470, dragonfly: 400, butterfly: 390, grasshopper: 430};
  const birthInterval = {turtle: 1100, fish: 520, shrimp: 450, bird: 810, dragonfly: 720, butterfly: 630, grasshopper: 670};
  const paths = new Map();

  function shape(c, d, fill, stroke, width = .8) {
    let path = paths.get(d);
    if (!path) { path = new Path2D(d); paths.set(d, path); }
    if (fill) { c.fillStyle = fill; c.fill(path); }
    if (stroke) { c.strokeStyle = stroke; c.lineWidth = width; c.stroke(path); }
  }
  function oval(c, x, y, rx, ry, color, turn = 0) {
    c.fillStyle = color; c.beginPath();
    c.ellipse(x, y, rx, ry, turn, 0, TAU); c.fill();
  }
  function line(c, coordinates, color, width) {
    c.strokeStyle = color; c.lineWidth = width; c.beginPath();
    c.moveTo(coordinates[0], coordinates[1]);
    for (let i = 2; i < coordinates.length; i += 2) c.lineTo(coordinates[i], coordinates[i+1]);
    c.stroke();
  }
  function hatch(c, x, y, length, color) {
    line(c, [x,y,x+length,y-.6], color, .55);
  }

  const shell = 'M-32 1 C-32-9-27-17-16-20 C-8-23 5-23 16-19 C26-15 32-7 31 2 C30 13 18 21 3 22 C-14 24-30 17-32 5Z';
  const shellCap = 'M-28-1 C-26-11-20-16-10-18 C2-21 15-18 23-11 C33-1 26 11 17 16 C7 21-7 20-17 16 C-23 13-29 7-28-1Z';
  const scutes = [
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
  function turtleLimb(c, x,y, fore, side, paddle, tuck) {
    c.save(); c.translate(x-tuck*(fore?2:-2),y*(1-.26*tuck));
    c.scale(1,side); c.rotate((fore?-.40:.34) + paddle * (fore?.39:.28) * side);
    c.scale(1-.54*tuck,1-.53*tuck);
    const skin=side<0?'#576f55':'#70875e';
    if (fore) {
      shape(c,'M-2-3 Q4-5 9 0 Q13 4 17 5 Q19 6 18 9 Q16 12 12 11 Q8 10 5 8 Q1 8-3 4Z',skin,'#384f45',1.2);
      shape(c,'M2-1 Q7-1 10 4 Q12 6 15 6 M5 4 Q9 5 11 8',null,'#bfba78',.85);
      line(c,[15,9,18.8,11], '#d5c797',.82); line(c,[16,8,20,9], '#d5c797',.8);
      line(c,[15.5,7,19.3,7.7],'#c0b28b',.7);
    } else {
      shape(c,'M1-3 Q-4-6-9-1 L-15 4 Q-18 6-16 8 Q-12 11-8 8 L-2 5 Q2 3 1-3Z',skin,'#3e5548',1.1);
      shape(c,'M-2-1 Q-8 0-12 5 M-12 6 L-15 7',null,'#aea977',.9);
      line(c,[-14.5,6.5,-18,7.7],'#cfc69e',.8); line(c,[-15,5,-18,5.7],'#cfc69e',.7);
    }
    c.restore();
  }
  function paintTurtle(c, a, t) {
    const tuck = a.tuck > 0 ? Math.sin(Math.min(1,a.tuck/.6)*Math.PI/2) : 0;
    const paddle = Math.sin(a.phase);
    const tail = Math.sin(a.phase*.63);
    c.save(); c.translate(-24,2); c.rotate(tail*.09);
    shape(c,'M3-4 Q-6-2-12 2 Q-17 5-21 3 Q-13 9-5 6 L3 4Z','#78845b','#445e4c',1); c.restore();
    for (const s of [-1,1]) {
      turtleLimb(c,-17,s*11,false,s,paddle*s,tuck);
      turtleLimb(c,16,s*12,true,s,-paddle*s,tuck);
    }
    c.save(); c.translate(28-17*tuck, -.7+Math.sin(t*1.2+a.id)*.35);
    c.rotate(Math.sin(a.phase*.45)*.065+a.look*.11);
    shape(c,'M-9-5 Q1-5 5-9 Q12-12 18-7 Q22-4 23 0 Q23 5 18 7 Q12 10 6 7 Q2 5-9 8Z','#819169','#415d4f',1.2);
    shape(c,'M4 4 Q11 8 21 2 Q19 8 13 8 Q6 8 2 5Z','#b9b584',null);
    shape(c,'M-4-2 Q2-1 8-5 Q14-8 20-4 M-1 4 Q4 5 10 2',null,'#d8c483',1.1);
    shape(c,'M-1 1 Q3 2 9-1',null,'#d5a25e',1.7);
    oval(c,15,-4.1,1.8,1.45,'#283e3b'); oval(c,15.45,-4.6,.57,.45,'#f4dfaa');
    oval(c,21.4,-.6,.7,.46,'#3e584d');
    shape(c,'M15 3 Q18 4 21.5 2',null,'#4e6251',.7); c.restore();
    shape(c,shell,'#626f47','#394e43',1.5);
    shape(c,shellCap,'#879455','#cdc286',1.5);
    for(const [d,col] of scutes) shape(c,d,col,'#646f42',.96);
    for(let i=0;i<26;i++) {
      const r=i*TAU/26;
      const x=-.8+29.8*Math.cos(r),y=19.3*Math.sin(r);
      line(c,[x,y,x+2.1*Math.cos(r),y+1.5*Math.sin(r)], i<13?'#465d43':'#d4ca8b',.88);
    }
    shape(c,'M-19-4 Q-15-6-13-3 M-7-8 Q-4-11-1-8 M5-4 Q10-9 13-6 M-11 8 Q-6 7-3 9 M7 11 Q11 8 14 8 M-4-15 Q2-16 5-14',null,'#d1c382',.72);
    for(const [x,y] of [[-18,0],[-4,-5],[10,-3],[-6,10],[11,10],[-18,-12],[1,-16]]) {
      hatch(c,x,y,2.1,'#a8ad6f'); hatch(c,x+.6,y+1.4,1.15,'#aeb379');
    }
    shape(c,'M-27-7 Q-21-15-14-17 M-8-19 Q2-21 10-18',null,'#e4d59c',1.03);
    shape(c,'M-25 11 Q-17 20-6 21 M13 20 Q23 16 28 9',null,'#475b41',1.05);
  }

  const koiColors=[
    ['#f0dcb3','#cc6846','#a84f42','#f6ead1','#c99a6c'],
    ['#edbb68','#bc744a','#976748','#f2d599','#c39456'],
    ['#d5d7be','#788b84','#455f62','#ece8cc','#a0aa96'],
    ['#e8ca97','#b76148','#924f40','#eed9ae','#bc9466']
  ];
  function paintKoi(c,a) {
    const p=koiColors[a.variant%koiColors.length],sway=Math.sin(a.phase)*3.5;
    const fin=Math.sin(a.phase+.7)*.10;
    c.save(); c.translate(-16,0);c.rotate(sway*.042);
    shape(c,'M2-2 Q-4-2-8-4 Q-14-8-20-9 Q-18-3-12 0 Q-15 2-20 5 Q-13 6-7 4 Q-1 2 2 2Z',p[3],p[4],.7);
    shape(c,'M-4 0 Q-12-2-16-5 M-5 1 Q-10 1-15 4',null,p[4],.55);c.restore();
    for(const side of [-1,1]){
      c.save();c.translate(8,side*3);c.scale(1,side);c.rotate(fin);
      shape(c,'M0-1 Q-6 1-10 8 Q-9 11-5 9 Q0 7 3 2Z',p[3],p[4],.65);
      shape(c,'M0 2 Q-3 4-7 8 M-1 1 Q-5 3-8 6',null,p[4],.46);c.restore();
      c.save();c.translate(-8,side*2);c.scale(1,side);
      shape(c,'M0-1 Q-5 1-7 6 Q-2 6 2 1Z',p[3],p[4],.55);c.restore();
    }
    c.beginPath();c.moveTo(23,0);c.bezierCurveTo(23,-3,17,-6.6,10,-6.9);
    c.bezierCurveTo(-2,-8.5,-10,-3.4+sway*.2,-19,-1.7+sway*.6);
    c.quadraticCurveTo(-23,sway,-20,1.8+sway*.6);
    c.bezierCurveTo(-9,2.9+sway*.2,-2,7.5,10,6.7);
    c.bezierCurveTo(16,6.2,23,3,23,0);c.closePath();c.fillStyle=p[0];c.fill();c.strokeStyle=p[4];c.lineWidth=.75;c.stroke();
    c.save();c.clip();
    if(a.variant%3!==2) {
      shape(c,'M9-8 Q13-6 12-3 Q11-1 14 1 Q17 3 15 7 L6 9 Q8 5 6 2 Q4-1 7-3 Q9-5 5-8Z',p[1],null);
      shape(c,'M-8-7 Q-1-6 1-3 Q3 1 0 3 Q-2 4-2 7 L-8 4 Q-5 1-8 0 Q-12-2-13-4Z',p[1],null);
      if(a.variant%4===0)shape(c,'M16-6 Q22-5 22-2 Q19-1 16-3Z',p[2],null);
      shape(c,'M-18-3 Q-14-3-13 0 Q-15 3-18 2Z',p[2],null);
    } else {
      shape(c,'M-17-1 Q-10-4 2-4 Q10-5 17-2 Q13-1 10 0 Q2-1-2 0 Q-8 2-13 1Z',p[1],null);
      for(const x of [-7,-2,3,8]){line(c,[x,-3,x+1,0,x,-.4],p[2],.55);}
    }
    shape(c,'M-9-2 Q0-6 8-5 M14-4 Q18-3 21-1',null,p[3],.9);
    for(const x of [-3,0,3,6,9]){hatch(c,x,2.6,1.1,p[4]);hatch(c,x+1,-2,1,p[3]);}
    c.restore();
    shape(c,'M-7-.4 Q-1-3 7-2.3 Q4 0-5 1Z',p[1],p[4],.45);
    shape(c,'M14-4 Q12 .5 14.5 4',null,p[4],.68);
    oval(c,18.6,-3.3,1.05,.9,'#354c4b');oval(c,18.6,3, .78,.55,'#586a5e');
    shape(c,'M21.3 1.5 Q24 3 25 2.5 M21-1.4 Q23-3 25-2.8',null,p[4],.5);
  }

  function paintShrimp(c,a) {
    c.save(); c.rotate(Math.sin(a.phase)*.05);
    shape(c,'M10-1 Q8-5 4-4 Q-4-6-9-2 Q-13 1-13 5 Q-10 4-8 2 Q-5 1-2 2 Q3 5 8 2 L13 0Z','#b0a17c','#6c806d',.8);
    for(let i=-8;i<5;i+=3){line(c,[i,-2,i+.8,1], '#7b8872',.56);line(c,[i+1,2,i,4.5,i+1,5], '#89937a',.55);}
    shape(c,'M9-1 Q16-6 22-3 M8-2 Q14-7 18-7 M-12 4 Q-15 4-15 7 L-11 6',null,'#a4a88b',.6);
    oval(c,8.2,-2.4,.95,.7,'#465b53');c.restore();
  }

  const birdPalettes=[
    ['#427f83','#416675','#d99a62','#d9c79a'],
    ['#778b77','#536d65','#d5af80','#e2d1a9'],
    ['#516677','#43515d','#c79573','#e3cdab']
  ];
  function paintBird(c,a,perched) {
    const p=birdPalettes[a.variant%3],beat=Math.sin(a.phase);
    if(!perched){
      c.save();c.translate(-.5,-2);c.rotate(-.5+beat*.67);
      shape(c,'M1 2 C-2-1-5-8-10-15 Q-14-20-20-22 Q-20-18-16-13 Q-14-9-11-8 Q-13-9-15-8 Q-11-3-6-1Z',p[1],'#425756',.65);c.restore();
    }
    shape(c,'M-4-.5 Q-13-1-19-5 L-15-.5 L-19 0 Q-13 2-6 3Z',p[1],'#465e5c',.65);
    shape(c,'M-10 1 Q-7-4-2-4 Q3-4 5-9 Q8-12 12-9 Q15-8 14-4 Q14 .5 9 3 Q4 9-3 7 Q-8 6-10 1Z',p[0],'#425c59',.8);
    shape(c,'M-7 4 Q-1 5 3 1 Q8 2 10-3 Q14-4 13-1 Q6 9-2 7Z',p[2],null);
    shape(c,'M7-4 Q10-1 13-4 Q11 .3 7 1Z',p[3],null);
    shape(c,'M13-7 L22-5 L14-4Z','#4f635c',null);
    if(perched){
      shape(c,'M2-3 Q-3-4-10-1 L-13 1 Q-9 3-6 3 Q-1 3 3-.5Z',p[1],'#425c59',.6);
      shape(c,'M-.5-2 Q-4-.5-10 0 M-1 .3 Q-5 2-8 2',null,'#98aca0',.65);
      shape(c,'M-3 6 L-4 9 L-7 9 M2 6 L3 9 L6 9 M3 9 L1 10',null,'#766750',.68);
    }else{
      c.save(); c.translate(.3,0);c.rotate(-.12+beat*.82);
      shape(c,'M4 1 C-4 2-5 6-11 12 Q-15 17-20 17 Q-18 13-16 9 L-19 11 Q-15 4-10 1 Q-6-3 0-3Z',p[1],'#435e5c',.75);
      shape(c,'M-3 1 Q-9 4-15 12 M-4 3 Q-7 8-12 12',null,'#90a392',.8);c.restore();
    }
    shape(c,'M7-8 Q10-10 12-8',null,'#b3c6a7',.75);
    oval(c,11.5,-6.6,1.1,.97,'#2e4549');oval(c,11.8,-6.9,.37,.32,'#f4eac7');
  }
  function paintDragonfly(c,a) {
    const w=.46+Math.abs(Math.sin(a.phase))*.54;
    for(const s of [-1,1]){
      c.save();c.scale(1,s*w);
      shape(c,'M1 0 Q-4-4-11-11 Q-13-15-9-14 Q-2-11 3-1Z','rgba(222,237,217,.73)','#859d95',.58);
      shape(c,'M0 1 Q-6-1-15-6 Q-17-9-14-10 Q-7-9 1-2Z','rgba(220,235,210,.65)','#849d95',.55);
      shape(c,'M2-1 L-9-12 M0-1 L-13-8',null,'#a7b8a9',.46);c.restore();
    }
    shape(c,'M2 0 Q-4 1-16 0 L-18-1 Q-8-2 1-2Z',a.variant%2?'#b9845c':'#619390','#526e63',.5);
    for(const x of [-4,-7,-10,-13])line(c,[x,-1.6,x,-.1],'#c2b188',.65);
    oval(c,2,-.6,3,2.1,'#577e72');oval(c,5.1,-.6,2.1,2.1,'#50756c');
    oval(c,5.6,-1.65,.9,.8,'#a4b191');
  }
  function paintButterfly(c,a) {
    const flap=.32+Math.abs(Math.sin(a.phase))*.69;
    const col=a.variant%2?'#df9b60':'#e8c574';
    for(const s of [-1,1]){
      c.save();c.scale(1,s*flap);
      shape(c,'M1 0 C3-6 10-14 14-14 Q17-9 13-5 Q9-1 2 1Z',col,'#766e50',.85);
      shape(c,'M1 0 Q-2-6-7-7 Q-10-4-7 0 Q-5 3 1 1Z',col,'#807654',.8);
      shape(c,'M12-13 Q15-15 15-12 L14-8 L12-9 L11-8 L10-10Z','#736d50',null);
      shape(c,'M2 0 Q8-7 12-10 M3-1 L10-4 M-1 0 L-6-4',null,'#b18d57',.55);
      oval(c,12.4,-11,1,.65,'#f8e3a6');oval(c, -5.3,-2.5,.75,.6,'#92754b');c.restore();
    }
    line(c,[-5,.5,3,-.5,5,-1],'#635e48',1.25);
    shape(c,'M4-1 Q5-3 7-3 M4 0 Q7 .5 7 1',null,'#71694e',.55);
  }
  function paintGrasshopper(c,a) {
    shape(c,'M-11 0 Q-3-5 5-3 Q8-5 10-2 Q12 1 8 2 Q0 3-10 1Z','#91a067','#627b52',.65);
    shape(c,'M-9 0 L2-3 L5-1 L-8 1Z','#b2ad72',null);
    shape(c,'M0 1 L-5 6 L-10 6 M1 0 L-3-4 L-8 4 M7 1 L9 4 L12 4 M9-3 L15-7 M8-3 L11-8',null,'#678158',.8);
    oval(c,8.5,-2,.7,.7,'#405648');
  }

  const picture = {turtle:paintTurtle,fish:paintKoi,shrimp:paintShrimp,bird:paintBird,
    dragonfly:paintDragonfly,butterfly:paintButterfly,grasshopper:paintGrasshopper};
  const pace = {turtle:6.4,fish:17,shrimp:4,bird:33,dragonfly:20,butterfly:10,grasshopper:2.1};
  const frequency = {turtle:1.8,fish:3.7,shrimp:4.2,bird:6.4,dragonfly:29,butterfly:7.6,grasshopper:1.1};
  const baseSize = {turtle:.99,fish:1.01,shrimp:.86,bird:.81,dragonfly:.69,butterfly:.71,grasshopper:.66};
  const displayNames = {turtle:'乌龟',fish:'锦鲤',shrimp:'小虾',bird:'小鸟',dragonfly:'蜻蜓',butterfly:'蝴蝶',grasshopper:'蚂蚱'};
  const easeGrowth = (animal) => .49+.51*Math.min(1,Math.sqrt(Math.max(0,animal.age/maturing[animal.kind])));
  function sizeOf(a){return baseSize[a.kind]*easeGrowth(a)*a.size;}
  function create(options={}) {
    const saved = options.saved && options.saved.version===1 ? options.saved : null;
    let rng=(finite(saved?.rng,finite(options.seed,0x8250b74))>>>0)||107;
    let serial=0,elapsed=finite(saved?.elapsed,0),fed=finite(saved?.fed,0),lastWall=Date.now();
    const animals=[], births={}, brood={}; let hitUntil=0,hitId=-1;
    function rand(){rng=(Math.imul(rng,1664525)+1013904223)>>>0;return rng/4294967296;}
    const between=(lo,hi)=>lo+(hi-lo)*rand();
    function spawn(kind,x,y,baby=false) {
      const a={kind,id:++serial,x,y,heading:between(-Math.PI,Math.PI),age:baby?0:between(.92,1.9)*maturing[kind],
        size:between(.86,1.12),variant:Math.floor(rand()*4),phase:between(0,TAU),tx:x,ty:y,
        timer:0,tuck:0,look:0,interest:0,nibble:0,cooldown:0,perch:0,targetPerch:false,landed:false,
        speed:0,wasValid:false,energy:0,baseY:y,hop:0,follow:0,feedX:x,feedY:y,sex:serial%2?'f':'m'};
      animals.push(a);return a;
    }
    const initial={
      turtle:[[1070,320],[1250,276]],fish:[[546,302],[589,319],[355,331],[665,272],[739,285],[830,346],[919,326],[1020,255],[432,273]],
      shrimp:[[408,352],[435,348],[976,374],[1164,352]],
      bird:[[280,110],[1322,125]],dragonfly:[[560,197],[1153,218],[814,190]],
      butterfly:[[179,253],[1419,205],[128,238]],grasshopper:[[141,347],[1472,302]]
    };
    for(const kind of species){births[kind]=0;brood[kind]=birthInterval[kind]*between(.45,.83);}
    if(saved&&Array.isArray(saved.animals)){
      for (const item of saved.animals.slice(0,90)) {
        if(!item||!species.includes(item.kind)||!Number.isFinite(item.x)||!Number.isFinite(item.y))continue;
        const a=spawn(item.kind,clamp(item.x,8,1592),clamp(item.y,12,440));
        for(const key of ['id','age','phase','heading','tx','ty','energy','baseY','size','variant','timer','speed','perch']){
          if(Number.isFinite(item[key]))a[key]=item[key];
        }
        a.size=clamp(a.size,.75,1.2);a.age=clamp(a.age,0,1e9);a.variant=Math.abs(Math.floor(a.variant))%4;
        a.landed=!!item.landed;a.targetPerch=!!item.targetPerch;a.sex=item.sex==='m'?'m':'f';
        serial=Math.max(serial,a.id);
      }
      for(const kind of species){
        births[kind]=Math.max(0,finite(saved.births?.[kind],0));
        brood[kind]=clamp(finite(saved.brood?.[kind],birthInterval[kind]),0,birthInterval[kind]);
      }
      // A closed desktop can mature existing animals. Courtship resumes on screen.
      const away=clamp((lastWall-finite(saved.savedAt,lastWall))/1000,0,36*3600);
      for(const a of animals)a.age+=away;
      elapsed+=away;
      rng=(finite(saved.rng,rng)>>>0)||107;
    }
    if(!animals.length){
      for(const kind of species)for(const [x,y] of initial[kind])spawn(kind,x,y);
      const [mother,young]=animals;mother.size=1.12;mother.heading=-.54;mother.age=1560;
      young.age=245;young.size=.84;young.heading=2.38;
      const koi=animals.filter(a=>a.kind==='fish');
      koi.forEach((a,i)=>{a.heading=i%3===0?-.62:2.6+(i%4)*.22;a.age=i%3?770:310;a.variant=[0,1,0,2,1,0,3,0,2][i];});
    }

    function surface(w,x,y) {
      if(x<20||x>1580||y<132||y>440)return false;
      return typeof w.water==='function'?!!w.water(x,y):y>=203&&y<=410;
    }
    function waterPoint(a,w,wide=false) {
      for(let i=0;i<38;i++){
        const local=!wide&&i<25,span=a.kind==='turtle'?150:a.kind==='shrimp'?50:195;
        const x=local?clamp(a.x+between(-span,span),28,1572):between(58,1540);
        const y=local?clamp(a.y+between(-58,58),150,429):between(198,416);
        if(surface(w,x,y))return {x,y};
      }
      return {x:a.x,y:a.y};
    }
    function bankHeight(w,x) {
      return typeof w.waterY==='function'?clamp(finite(w.waterY(x),199),100,345):198;
    }
    function newTarget(a,w) {
      a.targetPerch=false;
      if(waterKinds.has(a.kind)){
        const p=waterPoint(a,w);a.tx=p.x;a.ty=p.y;
        a.timer=between(a.kind==='shrimp'?2:5,a.kind==='turtle'?17:12);return;
      }
      const perches=Array.isArray(w.perches)?w.perches:[];
      if(a.kind==='bird'&&perches.length&&rand()<.58){
        const p=perches[Math.floor(rand()*perches.length)];
        if(p&&Number.isFinite(p.x)&&Number.isFinite(p.y)){
          a.tx=p.x;a.ty=p.y-6*sizeOf(a);a.timer=60;a.targetPerch=true;return;
        }
      }
      const range=a.kind==='bird'?440:a.kind==='grasshopper'?34:84;
      a.tx=clamp(a.x+between(-range,range),24,1576);
      const bank=bankHeight(w,a.tx);
      if(a.kind==='bird'){a.ty=clamp(a.y+between(-68,56),38,bank-13);a.timer=between(6,14);}
      else if(a.kind==='dragonfly'){a.ty=clamp(bank+between(-16,81),85,343);a.timer=between(1.5,4);}
      else if(a.kind==='butterfly'){a.ty=clamp(a.baseY+between(-44,27),86,374);a.timer=between(2.3,6.4);}
      else{
        a.ty=clamp(a.baseY+between(-4,4),120,425);
        if(surface(w,a.tx,a.ty))a.ty=bank-4;
        const plants=w.grassPerches||[];
        if(plants.length){const b=plants[Math.floor(rand()*plants.length)];if(b){a.tx=b.x;a.ty=b.y;}}
        a.timer=between(3,9);
      }
    }
    function closestFood(a,food) {
      let nearest=null,best=Infinity;
      for(const f of food){
        if(!f||!Number.isFinite(f.x)||!Number.isFinite(f.y)||finite(f.life,1)<=0)continue;
        const d=Math.hypot(a.x-f.x,(a.y-f.y)*1.5);
        if(d<best){nearest=f;best=d;}
      }
      return nearest;
    }
    function biology(dt,w){
      const warm=w.season!=='winter',rate=clamp(finite(w.timeScale,1),0,240);
      const delta=dt*rate;elapsed+=delta;
      for(const a of animals)a.age+=delta*(1+Math.min(.35,a.energy*.04));
      for(const kind of species){
        const group=animals.filter(a=>a.kind===kind);
        if(group.length>=limits[kind]||(!warm&&kind!=='shrimp'))continue;
        const adults=group.filter(a=>a.age>=maturing[kind]);
        if(!adults.some(a=>a.sex==='m')||!adults.some(a=>a.sex==='f'))continue;
        brood[kind]-=delta*(w.season==='spring'?1.4:1)*(1+Math.min(.35,group.reduce((n,a)=>n+a.energy,0)*.025));
        if(brood[kind]>0)continue;
        const parent=adults[Math.floor(rand()*adults.length)];
        const baby=spawn(kind,parent.x,parent.y,true);
        baby.heading=parent.heading+between(-.45,.45);baby.tx=parent.tx;baby.ty=parent.ty;baby.timer=1.8;
        births[kind]++;brood[kind]=birthInterval[kind]*between(.87,1.15);
      }
    }
    function step(dt,w={}) {
      dt=clamp(finite(dt,0),0,.17);lastWall=Date.now();if(!dt)return;
      const t=finite(w.time,elapsed),cold=w.season==='winter',food=Array.isArray(w.food)?w.food:[];
      const storm=w.weather==='storm'||w.weather==='rain';
      biology(dt,w);hitUntil=Math.max(0,hitUntil-dt);
      for(const a of animals){
        const wet=waterKinds.has(a.kind);
        if(wet&&!a.wasValid){
          if(!surface(w,a.x,a.y)){const p=waterPoint(a,w,true);a.x=p.x;a.y=p.y;}
          a.wasValid=surface(w,a.x,a.y);
        }
        if(a.kind==='grasshopper'&&!a.wasValid){
          if(surface(w,a.x,a.y)){a.y=bankHeight(w,a.x)-3;a.baseY=a.y;}
          a.wasValid=true;
        }
        a.timer-=dt;a.tuck=Math.max(0,a.tuck-dt);a.nibble=Math.max(0,a.nibble-dt);
        a.look=Math.max(0,a.look-dt*.48);a.interest=Math.max(0,a.interest-dt);
        a.follow=Math.max(0,a.follow-dt);
        a.cooldown=Math.max(0,a.cooldown-dt);a.hop=Math.max(0,a.hop-dt*1.6);
        if(a.landed){
          a.perch-=dt;a.phase+=dt;
          if(a.perch>0)continue;
          a.landed=false;a.tx=clamp(a.x+between(-180,180),20,1580);a.ty=Math.max(45,a.y-48);
          a.targetPerch=false;a.timer=4;a.heading=Math.atan2((a.ty-a.y)*1.6,a.tx-a.x);
        }
        if(a.timer<=0||(!a.targetPerch&&Math.hypot(a.x-a.tx,a.y-a.ty)<6))newTarget(a,w);
        const meal=wet&&a.kind!=='shrimp'&&!a.cooldown&&food.length?closestFood(a,food):null;
        let tx=a.tx,ty=a.ty;
        if(meal){
          tx=meal.x;ty=meal.y;a.interest=1;
          if(!surface(w,tx,ty)){tx=a.tx;ty=a.ty;}
          else if(a.kind==='turtle'){a.feedX=tx;a.feedY=ty;a.follow=46;}
          if(Math.hypot(a.x-meal.x,a.y-meal.y)<(a.kind==='turtle'?14:10)){
            a.nibble=1.1;a.cooldown=3;a.follow=0;a.energy=clamp(a.energy+.75,0,8);fed++;
            if(!Object.isFrozen(meal))meal.life=0;
          }
        }else if(a.follow>0){
          tx=a.feedX;ty=a.feedY;
          if(Math.hypot(a.x-tx,a.y-ty)<14){a.follow=0;a.look=1;}
        }
        if(!wet&&a.kind!=='bird'&&a.kind!=='grasshopper'){
          ty+=Math.sin(t*(a.kind==='butterfly'?2.8:1.9)+a.id)*5;
          tx+=Math.cos(t*1.7+a.id)*6;
        }
        const desired=Math.atan2((ty-a.y)*1.4,tx-a.x);
        const turn=(a.kind==='turtle'?1.1:a.kind==='fish'?1.85:2.7)*(meal||a.follow>0?2.1:1);
        a.heading+=clamp(angleDiff(desired,a.heading),-turn*dt,turn*dt);
        const panic=a.interest>1.1&&a.kind!=='turtle';
        let speed=pace[a.kind]*(.72+.23*(1+Math.sin(a.phase*.23+a.id)))*(cold&&wet?.64:1);
        if(a.kind==='turtle'&&a.tuck>0)speed*=.06;
        if(meal||a.follow>0)speed*=a.kind==='turtle'?4.2:2.05;
        if(panic)speed*=1.8;
        if(storm&&!wet&&a.kind==='bird')speed*=1.12;
        if(a.kind==='grasshopper')speed*=a.hop>0?18:.32;
        a.speed=interpolate(a.speed,speed,Math.min(1,dt*2.8));
        const nx=a.x+Math.cos(a.heading)*a.speed*dt,ny=a.y+Math.sin(a.heading)*a.speed*.71*dt;
        if((a.kind==='grasshopper'? !surface(w,nx,ny) : !wet||surface(w,nx,ny))){a.x=clamp(nx,12,1588);a.y=clamp(ny,16,435);}
        else{newTarget(a,w);a.heading=Math.atan2((a.ty-a.y)*1.4,a.tx-a.x);}
        if(a.kind==='bird'&&a.targetPerch&&Math.hypot(a.x-a.tx,a.y-a.ty)<7){
          a.x=a.tx;a.y=a.ty;a.landed=true;a.speed=0;a.perch=between(3.5,10);a.targetPerch=false;
        }
        if(a.kind==='grasshopper'&&a.hop===0&&rand()<dt*.10)a.hop=1;
        a.phase+=dt*frequency[a.kind]*((a.kind==='turtle'&&a.tuck>0)?.12:(meal?1.45:1));
      }
    }
    function drawOne(c,a,w,t){
      const wet=waterKinds.has(a.kind);
      if(wet && !surface(w,a.x,a.y))return;
      if((w.season==='winter'||w.weather==='storm')&&['butterfly','dragonfly','grasshopper'].includes(a.kind))return;
      let x=a.x,y=a.y,scale=sizeOf(a);
      if(!wet&&!a.landed){
        if(a.kind==='bird')y+=Math.sin(a.phase*.37)*2;
        if(a.kind==='butterfly')y+=Math.sin(a.phase*.43)*2.2;
        if(a.kind==='grasshopper')y-=Math.sin(a.hop*Math.PI)*8;
      }
      const muted=w.weather==='storm'?.9:1;
      c.save();c.lineJoin='round';c.lineCap='round';
      if(wet){
        const turtle=a.kind==='turtle',fish=a.kind==='fish';
        c.save();c.translate(x+1.6*scale,y+(turtle?5.5:4)*scale);c.scale(scale,.70*scale);c.rotate(a.heading);
        oval(c,0,0,turtle?33:fish?21:10,turtle?16:fish?5:2,'rgba(39,75,72,'+(turtle?.22:fish?.14:.09)+')');
        c.restore();
        if(turtle && a.tuck<.2 && Math.sin(a.phase*.61)>.10){
          c.save();c.translate(x,y);c.scale(scale,.71*scale);c.rotate(a.heading);
          c.globalAlpha=.2+.16*Math.sin(a.phase*.61);
          shape(c,'M-25-16 Q-35-17-43-13 M-29 15 Q-37 17-45 13',null,'#e8e5c8',1);
          c.restore();
        }
        if(a.nibble>.05||a.id===hitId&&hitUntil>0){
          const remaining=a.nibble>.05?a.nibble/1.1:hitUntil/2;
          c.save();c.strokeStyle='rgba(243,232,190,'+(.62*remaining)+')';c.lineWidth=1.1;
          c.beginPath();c.ellipse(x,y,(13+26*(1-remaining))*scale,(5+10*(1-remaining))*scale,0,0,TAU);c.stroke();c.restore();
        }
        c.translate(x,y);c.scale(scale,(turtle?.75:fish?.75:.77)*scale);c.rotate(a.heading);
        c.globalAlpha=(fish?.90:a.kind==='shrimp'?.79:1)*muted;
        picture[a.kind](c,a,t);
      }else{
        c.translate(x,y);
        if(a.kind==='bird'||a.kind==='grasshopper'){
          c.scale(Math.cos(a.heading)<0?-scale:scale,scale);
          c.rotate(a.landed?0:Math.sin(a.heading)*.28);
        }else{
          c.scale(scale,scale);
          if(a.kind==='butterfly'){
            c.rotate(-.38+Math.sin(a.phase*.16)*.32);
            if(Math.cos(a.heading)<0)c.scale(-1,1);
          }else c.rotate(a.heading*.98);
        }
        c.globalAlpha=muted;
        if(a.kind==='bird')paintBird(c,a,a.landed);else picture[a.kind](c,a);
      }
      c.restore();
    }
    function draw(c,w={}){
      const t=finite(w.time,elapsed);
      const sorted=animals.slice().sort((a,b)=>{
        const al=waterKinds.has(a.kind)?(a.kind==='turtle'?1:0):2;
        const bl=waterKinds.has(b.kind)?(b.kind==='turtle'?1:0):2;
        return al-bl||a.y-b.y;
      });
      for(const a of sorted)drawOne(c,a,w,t);
    }
    function tap(x,y,w={}) {
      let hit=null,best=1;
      for(const a of animals){
        if(waterKinds.has(a.kind)&&!surface(w,a.x,a.y))continue;
        const scale=sizeOf(a);
        const r=(a.kind==='turtle'?47:a.kind==='fish'?21:a.kind==='bird'?19:14)*scale;
        const distance=Math.hypot(x-a.x,(y-a.y)*(waterKinds.has(a.kind)?1.4:1))/Math.max(10,r);
        if(distance<best){best=distance;hit=a;}
      }
      if(!hit)return '';
      hitId=hit.id;hitUntil=2;hit.look=1;
      if(hit.kind==='turtle'){
        hit.tuck=2.15;hit.speed*=.22;
        return hit.age<maturing.turtle*.68?'小龟把头缩进了龟壳。':'乌龟缩了缩头，稍后会再探出来。';
      }
      const sign=x<hit.x?1:-1;
      hit.heading=Math.atan2((hit.y-y+.2)*1.4,hit.x-x+.2);hit.tx=clamp(hit.x+sign*65,25,1575);
      hit.ty=clamp(hit.y+(hit.kind==='bird'?-32:Math.sin(hit.heading)*34),32,420);
      hit.interest=2.6;hit.timer=2.5;hit.landed=false;hit.targetPerch=false;
      if(hit.kind==='grasshopper')hit.hop=1;
      return {fish:'锦鲤甩了一下尾巴。',shrimp:'小虾一闪，退进浅水里。',bird:'枝头的小鸟振翅飞起。',dragonfly:'蜻蜓轻轻换了个方向。',butterfly:'蝴蝶振起了双翅。',grasshopper:'蚂蚱从草丛里跳了起来。'}[hit.kind];
    }
    function feed(x,y,w={}){
      if(!surface(w,x,y))return;
      for(const a of animals){
        if(a.kind==='turtle'){a.feedX=x;a.feedY=y;a.follow=46;a.look=1;}
      }
    }
    function advanceDays(days,w={}){
      let seconds=clamp(finite(days,0),0,180)*60;
      const clock={...w,timeScale:1};
      while(seconds>0){
        const interval=Math.min(60,seconds);biology(interval,clock);seconds-=interval;
      }
    }
    function save(){
      return {version:1,savedAt:Date.now(),elapsed,rng,fed,births:{...births},brood:{...brood},
        animals:animals.map(a=>({id:a.id,kind:a.kind,sex:a.sex,age:a.age,x:a.x,y:a.y,tx:a.tx,ty:a.ty,
          heading:a.heading,phase:a.phase,size:a.size,variant:a.variant,baseY:a.baseY,energy:a.energy,
          speed:a.speed,perch:a.perch,landed:a.landed,targetPerch:a.targetPerch,timer:a.timer}))};
    }
    function summary(){
      const counts={},young={};
      for(const k of species){counts[k]=0;young[k]=0;}
      for(const a of animals){counts[a.kind]++;if(a.age<maturing[a.kind])young[a.kind]++;}
      return {counts,young,births:{...births},fed,elapsed,
        turtles:animals.filter(a=>a.kind==='turtle').map(a=>({id:a.id,x:a.x,y:a.y,age:a.age,
          ageDays:a.age/60,adult:a.age>=maturing.turtle,scale:sizeOf(a),tucked:a.tuck>0,feeding:a.nibble>0}))};
    }
    return {step,draw,tap,feed,advanceDays,save,summary};
  }
  const api=Object.freeze({create,names:Object.freeze(displayNames)});
  if(typeof window!=='undefined')window.PondWildlife=api;
  if(typeof module!=='undefined'&&module.exports)module.exports=api;
})();
