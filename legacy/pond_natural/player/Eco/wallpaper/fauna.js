/* Transparent natural-history sprites and live microscopy. Coordinates are CSS pixels. */
(() => {
  'use strict';
  const TAU=Math.PI*2, TW=248, TH=180, FRAMES=16;
  const info={
    fish:       {row:0, length:.114, aspect:.46, frequency:1.06, opacity:.84, aquatic:true},
    shrimp:     {row:3, length:.071, aspect:.55, frequency:1.39, opacity:.82, aquatic:true,side:true},
    turtle:     {row:4, length:.126, aspect:.70, frequency:.54,  opacity:.94, aquatic:true},
    rabbit:     {row:5, length:.143, aspect:.56, frequency:.72,  opacity:1, mammal:true},
    squirrel:   {row:6, length:.149, aspect:.60, frequency:.89,  opacity:1, mammal:true},
    grasshopper:{row:7, length:.047, aspect:.48, frequency:1.28, opacity:.97},
  };
  const microTaxa=new Set(['algae','paramecium','rotifer']);
  const atlas=new Image();
  if(window.PondFaunaArt)atlas.src=window.PondFaunaArt;
  const clamp=(v,lo,hi)=>Math.max(lo,Math.min(hi,v));
  const hash=n=>{
    let x=Number(n);
    if(!Number.isFinite(x)){x=0;for(const c of String(n))x=(Math.imul(31,x)+c.charCodeAt(0))|0;}
    let h=Math.imul((x|0)^0x9e3779b9,0x85ebca6b);
    h^=h>>>16;return (h>>>0)/4294967296;
  };
  function oval(ctx,x,y,rx,ry,angle,fill) {
    ctx.beginPath();ctx.ellipse(x,y,rx,ry,angle,0,TAU);ctx.fillStyle=fill;ctx.fill();
  }
  function line(ctx,coords,color,width) {
    ctx.beginPath();ctx.moveTo(coords[0],coords[1]);ctx.bezierCurveTo(...coords.slice(2));
    ctx.lineWidth=width;ctx.strokeStyle=color;ctx.stroke();
  }
  const shade=document.createElement('canvas');
  shade.width=80;shade.height=48;
  const shadeCtx=shade.getContext('2d');
  shadeCtx.scale(40,24);
  const shadow=shadeCtx.createRadialGradient(1,1,.01,1,1,1);
  shadow.addColorStop(0,'rgba(16,24,15,.85)');
  shadow.addColorStop(.46,'rgba(15,23,15,.51)');shadow.addColorStop(1,'rgba(12,20,16,0)');
  shadeCtx.fillStyle=shadow;shadeCtx.fillRect(0,0,2,2);

  function bodyLength(a,v){
    // A near-bank animal occupies more pixels than its far-bank counterpart.
    const animalScale = a.species==='grasshopper' || a.species==='shrimp' ? .44 : .38;
    return v.h*info[a.species].length*animalScale*clamp(Number(a.size)||1,.28,1.2)*(.81+.29*clamp(a.y,0,1));
  }
  function screenAngle(a){
    const angle=Number(a.heading)||0;
    const def=info[a.species];
    if(def.mammal||def.side)return Math.atan2(Math.sin(angle)*(def.side?.65:.27),Math.abs(Math.cos(angle))+.42)*(Math.cos(angle)<0?-1:1);
    return angle;
  }
  function fallback(ctx,sp,width) {
    const m=info[sp];ctx.scale(width,width);
    if(sp==='fish'||sp==='shrimp'){
      ctx.beginPath();ctx.moveTo(-.29,0);ctx.lineTo(-.51,-.13);ctx.lineTo(-.47,.14);ctx.closePath();ctx.fillStyle=sp==='fish'?'#ce9b59':'#c0ab87';ctx.fill();
    }
    oval(ctx,0,0,.38,m.aspect*.27,0,({fish:'#ce9b59',shrimp:'#c7b384',turtle:'#757b45',rabbit:'#9a8c76',squirrel:'#a35f39',grasshopper:'#87a542'})[sp]);
    if(sp==='turtle') oval(ctx,.35,0,.13,.079,0,'#9c9f62');
  }
  function sprite(ctx,species,id,width,phase){
    const def=info[species];
    if(!def)return;
    let row=def.row;
    if(species==='fish'){const h=hash(id);row=h<.48?0:h<.82?1:2;}
    if(!atlas.complete||!atlas.naturalWidth){ctx.save();fallback(ctx,species,width);ctx.restore();return;}
    const frame=((Math.floor(phase*FRAMES)%FRAMES)+FRAMES)%FRAMES;
    const w=width*TW/218,h=width*TH/218;
    ctx.drawImage(atlas,frame*TW,row*TH,TW,TH,-w/2,-h/2,w,h);
  }
  function drawPortrait(ctx,species,x,y,radius,t=0,heading=0,id=1){
    if(microTaxa.has(species)){micro(ctx,species,x,y,radius*.72,t,heading,id);return;}
    if(!info[species])return;
    ctx.save();ctx.imageSmoothingQuality='medium';ctx.translate(x,y);ctx.rotate(heading);sprite(ctx,species,id,radius*1.79,t*info[species].frequency+hash(id));ctx.restore();
  }
  function brackets(ctx,x,y,r,t){
    ctx.save();ctx.translate(x,y);ctx.strokeStyle='rgba(252,242,195,.92)';
    ctx.lineWidth=Math.max(1,r*.032);ctx.lineCap='round';
    const angle=.12*Math.sin(t);
    for(let k=0;k<4;k++){
      ctx.beginPath();const a=angle+k*Math.PI/2+.18;
      ctx.arc(0,0,r,a,a+.64);ctx.stroke();
    }
    ctx.restore();
  }
  function drawAnimal(ctx,a,v,t){
    const def=info[a.species], x=v.x+a.x*v.w, y=v.y+a.y*v.h;
    const width=bodyLength(a,v), rad=screenAngle(a),seed=hash(a.id);
    const calm=a.behavior==='rest'||a.behavior==='shelter';
    const moving=!(calm||a.behavior==='brood');
    const rate=def.frequency*(.84+.27*seed);
    const phase=t*rate+seed*7;
    const wave=Math.sin(TAU*phase);
    let lift=0, stretch=1;
    if(moving&&(a.behavior==='hop'||a.behavior==='scurry')){
      const hop=Math.pow(Math.max(0,wave),1.8);
      const gain=a.species==='grasshopper'?.080:a.species==='rabbit'?.048:.020;
      lift=width*gain*hop;stretch=1+.018*hop;
    }
    ctx.save();ctx.translate(x,y);
    // Localized defocused shadows on the pond bed; contact shadows under feet.
    ctx.save();
    if(def.aquatic){
      ctx.translate(width*.053,width*.105);ctx.rotate(rad);ctx.globalAlpha*=a.species==='shrimp'?.20:.30;
      ctx.drawImage(shade,-width*.46,-width*.19,width*.95,width*.37);
    }else{
      ctx.translate(width*.015,width*(def.mammal?.14:.065));ctx.rotate(rad);
      ctx.globalAlpha*=a.species==='grasshopper'?.54:.72;
      ctx.drawImage(shade,-width*.43,-width*.12,width*.85,width*.28);
    }
    ctx.restore();ctx.translate(0,-lift);ctx.rotate(rad);
    if((def.mammal||def.side)&&Math.cos(Number(a.heading)||0)<0)ctx.scale(-1,1);
    if(def.aquatic&&moving&&a.species!=='shrimp'){
      const strength=a.species==='turtle'?.19:.10;
      ctx.strokeStyle='rgba(205,235,213,'+strength+')';ctx.lineWidth=Math.max(.55,width*.009);
      ctx.beginPath();ctx.moveTo(width*.12,-width*.18);
      ctx.quadraticCurveTo(-width*.14,-width*.24,-width*.48,-width*(.22+.018*wave));
      ctx.moveTo(width*.12,width*.18);
      ctx.quadraticCurveTo(-width*.15,width*.23,-width*.50,width*(.23+.018*wave));ctx.stroke();
    }
    ctx.globalAlpha*=def.opacity*(a.behavior==='shelter'?.84:1);
    if(stretch!==1)ctx.scale(stretch,1/stretch);
    sprite(ctx,a.species,a.id,width,calm?seed+t*.115:phase);
    ctx.restore();
  }
  let lastTime=0;
  function draw(ctx,world,v,t,selection=null){
    const ctl=world.controls||world.getControls?.();
    if(ctl?.paused)t=lastTime;else lastTime=t;
    const selected=(selection&&typeof selection==='object')?selection.id:selection;
    let picked=null;
    ctx.save();ctx.imageSmoothingQuality='medium';
    // Preserve consistent overlap ordering within each habitat.
    for(const layer of [true,false]){
      for(const a of world.animals||[]){
        const d=info[a.species];
        if(!d||Boolean(d.aquatic)!==layer)continue;
        drawAnimal(ctx,a,v,t);
        if(selected!=null&&String(a.id)===String(selected))picked=a;
      }
    }
    if(picked)brackets(ctx,v.x+v.w*picked.x,v.y+v.h*picked.y,bodyLength(picked,v)*.60,t);
    ctx.restore();
  }
  function hit(world,v,px,py){
    let nearest=null,best=Infinity;
    for(const a of world.animals||[]){
      const def=info[a.species];if(!def)continue;
      const dx=px-(v.x+a.x*v.w),dy=py-(v.y+a.y*v.h);
      const l=bodyLength(a,v),r=screenAngle(a),c=Math.cos(r),s=Math.sin(r);
      const u=(c*dx+s*dy)/Math.max(9,l*.56),w=(-s*dx+c*dy)/Math.max(7,l*def.aspect*.61);
      const d=u*u+w*w;
      if(d<=1&&d<best){nearest=a;best=d;}
    }
    return nearest;
  }
  function micro(ctx,species,x,y,r,t=0,heading=0,seed=1){
    if(!microTaxa.has(species)||!(r>0))return;
    const h=hash(seed),a=t*(.75+h*.24)+h*TAU;
    ctx.save();ctx.translate(x,y);ctx.rotate(heading);ctx.scale(r,r);
    ctx.lineCap='round';ctx.lineJoin='round';
    if(species==='algae'){
      // Four green cells in a transparent colonial mucilage envelope.
      ctx.save();ctx.scale(1+.012*Math.sin(a),1-.01*Math.sin(a));
      oval(ctx,0,0,1.06,.63,-.07,'rgba(137,206,130,.065)');
      for(let j=0;j<4;j++){
        const cx=(j-1.5)*.40,cy=Math.sin(j*1.6+h)*.14;
        ctx.save();ctx.translate(cx,cy);ctx.rotate(-.21+.12*Math.sin(j*3.1));
        const g=ctx.createLinearGradient(-.18,-.52,.23,.53);
        g.addColorStop(0,'rgba(202,234,142,.89)');g.addColorStop(.45,'rgba(99,151,66,.86)');g.addColorStop(1,'rgba(35,79,62,.85)');
        oval(ctx,0,0,.235,.53,0,g);ctx.lineWidth=.025;ctx.strokeStyle='rgba(204,235,146,.91)';ctx.stroke();
        line(ctx,[-.10,-.40,.16,-.24,-.13,.20,.08,.38],'rgba(212,224,110,.7)',.07);
        oval(ctx,-.035,.07,.061,.08,0,'#c2d690');
        for(let k=0;k<3;k++)oval(ctx,.10*Math.sin(3*k+j),-.29+k*.21,.038,.027,0,'rgba(39,79,42,.75)');
        ctx.restore();
      }
      ctx.restore();
    }else if(species==='paramecium'){
      // Fine cilia surround the asymmetric slipper-shaped cell.
      ctx.strokeStyle='rgba(189,228,222,.66)';ctx.lineWidth=.019;
      for(let i=0;i<39;i++){
        const u=i/39*TAU,ca=Math.cos(u),sa=Math.sin(u),bx=ca*.96,by=sa*(.39+.055*ca);
        const bend=.085*Math.sin(a*4-u*5);
        ctx.beginPath();ctx.moveTo(bx,by);ctx.quadraticCurveTo(bx+ca*.09+sa*bend,by+sa*.11,bx+ca*.14+sa*bend,by+sa*.16-ca*bend);ctx.stroke();
      }
      const g=ctx.createLinearGradient(0,-.48,0,.48);g.addColorStop(0,'rgba(208,240,215,.76)');g.addColorStop(.42,'rgba(117,186,172,.38)');g.addColorStop(1,'rgba(64,125,122,.68)');
      ctx.beginPath();ctx.moveTo(.99,-.01);ctx.bezierCurveTo(.90,-.46,.08,-.50,-.45,-.36);ctx.bezierCurveTo(-1.19,-.20,-1.06,.25,-.46,.36);ctx.bezierCurveTo(-.04,.47,.32,.22,.60,.31);ctx.bezierCurveTo(.81,.29,.98,.18,.99,-.01);ctx.fillStyle=g;ctx.fill();ctx.strokeStyle='rgba(202,240,218,.90)';ctx.lineWidth=.034;ctx.stroke();
      oval(ctx,-.11,-.025,.22,.11,-.31,'rgba(109,130,93,.90)');oval(ctx,.15,.10,.055,.054,0,'rgba(212,207,145,.9)');
      for(let k=0;k<10;k++){const u=k*2.399+h;oval(ctx,.72*Math.cos(u)*(.5+.3*Math.sin(k)),.25*Math.sin(u),.027+(k%3)*.012,.034,u,'rgba(206,227,176,.74)');}
      for(const [cx,cy] of [[-.59,.04],[.57,-.14]]){oval(ctx,cx,cy,.095,.071,-.1,'rgba(231,246,226,.31)');ctx.lineWidth=.018;ctx.strokeStyle='rgba(230,245,216,.75)';ctx.stroke();}
      line(ctx,[.11,.38,.20,.15,.40,.13,.59,.18],'rgba(223,231,183,.64)',.024);
    }else{
      // Forked toes, expandable trunk, digestive tract and a beating double corona.
      ctx.save();ctx.scale(1+.025*Math.sin(a),1-.015*Math.sin(a));
      line(ctx,[-.66,.035,-.83,.02,-.86,-.10,-1.06,-.18],'rgba(224,216,172,.79)',.050);
      line(ctx,[-.66,.035,-.83,.02,-.89,.12,-1.07,.17],'rgba(224,216,172,.79)',.048);
      const g=ctx.createLinearGradient(0,-.42,0,.43);g.addColorStop(0,'rgba(239,220,168,.80)');g.addColorStop(.54,'rgba(209,174,111,.39)');g.addColorStop(1,'rgba(129,123,82,.57)');
      ctx.beginPath();ctx.moveTo(-.78,0);ctx.bezierCurveTo(-.60,-.13,-.35,-.30,-.09,-.35);ctx.bezierCurveTo(.12,-.39,.37,-.30,.52,-.23);ctx.bezierCurveTo(.67,-.17,.62,.16,.51,.22);ctx.bezierCurveTo(.20,.42,-.13,.41,-.39,.28);ctx.bezierCurveTo(-.63,.15,-.73,.07,-.78,0);ctx.fillStyle=g;ctx.fill();ctx.strokeStyle='rgba(230,219,168,.89)';ctx.lineWidth=.03;ctx.stroke();
      for(let k=0;k<4;k++){const xx=-.61+k*.11;line(ctx,[xx,-.10-k*.024,xx+.10,-.03,xx+.10,.07,xx,.11+k*.024],'rgba(232,219,174,.57)',.022);}
      oval(ctx,.045,.04,.24,.14,-.15,'rgba(145,117,63,.74)');oval(ctx,.28,-.04,.104,.12,0,'rgba(228,158,86,.70)');
      for(const sign of [-1,1]){
        const cx=.65,cy=sign*.23;
        oval(ctx,cx,cy,.21,.16,sign*.33,'rgba(215,221,172,.55)');ctx.lineWidth=.025;ctx.strokeStyle='rgba(239,232,188,.89)';ctx.stroke();
        for(let k=0;k<12;k++){
          const u=-1.55+k*.277,ca=Math.cos(u),sa=Math.sin(u),xx=cx+.15*ca,yy=cy+.13*sa,beat=.065*Math.sin(a*5+k*.56);
          line(ctx,[xx,yy,xx+.09*ca,yy+.06*sa,xx+.14*ca,yy+.10*sa+beat,xx+.21*ca,yy+.13*sa+beat],'rgba(223,234,202,.83)',.018);
        }
      }
      ctx.restore();
    }
    ctx.restore();
  }
  window.PondFauna=Object.freeze({draw,hit,drawPortrait,micro,ready:()=>atlas.decode()});
})();
