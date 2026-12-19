(()=> {
  'use strict';
  const views=['pond','forest','eco'];
  function create(onSelect) {
    const film=document.getElementById('film'),fx=document.getElementById('film-weather'),menu=document.getElementById('view-switch');
    const ctx=fx.getContext('2d'),buttons=Array.from(menu.querySelectorAll('button[data-view]'));
    const native=new URLSearchParams(location.search).has('native');
    const reduced=matchMedia('(prefers-reduced-motion: reduce)');
    let view='',usingFallback=false,lastAt=-1,previousView='',paused=false,ready=false,activityTimer;
    function activity() {
      document.body.classList.add('interacting');
      clearTimeout(activityTimer);activityTimer=setTimeout(()=>document.body.classList.remove('interacting'),3300);
    }
    if(native)document.body.classList.add('native-desk');
    const help=document.createElement('p');
    help.className='help film-observation-hint';
    help.textContent='实景播放自然影片。点击居民卡片会进入生态观察图，查看水塘里正在生长的个体。';
    document.getElementById('life-pane').prepend(help);
    document.addEventListener('pointermove',activity,{passive:true});document.addEventListener('pointerdown',activity,{passive:true});
    activity();
    function select(mode) {if(views.includes(mode)){show(mode);onSelect(mode);}}
    buttons.forEach(button=>button.onclick=()=>select(button.dataset.view));
    document.addEventListener('keydown',e=>{
      if(e.isComposing||e.ctrlKey||e.altKey||e.metaKey||['INPUT','SELECT','TEXTAREA'].includes(document.activeElement.tagName))return;
      if(['1','2','3'].includes(e.key)){activity();select(views[Number(e.key)-1]);}
    });
    function mediaURL(compatibility) {
      if(location.protocol==='file:')return new URL('assets/'+view+'-compat.mp4',location.href).href;
      return '/media/'+view+(compatibility?'-compat':'')+'.mp4';
    }
    function play(){
      if(!paused&&view!=='eco')film.play().catch(()=>{});
    }
    film.addEventListener('loadeddata',()=>{ready=true;document.body.classList.remove('media-error');play();});
    film.addEventListener('error',()=>{
      if(view==='eco'||!view)return;
      if(!usingFallback&&location.protocol!=='file:'){usingFallback=true;film.src=mediaURL(true);film.load();play();}
      else{ready=false;document.body.classList.add('media-error');}
    });
    function show(mode) {
      if(!views.includes(mode)||view===mode)return;
      previousView=view;view=mode;ready=false;lastAt=-1;
      document.body.dataset.view=view;
      document.body.classList.remove('media-error');film.style.filter='none';
      if(ctx)ctx.clearRect(0,0,fx.width,fx.height);
      buttons.forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.view===view)));
      if(view==='eco'){film.pause();film.removeAttribute('src');film.load();return;}
      const nativeHEVC=Boolean(film.canPlayType('video/mp4; codecs="hvc1.1.6.L186.B0"'));
      usingFallback=!nativeHEVC||location.protocol==='file:';
      film.src=mediaURL(usingFallback);film.load();play();
    }
    function draw(w,t){
      if(view==='eco')return;
      const c=w.getControls(),s=w.climate||{};
      if(c.paused!==paused){paused=c.paused;if(paused)film.pause();else play();}
      const season=c.season,weather=c.weather;
      const filters={spring:'saturate(1.07) brightness(1.025)',summer:'saturate(1.16) sepia(.1)',autumn:'sepia(.32) saturate(1.19) hue-rotate(-8deg)',winter:'saturate(.55) brightness(1.05) contrast(.94)'};
      const filter=(filters[season]||'')+({rain:' brightness(.82) saturate(.85)',storm:' brightness(.70) saturate(.78)',wind:' contrast(1.04)'}[weather]||'');
      const value=filter.trim()||'none';if(film.style.filter!==value)film.style.filter=value;
      if(!ctx)return;
      const W=Math.min(1600,innerWidth),H=Math.max(1,Math.round(W*innerHeight/innerWidth));
      if(fx.width!==W||fx.height!==H){fx.width=W;fx.height=H;lastAt=-1;}
      if(t===lastAt&&weather===fx.dataset.weather)return;
      if(lastAt!==-1&&weather===fx.dataset.weather&&(weather==='clear'||weather==='auto'))return;
      lastAt=t;fx.dataset.weather=weather;ctx.clearRect(0,0,W,H);
      if(weather==='rain'||weather==='storm'){
        const snow=s.season==='winter',n=weather==='storm'?144:75,gust=Math.sin(t*.39);
        ctx.strokeStyle='rgba(196,215,223,.43)';ctx.fillStyle='rgba(236,243,239,.72)';ctx.lineWidth=Math.max(.6,W/1600);
        ctx.beginPath();
        for(let i=0;i<n;i++){
          const f=(i*.6180339)%1,depth=.3+.7*f;
          const x=((i*721.9+t*(snow?3:34)*depth+Math.sin(t*.7+i)*3*(snow?4:1))%(W+80)+W+80)%(W+80)-30;
          const y=(i*97+t*(snow?19:245)*depth)%(H+32)-16;
          if(snow){ctx.moveTo(x+depth*2,y);ctx.arc(x,y,depth*2,0,Math.PI*2);}
          else{ctx.moveTo(x,y);ctx.lineTo(x+depth*(4+3*gust),y+depth*18);}
        }
        if(snow)ctx.fill();else ctx.stroke();
        if(weather==='storm'&&!reduced.matches){
          const lum=PondLandscape.lightning(t,1);if(lum>.02){ctx.fillStyle='rgba(210,227,246,'+(lum*.28)+')';ctx.fillRect(0,0,W,H);}
        }
      }else if(weather==='wind'){
        ctx.fillStyle='rgba(196,178,109,.68)';
        for(let i=0;i<19;i++){
          const x=(i*389.8+t*(31+i%6))%(W+20)-10,y=(i*97+Math.sin(t+i)*8+t*2)%H;
          ctx.beginPath();ctx.ellipse(x,y,2.65,1.05,Math.sin(t*2+i),0,Math.PI*2);ctx.fill();
        }
      }
    }
    return {show,select,draw,get view(){return view;},get ready(){return ready;},get fallback(){return usingFallback;},get previous(){return previousView;}};
  }
  window.PondFilm={create};
})();
