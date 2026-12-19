/* One original painted squirrel, posed over varying branch depth and the original daylight. */
(() => {
  'use strict';
  const atlas = /* ARTWORK */ null;
  const base = 'mammals/squirrel/';
  const segments=[[0,0],[.35,0],[.87,77],[1.46,177],[2.04,284],[2.63,390],[3.24,505],[3.88,608],[4.59,658],[11.5,658],[12.34,602],[12.91,505],[13.49,394],[14.08,282],[14.67,178],[15.28,73],[16.01,0],[32,0]];
  const incline=[[0,0],[68,-4],[159,-2],[260,9],[366,27],[485,53],[584,72],[658,81]];
  let branch,pages;
  const sat=x=>Math.max(0,Math.min(1,x));
  const smooth=(x,a,b)=>{const t=sat((x-a)/(b-a));return t*t*(3-2*t)};
  function ground(d){let i=1;while(i<incline.length-1 && d>incline[i][0])i++;const [a,b]=[incline[i-1],incline[i]];return a[1]+(b[1]-a[1])*sat((d-a[0])/(b[0]-a[0]));}
  function pose(t){
    let i=1;while(i<segments.length-1&&t>segments[i][0])i++;
    const [a,b]=[segments[i-1],segments[i]],q=sat((t-a[0])/(b[0]-a[0])),d=a[1]+(b[1]-a[1])*(.76*q+.24*smooth(q,0,1));
    const moving=a[1]!==b[1],run=moving ? smooth(t,.35,.65)*(1-smooth(t,4.2,4.59))+smooth(t,11.5,11.84)*(1-smooth(t,15.63,16.01)):0;
    const lift=moving?Math.sin(Math.PI*q)**1.7*21*run:0;
    let turn=0;if(t>7.2&&t<7.98)turn=smooth(t,7.2,7.98);else if(t>=7.98&&t<18.1)turn=1;else if(t>=18.1&&t<18.99)turn=1-smooth(t,18.1,18.99);
    const gesture=(c,w)=>Math.abs(t-c)<w?Math.sin((t-c)/w*Math.PI)*Math.sin(Math.PI*(t-c+w)/(2*w))**2:0;
    const flick=.88*gesture(5.64,.77)+.67*gesture(9.65,.85)+.86*gesture(17.22,.60)+.73*gesture(24.8,1.1)+.39*gesture(27.25,.8);
    return {d,lift,run,turn,flick,q};
  }
  async function load(loadImage){
    const values=await Promise.all(['branch.webp',...atlas.pages].map(name=>loadImage(base+name)));
    branch=values[0];pages=values.slice(1);
  }
  function stamp(g,key,weight=1){
    if(weight<=.001)return;
    const [page,x,y,w,h,ox,oy]=atlas.records[key];
    g.save();g.globalAlpha*=weight;g.drawImage(pages[page],x,y,w,h,ox,oy,w,h);g.restore();
  }
  function draw(ctx,time,period=32){
    if(!pages||!Number.isFinite(time)||!(period>0))return;
    const t=((time%period)+period)%period*32/period;
    const opacity=smooth(t,0,.30)*(1-smooth(t,28.2,29.1));
    if(opacity<.0001)return;
    const p=pose(t),x=3244+p.d,y=532+ground(p.d),tilt=.117*p.d/658;
    ctx.save();ctx.globalAlpha*=opacity;ctx.drawImage(branch,atlas.branch[0],atlas.branch[1]);
    ctx.save();ctx.translate(x+10,y-2);ctx.rotate(tilt);ctx.scale(1,.16);
    const radius=(105-p.lift*.75)*(1-.1*p.run),shade=ctx.createRadialGradient(0,0,0,0,0,radius);
    shade.addColorStop(0,'rgba(38,35,23,'+(.38-p.lift*.006)+')');shade.addColorStop(.56,'rgba(44,39,28,.18)');shade.addColorStop(1,'rgba(24,32,24,0)');
    ctx.fillStyle=shade;ctx.fillRect(-radius,-radius,2*radius,2*radius);ctx.restore();
    ctx.translate(x,y-p.lift);ctx.rotate(tilt);
    let prefix,pos,steps;
    if(p.turn>0&&p.turn<1){prefix='p';pos=p.turn*20;steps=21;}
    else{
      if(p.turn===1)ctx.scale(-1,1);
      if(p.run>.01){prefix='r'+Math.min(3,Math.max(1,Math.round(3*p.run)))+'-';pos=p.q*24;steps=24;}
      else{prefix='i';pos=8+p.flick*8;steps=17;}
    }
    const i=Math.floor(pos),next=prefix[0]==='r'?(i+1)%steps:Math.min(steps-1,i+1);
    const f=pos-i;
    // Small pose spacing keeps fur edges sharp during the paw and nose contacts.
    if(f<.5)stamp(ctx,prefix+(i%steps));else stamp(ctx,prefix+next);
    ctx.restore();
  }
  window.PondTreeSquirrel={load,draw};
})();
