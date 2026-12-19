(() => {
  'use strict';
  const $=id=>document.getElementById(id), clamp=(x,l,h)=>Math.max(l,Math.min(h,x));
  const names={fish:'塘鱼',shrimp:'淡水虾',turtle:'乌龟',rabbit:'野兔',squirrel:'松鼠',grasshopper:'蚂蚱'};
  const verbs={swim:'游动',forage:'觅食',hop:'跳跃',scurry:'穿行草丛',rest:'休息',graze:'取食',shelter:'避风',court:'求偶配对',brood:'育幼'};
  const seasons={spring:'春',summer:'夏',autumn:'秋',winter:'冬'};
  const weather={clear:'晴',wind:'风',rain:'雨',storm:'雷暴'};
  const matureDays={fish:15,shrimp:10,turtle:43,rabbit:12,squirrel:21,grasshopper:9};
  const canvas=$('fauna'),ctx=canvas.getContext('2d');
  const habitat=window.PondHabitat;
  const controlsWindow=new URLSearchParams(location.search).get('mode')==='control';
  let tool='observe',tab='life',selected=null,uiHidden=false,lastStats=0,toastTimer,lastFrame=null;
  let seconds=0,frameAt=0,zoom=1,centerX=.5,centerY=.5,view={x:0,y:0,w:1,h:1};
  let marks=[],chatBusy=false,model='',modelChoices=[],statusRequest=0;
  const history=[],iconCells={};
  function say(text){$('notice').textContent=text;$('notice').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>{$('notice').hidden=true;},2700);}
  function effect(evt){
    if(evt.kind==='water'||evt.kind==='feed'){marks.push({x:evt.x,y:evt.y,t:seconds,kind:evt.kind});if(marks.length>20)marks.shift();}
  }
  let lens=null;
  const film=PondFilm.create(mode=>{
    if(mode!=='eco'){selected=null;$('subject').hidden=true;if(lens?.isOpen)lens.close();}
    void act({state:{view:mode}});
  });
  film.show('pond');
  const link=PondLink.create({habitat,role:controlsWindow?'control':'wallpaper',onEvent:effect,onNotice:say,onView:mode=>{
    if(mode!=='eco'){selected=null;$('subject').hidden=true;if(lens?.isOpen)lens.close();}
    film.show(mode);
  }});
  const landscape=PondLandscape.mount($('landscape'),window.POND_ART||'assets/pond.webp',habitat);
  lens=PondLens.create(()=>link.world);
  const current=()=>link.world.getControls();
  const cleanNumber=n=>Number.isFinite(n)?Math.floor(n):0;
  const safeRead=k=>{try{return localStorage.getItem(k);}catch{return null;}};
  const safeSave=(k,v)=>{try{localStorage.setItem(k,v);}catch{}};
  async function act(command){try{await link.action(command);updateUI();}catch{say('操作未能同步，请重新打开控制台后再试。');}}
  function fit(){
    const W=innerWidth,H=innerHeight,aspect=32/9;
    const h=Math.max(H,W/aspect)*zoom,w=h*aspect;
    centerX=clamp(centerX,W/(2*w),1-W/(2*w));centerY=clamp(centerY,H/(2*h),1-H/(2*h));
    view={x:W/2-centerX*w,y:H/2-centerY*h,w,h};
    const dpr=Math.min(devicePixelRatio||1,2,7680/W,Math.sqrt(16700000/(W*H)));
    const bw=Math.max(1,Math.round(W*dpr)),bh=Math.max(1,Math.round(H*dpr));
    if(canvas.width!==bw||canvas.height!==bh){canvas.width=bw;canvas.height=bh;}
    ctx.setTransform(bw/W,0,0,bh/H,0,0);
  }
  function toArt(x,y){return {x:(x-view.x)/view.w,y:(y-view.y)/view.h};}
  function focusAnimal(a){
    if(!a)return;
    if(film.view!=='eco')film.select('eco');
    const px=view.x+a.x*view.w,py=view.y+a.y*view.h;
    if(px<45||px>innerWidth-45||py<42||py>innerHeight-42){centerX=a.x;centerY=a.y;fit();}
    selected=a.id;$('subject').hidden=false;subject();
  }
  function subject(){
    if(selected===null)return;
    const a=link.world.animals.find(v=>v.id===selected);
    if(!a){selected=null;$('subject').hidden=true;say('这只个体已结束在水塘里的生命。');return;}
    const mature=a.stage==='adult',sex=a.sex==='female'?'雌性':'雄性';
    $('subject-name').textContent=names[a.species]+' · '+(mature?'成体':'幼体');
    $('subject-info').textContent=sex+'　'+cleanNumber(a.age)+' 生态日　'+(a.generation?'第 '+a.generation+' 代后代':'初代居民');
    $('growth-bar').style.width=(Math.min(1,a.age/matureDays[a.species])*100)+'%';
    const brood=link.world.nests.find(n=>n.mother===a.id);
    const family=a.parentIds?.length?'　双亲 #'+a.parentIds.join('、#'):'';
    let broodLabel='';
    if(brood){
      const gestating=brood.kind==='gestation';
      const label=gestating?'孕育幼仔':brood.kind==='brood'?'抱卵中':'已产卵';
      broodLabel='　'+label+'，约 '+Math.max(1,Math.ceil(brood.hatch-link.world.days))+' 生态日后'+(gestating?'出生':'孵化');
    }
    $('subject-detail').textContent='#'+a.id+'　'+(verbs[a.behavior]||'活动中')+broodLabel+family;
    const p=$('portrait'),c=p.getContext('2d');c.clearRect(0,0,p.width,p.height);
    PondFauna.drawPortrait(c,a.species,p.width/2,p.height/2,p.height*.66,seconds,0,a.id);
  }
  function setTool(next){
    if(film.view!=='eco')film.select('eco');
    tool=next;
    for(const k of ['observe','feed','micro'])$('tool-'+k).setAttribute('aria-pressed',String(k===next));
    if(next==='feed')say('点水面投喂，观察附近的鱼虾。');
    if(next==='micro')say('点一处水面，取一滴塘水。');
  }
  for(const k of ['observe','feed','micro'])$('tool-'+k).onclick=()=>setTool(k);
  $('close-subject').onclick=()=>{selected=null;$('subject').hidden=true;};
  function showTab(next){
    tab=next;
    for(const k of ['life','climate','ai']){$('tab-'+k).setAttribute('aria-pressed',String(k===next));$(k+'-pane').hidden=k!==next;}
    if(next==='ai')void refreshModel();
    updateUI();
  }
  for(const k of ['life','climate','ai'])$('tab-'+k).onclick=()=>showTab(k);
  function panel(open,next){
    $('panel').hidden=!open;$('journal').setAttribute('aria-expanded',String(open));
    if(open)showTab(next||tab);
  }
  $('journal').onclick=()=>panel($('panel').hidden);$('close-panel').onclick=()=>panel(false);
  $('ask').onclick=()=>{panel(true,'ai');$('prompt').focus();};
  function pure(next){uiHidden=next;$('chrome').hidden=next;$('restore-hud').hidden=!next;if(next)$('notice').hidden=true;}
  $('hide-hud').onclick=()=>pure(true);$('restore-hud').onclick=()=>pure(false);
  document.addEventListener('keydown',e=>{
    if(e.isComposing||['INPUT','TEXTAREA','SELECT'].includes(document.activeElement.tagName)&&e.key!=='Escape')return;
    if(e.key==='Escape'){
      if(lens.isOpen)lens.close();else if(uiHidden)pure(false);else if(!$('panel').hidden)panel(false);else if(selected!==null)$('close-subject').click();return;
    }
    if(e.ctrlKey||e.metaKey||e.altKey)return;
    if(e.key.toLowerCase()==='h')pure(!uiHidden);
    if(e.key.toLowerCase()==='j'){pure(false);panel($('panel').hidden);}
  });
  for(const k of ['season','weather','speed'])$(k).onchange=()=>void act({state:{[k]:k==='speed'?Number($(k).value):$(k).value}});
  $('pause').onclick=()=>void act({state:{paused:!current().paused}});
  let drag=null;
  canvas.onpointerdown=e=>{
    if(e.button!==0)return;
    drag={id:e.pointerId,x:e.clientX,y:e.clientY,cx:centerX,cy:centerY,moved:false};
    try{canvas.setPointerCapture(e.pointerId);}catch{}
  };
  canvas.onpointermove=e=>{
    if(!drag||e.pointerId!==drag.id)return;
    const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
    if(Math.hypot(dx,dy)>6)drag.moved=true;
    if(drag.moved){centerX=drag.cx-dx/view.w;centerY=drag.cy-dy/view.h;fit();}
  };
  canvas.onpointercancel=()=>{drag=null;};
  canvas.onpointerup=e=>{
    if(!drag||drag.id!==e.pointerId)return;
    const pan=drag.moved;drag=null;if(pan)return;
    const {x,y}=toArt(e.clientX,e.clientY),wet=habitat.isWater(x,y);
    if(tool==='micro'){if(wet)lens.open(x,y);else say('请从水面取样。');return;}
    if(tool==='feed'){if(wet){void act({event:'feed',x,y});say('食物已落入水中。');}else say('请把食物投在水里。');return;}
    const hit=PondFauna.hit(link.world,view,e.clientX,e.clientY);
    if(hit){focusAnimal(hit);return;}
    if(wet)void act({event:'water',x,y});
    if(selected!==null){selected=null;$('subject').hidden=true;}
  };
  canvas.addEventListener('wheel',e=>{
    e.preventDefault();const at=toArt(e.clientX,e.clientY),old=zoom;
    zoom=clamp(zoom*Math.exp(-e.deltaY*.0015),1,2.8);
    centerX=at.x-(e.clientX-innerWidth/2)/(view.w*zoom/old);centerY=at.y-(e.clientY-innerHeight/2)/(view.h*zoom/old);fit();
  },{passive:false});
  for(const [id,name] of Object.entries(names)){
    const btn=document.createElement('button');btn.className='species-cell';btn.dataset.species=id;btn.title='观察一只'+name;
    const art=document.createElement('canvas');art.width=154;art.height=64;art.setAttribute('aria-hidden','true');
    const label=document.createElement('b');label.textContent=name;const n=document.createElement('span');n.className='num';
    btn.append(art,label,n);$('species-grid').append(btn);iconCells[id]={art,n};
    btn.onclick=()=>{
      const group=link.world.animals.filter(a=>a.species===id);if(!group.length){say('此刻还没有观察到'+name);return;}
      const i=group.findIndex(a=>a.id===selected);
      focusAnimal(group[(i+1)%group.length]);if(innerWidth<850)panel(false);
    };
  }
  let lastLog='';
  function updateUI(){
    const w=link.world,s=w.getStats(),c=w.getControls();
    $('sky-label').textContent=seasons[s.season]+' · '+(s.season==='winter'&&s.weather==='rain'?'雪':weather[s.weather]);
    $('date-label').textContent=(c.paused?'已暂停 · ':c.speed>1?c.speed+'× · ':'')+'第 '+s.day+' 天';
    for(const k of ['season','weather','speed']){if(document.activeElement!==$(k))$(k).value=String(c[k]);}
    $('pause').textContent=c.paused?'继续生态时间':'暂停生态时间';$('pause').setAttribute('aria-pressed',String(c.paused));
    if(!$('panel').hidden&&tab==='life'){
      $('pop-total').textContent=s.totalAnimals+' 只动物';
      for(const [k,{art,n}] of Object.entries(iconCells)){
        n.textContent=s.population[k];const a=art.getContext('2d');a.clearRect(0,0,art.width,art.height);
        PondFauna.drawPortrait(a,k,art.width/2,art.height*.50,art.height*.64,seconds,0,k==='fish'?7:1);
      }
      $('brood-count').textContent=w.nests.length?w.nests.length+' 批孕育中':'';
      const entries=w.events.slice(0,5),key=entries.map(e=>e.day+e.text).join('|');
      if(lastLog!==key || !$('life-events').children.length){
        lastLog=key;$('life-events').replaceChildren();
        for(const e of entries){const li=document.createElement('li'),d=document.createElement('small');d.textContent='第 '+e.day+' 天';li.append(d,document.createTextNode(e.text));$('life-events').append(li);}
        if(!entries.length){const li=document.createElement('li');li.textContent='水塘刚刚开始记录。调快生态时间，可以看到新一代出生。';$('life-events').append(li);}
      }
    }
    subject();
  }
  async function refreshModel(){
    const generation=++statusRequest;
    const info=await link.status().catch(()=>({models:[]}));
    if(generation!==statusRequest)return;
    modelChoices=Array.isArray(info.models)?info.models:[];
    const past=safeRead('pond.model.v1');model=modelChoices.includes(past)?past:(info.model||modelChoices[0]||'');
    const select=$('model-select');select.replaceChildren();
    for(const id of modelChoices.length?modelChoices:['']){
      const op=document.createElement('option');op.value=id;op.textContent=id||'尚未连接对话模型';select.append(op);
    }
    select.value=model;select.disabled=!model; $('ai-status').textContent=model?'本地大模型在线 · '+model:'离线观察助手 · 可查询水塘实况';
    $('model-note').textContent=model?'自由对话和当前水塘数据由本机 Ollama 处理。':
      link.local?'运行 Enable-Local-AI.cmd 后点「刷新」，即可启用本地模型自由对话。':'Windows 完整版可接入本地 Ollama，自由对话。此处可离线查询水塘，或用中文改变天气。';
  }
  $('model-select').onchange=()=>{model=$('model-select').value;safeSave('pond.model.v1',model);};
  $('refresh-model').onclick=()=>void refreshModel();
  function message(text,user=false){const log=$('dialogue');log.querySelector('.welcome')?.remove();const p=document.createElement('div');p.className='msg'+(user?' user':'');p.textContent=text;log.append(p);while(log.childElementCount>25)log.firstElementChild.remove();log.scrollTop=log.scrollHeight;return p;}
  async function send(text){
    text=text.trim();if(!text||chatBusy)return;chatBusy=true;$('send').disabled=true;$('prompt').value='';message(text,true);
    try{
      const cmd=PondObserver.interpret(text,link.world);let reply;
      if(cmd){if(cmd.action)await link.action(cmd.action);reply=cmd.reply;message(reply);}
      else if(model){
        const bubble=message('在等本地模型回复…');
        try{const answer=await link.chat(text,model,history.slice(-8));reply=answer.reply;bubble.textContent=reply;}
        catch(e){bubble.textContent=e.message||'本地模型暂时没有回应';}
      }else message('这一句需要对话模型。你也可以先问“现在有几只乌龟？”或说“把季节换成冬天”。');
      if(reply){history.push({role:'user',content:text},{role:'assistant',content:reply});if(history.length>8)history.splice(0,history.length-8);}
      updateUI();
    }catch{message('这次操作没有完成，请再试一次。');}finally{chatBusy=false;$('send').disabled=false;$('dialogue').scrollTop=$('dialogue').scrollHeight;}
  }
  $('ask-form').onsubmit=e=>{e.preventDefault();void send($('prompt').value);};
  $('prompt').addEventListener('keydown',e=>{if(e.key==='Enter'&&(e.isComposing||e.keyCode===229))e.preventDefault();});
  document.querySelectorAll('[data-query]').forEach(b=>b.onclick=()=>void send(b.dataset.query));
  let audio=null;
  async function sound(on){
    if(!on){if(audio){const old=audio;audio=null;await old.ac.close().catch(()=>{});}return;}
    try{
      const ac=new (window.AudioContext||window.webkitAudioContext)();await ac.resume();
      const clip=ac.createBuffer(1,ac.sampleRate*4,ac.sampleRate),s=clip.getChannelData(0);
      for(let i=0,v=0;i<s.length;i++){v=.69*v+.31*(Math.random()*2-1);s[i]=v;}
      const src=ac.createBufferSource();src.buffer=clip;src.loop=true;
      const lp=ac.createBiquadFilter();lp.type='lowpass';lp.frequency.value=480;
      const vol=ac.createGain();vol.gain.value=.014;src.connect(lp).connect(vol).connect(ac.destination);src.start();
      audio={ac,lp,vol,clip,lastThunder:-30};
    }catch{$('audio').checked=false;say('当前播放器无法启用环境声。');}
  }
  $('audio').onchange=()=>void sound($('audio').checked);
  function ambience(c,t){
    if(!audio)return;const {ac,lp,vol}=audio,n=ac.currentTime;
    const mute=document.hidden||current().paused;
    vol.gain.setTargetAtTime(mute?0:.017+.10*c.rain+.08*c.wind,n,.6);
    lp.frequency.setTargetAtTime(500+1700*c.rain+420*c.wind,n,1);
    if(!mute&&PondLandscape.lightning(t,c.storm)>.12&&t-audio.lastThunder>4){
      audio.lastThunder=t;const at=n+.55,rumble=ac.createBufferSource(),f=ac.createBiquadFilter(),g=ac.createGain();
      rumble.buffer=audio.clip;rumble.loop=true;rumble.playbackRate.value=.64;f.type='lowpass';f.frequency.value=155;
      g.gain.setValueAtTime(.001,at);g.gain.exponentialRampToValueAtTime(.7,at+.28);g.gain.exponentialRampToValueAtTime(.001,at+3.1);
      rumble.connect(f).connect(g).connect(ac.destination);rumble.start(at);rumble.stop(at+3.2);
      rumble.onended=()=>{rumble.disconnect();f.disconnect();g.disconnect();};
    }
  }
  function drawFood(w){
    for(const f of w.food){
      const x=view.x+f.x*view.w,y=view.y+f.y*view.h,r=Math.max(1,view.h*.0025);
      for(let i=0;i<Math.ceil(6*f.amount);i++){
        const ph=i*2.4+f.id,dx=Math.cos(ph)*r*(1+.55*i),dy=Math.sin(ph)*r*(1+.48*i);
        ctx.beginPath();ctx.ellipse(x+dx,y+dy,r*1.15,r*.7,ph,0,Math.PI*2);ctx.fillStyle=i%2?'#e8bd6f':'#bd874a';ctx.fill();
      }
    }
  }
  function frame(now){
    requestAnimationFrame(frame);
    if(document.hidden||now-frameAt<1000/32)return;frameAt=now;
    const dt=lastFrame===null?0:clamp((now-lastFrame)/1000,0,1);lastFrame=now;
    link.step(dt);const w=link.world; if(!current().paused)seconds+=dt;
    marks=marks.filter(m=>seconds-m.t<4);
    if(film.view==='eco'){
      landscape.draw(w,view,seconds,marks);
      ctx.clearRect(0,0,innerWidth,innerHeight);PondFauna.draw(ctx,w,view,seconds,selected);drawFood(w);
    }else film.draw(w,seconds);
    if(lens.isOpen)lens.draw(seconds);ambience(w.climate,seconds);
    if(now-lastStats>400){lastStats=now;updateUI();}
  }
  addEventListener('resize',fit);
  document.addEventListener('visibilitychange',()=>{lastFrame=null;if(document.hidden&&audio)audio.vol.gain.setTargetAtTime(0,audio.ac.currentTime,.12);});
  addEventListener('pagehide',e=>{if(!e.persisted){link.destroy();landscape.destroy();}});
  window.PondApp=Object.freeze({get world(){return link.world;},get view(){return {...view};},get controls(){return current();},get mode(){return tool;},get renderer(){return landscape.getRenderer();},get presentation(){return film.view;},get filmReady(){return film.ready;}});
  fit();updateUI();if(controlsWindow)panel(true,'life');requestAnimationFrame(frame);
})();
