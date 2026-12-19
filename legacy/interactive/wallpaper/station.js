(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const defaults = {waves:.48, stars:.52, warmth:.50, mist:.23};
  const dimensions = {waves:'海浪', stars:'星光', warmth:'色温', mist:'海雾'};
  const presets = {
    blue:{waves:.22, stars:.7, warmth:.28, mist:.16},
    amber:{waves:.37, stars:.28, warmth:.9, mist:.26},
    storm:{waves:.92, stars:.16, warmth:.24, mist:.72},
  };
  const localHost = location.protocol === 'http:' && ['127.0.0.1','localhost'].includes(location.hostname);
  const isController = new URLSearchParams(location.search).get('mode') === 'control';
  const history = [];
  let state = {...defaults}, selectedModel = '', models = [], service = false;
  let lastSeq = null, pending = 0, editing = '', lockChat = false, pollBusy = false, toastTimeout;
  let actions = Promise.resolve(), requestGeneration = 0, statusGeneration = 0;
  function getLocal(k) { try {return localStorage.getItem(k);} catch {return null;} }
  function keep(k,v) { try {localStorage.setItem(k,v);} catch {} }
  function safeState(changes) {
    const next = {...state};
    for (const k of Object.keys(dimensions)) {
      if (typeof changes?.[k] === 'number' && Number.isFinite(changes[k])) next[k] = Math.max(0,Math.min(1,changes[k]));
    }
    return next;
  }
  try { state = safeState(JSON.parse(getLocal('tidal.scene.1') || '{}')); } catch {}
  const scene = window.TidalScene.mount($('sky'), state);
  const sliders = $('sliders');
  for (const [key,label] of Object.entries(dimensions)) {
    const row = document.createElement('div');
    row.className = 'range-row';
    const tag = document.createElement('label');
    tag.htmlFor = key; tag.textContent = label;
    const out = document.createElement('output'); out.id = key+'-value'; out.htmlFor = key;
    const input = document.createElement('input');
    Object.assign(input,{id:key,type:'range',min:'0',max:'100',step:'1'});
    input.addEventListener('pointerdown',()=> {editing=key;});
    input.addEventListener('pointercancel',()=> {editing='';});
    input.addEventListener('pointerup',()=> {setTimeout(()=>{if(editing===key)editing='';},0);});
    input.addEventListener('input',()=> {editing=key; apply({[key]: +input.value/100});});
    input.addEventListener('change',()=> {const value = +input.value/100; editing=''; void change({[key]:value});});
    input.addEventListener('blur',()=> {editing='';});
    row.append(tag,out,input); sliders.append(row);
  }
  function apply(partial) {
    state = safeState(partial);
    scene.setState(state);
    for (const key of Object.keys(state)) {
      const percent = Math.round(state[key]*100);
      $(key).value = String(percent); $(key+'-value').textContent = percent+'%';
    }
    keep('tidal.scene.1',JSON.stringify(state));
  }
  apply(state);
  function renderEvent(kind) { if (kind === 'ripple' || kind === 'meteor') scene.trigger(kind); }
  function receive(data,allowChanges=true) {
    if (!data || typeof data.seq !== 'number') return;
    if (lastSeq !== null && data.seq < lastSeq) return;
    if (lastSeq !== null) for (const evt of data.events || []) {
      if (evt.seq > lastSeq) renderEvent(evt.kind);
    }
    lastSeq=data.seq;
    if (allowChanges && data.state && !editing) apply(data.state);
  }
  async function api(path, body, timeout=4500) {
    const ctrl = new AbortController(), timer = setTimeout(()=>ctrl.abort(),timeout);
    try {
      const res = await fetch('/api/'+path,{method: body ? 'POST':'GET',cache:'no-store',signal:ctrl.signal,
        ...(body ? {headers:{'Content-Type':'application/json'},body:JSON.stringify(body)} : {})});
      const data = await res.json();
      if (!res.ok) throw new Error(data.message || data.error || '观测站暂时没有回应');
      return data;
    } catch(e) {
      if (e.name==='AbortError') throw new Error('等待超时，请稍后再试。');
      throw e;
    } finally {clearTimeout(timer);}
  }
  async function sync() {
    if (!localHost || pending || editing || pollBusy) return;
    pollBusy=true;const generation=requestGeneration;
    try {
      const data=await api('state');
      if(generation!==requestGeneration||pending||editing) return;
      // Polls are serial. A lower sequence on a new poll identifies a restarted station.
      if (lastSeq!==null && data.seq<lastSeq) lastSeq=null;
      receive(data);service=true;
    } catch {service=false;lastSeq=null;} finally {pollBusy=false;}
  }
  function change(partial={},event) {
    apply(partial);
    if (!localHost || !service) {renderEvent(event);return Promise.resolve();}
    ++requestGeneration;++pending;
    actions = actions.then(async()=>{
      try {const data=await api('action',{state:partial,...(event?{event}:{})});receive(data,pending===1);}
      catch {renderEvent(event);toast('已在当前画面生效。重新连接后可同步到桌面。');}
      finally {--pending;}
    });
    return actions;
  }
  function toast(text) {
    $('toast').textContent=text;$('toast').hidden=false;
    clearTimeout(toastTimeout);toastTimeout=setTimeout(()=>{$('toast').hidden=true;},3100);
  }
  async function refreshModel() {
    const gen=++statusGeneration;
    let status={connected:false,models:[],model:''}, backend=false;
    if(localHost) {
      try {status=await api('status',null,6000); backend=true;} catch {}
    }
    if(gen!==statusGeneration)return;
    const candidates=Array.isArray(status.models)?status.models.filter(x=>typeof x==='string'):[];
    models=candidates;
    const pref=getLocal('tidal.model.1');
    selectedModel=candidates.includes(pref)?pref:candidates.includes(status.model)?status.model:(candidates[0]||'');
    const sel=$('model-select');sel.replaceChildren();
    for(const name of candidates.length?candidates:['']) {
      const opt=document.createElement('option');opt.value=name;opt.textContent=name||(status.connected?'尚无本地对话模型':'未连接');sel.append(opt);
    }
    sel.value=selectedModel;sel.disabled=!candidates.length;
    $('station-status').textContent=selectedModel?'本地 AI 对话在线':'离线场景指令可用';
    $('status-dot').classList.toggle('online',Boolean(selectedModel));
    $('model-caption').textContent=selectedModel || (status.connected?'尚未安装模型':'未连接');
    $('model-help').textContent=selectedModel?'对话通过本机 Ollama 处理。场景指令可以直接改变桌面。':
      !backend?'双击 Start.cmd 打开完整控制台。需要自由对话时，再运行 Enable-Local-AI.cmd。':
      '运行安装包里的 Enable-Local-AI.cmd 启用本机 Ollama 模型，然后点「刷新」。';
  }
  $('model-select').addEventListener('change',()=>{selectedModel=$('model-select').value;keep('tidal.model.1',selectedModel);$('model-caption').textContent=selectedModel;});
  $('refresh-model').addEventListener('click',async()=>{$('refresh-model').disabled=true;await refreshModel();$('refresh-model').disabled=false;});
  $('model-toggle').addEventListener('click',()=>{
    const open=$('model-box').hidden;$('model-box').hidden=!open;$('model-toggle').setAttribute('aria-expanded',String(open));if(open)void refreshModel();
  });
  function tab(name) {
    for(const id of ['chat','scene']) {
      $('tab-'+id).setAttribute('aria-selected',String(name===id));$(id+'-pane').hidden=name!==id;
    }
  }
  $('tab-chat').onclick=()=>tab('chat');$('tab-scene').onclick=()=>tab('scene');
  function dock(open,focus=false) {
    $('dock').hidden=!open;$('open-dock').hidden=open;$('open-dock').setAttribute('aria-expanded',String(open));
    if(open){ if(focus) $('prompt').focus(); void refreshModel();} else if(focus)$('open-dock').focus();
  }
  $('open-dock').onclick=()=>dock(true);$('close-dock').onclick=()=>dock(false,true);
  document.addEventListener('keydown',e=>{
    if(e.isComposing)return;
    if(e.key==='Escape'){dock(false,true);return;}
    if(e.key==='/'&&!['TEXTAREA','INPUT','SELECT'].includes(document.activeElement.tagName)){
      e.preventDefault();tab('chat');dock(true,true);
    }
  });
  document.querySelectorAll('[data-preset]').forEach(btn=>btn.onclick=()=>{void change(presets[btn.dataset.preset]);toast('已切换至'+btn.textContent);});
  $('reset-scene').onclick=()=>{void change(defaults);toast('已恢复初始海景');};
  function bubble(text,role,problem=false) {
    const log=$('reply-list');log.querySelector('.welcome')?.remove();
    const p=document.createElement('div');p.className='bubble '+role+(problem?' problem':'');p.textContent=text;log.append(p);
    while(log.children.length>32)log.firstElementChild.remove();
    log.scrollTop=log.scrollHeight;return p;
  }
  function remember(role,content){history.push({role,content});if(history.length>8)history.shift();}
  async function sendText(text) {
    text=text.trim();if(!text||lockChat)return;
    $('prompt').value='';$('prompt').style.height='auto';
    bubble(text,'user');lockChat=true;$('send').disabled=true;
    try {
      const match=window.TidalIntents.interpret(text,state);
      if(match) {
        const patch={};
        for(const k of Object.keys(defaults))if(match.state[k]!==state[k])patch[k]=match.state[k];
        await change(patch,match.event);bubble(match.reply,'assistant');remember('user',text);remember('assistant',match.reply);return;
      }
      if(!models.length||!localHost) {
        bubble('自由对话需要连接本地模型。打开下方「对话模型」查看连接方式，海浪、星光、海雾指令现在就能用。','assistant',true);
        return;
      }
      const thinking=bubble('正在等本地模型回复…','assistant');
      try {
        const answer=await api('chat',{message:text,model:selectedModel,history:history.slice(-8)},155000);
        receive(answer);thinking.textContent=answer.reply;remember('user',text);remember('assistant',answer.reply);
      } catch(e) {
        thinking.classList.add('problem');thinking.textContent='模型暂时无法回复。'+(e.message||'请检查 Ollama 是否运行，再重试。');void refreshModel();
      }
      $('reply-list').scrollTop=$('reply-list').scrollHeight;
    } finally {lockChat=false;$('send').disabled=false;}
  }
  $('message-form').addEventListener('submit',e=>{e.preventDefault();void sendText($('prompt').value);});
  $('prompt').addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey&&!e.isComposing&&e.keyCode!==229){e.preventDefault();$('message-form').requestSubmit();}});
  $('prompt').addEventListener('input',()=>{$('prompt').style.height='auto';$('prompt').style.height=Math.min($('prompt').scrollHeight,82)+'px';});
  document.querySelectorAll('[data-say]').forEach(btn=>btn.onclick=()=>{void sendText(btn.dataset.say);});
  dock(isController);void sync();if(!isController)void refreshModel();
  if(localHost) {
    setInterval(()=>{if(!document.hidden)void sync();},750);
    setInterval(()=>{if(!document.hidden&&!$('dock').hidden&&!lockChat)void refreshModel();},30000);
    document.addEventListener('visibilitychange',()=>{if(!document.hidden){void sync();if(!$('dock').hidden)void refreshModel();}});
  }
})();
