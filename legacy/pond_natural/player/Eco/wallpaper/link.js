/* The renderer may run in several windows. Only the lease holder publishes time. */
(() => {
  'use strict';
  const seed = 0x76a410ac;
  const channel = 'willow-pond.world.v1';
  const cap = (n, a, b) => Math.min(b, Math.max(a, n));
  const validPoint = v => Number.isFinite(v) && v >= 0 && v <= 1;
  function uid() {
    return globalThis.crypto?.randomUUID?.() || Date.now().toString(36)+'-'+Math.random().toString(36).slice(2);
  }
  function create({habitat, role='wallpaper', onEvent, onNotice, onView}) {
    role = role === 'control' ? 'control' : 'wallpaper';
    const local = !globalThis.POND_STANDALONE && location.protocol === 'http:' &&
      ['127.0.0.1','localhost'].includes(location.hostname);
    const client = uid(), announced = new Set();
    const instantiate = snapshot => PondLife.create({seed, habitat, snapshot});
    let world = instantiate(), closed = false, appliedSeq = 0, lastRevision = -1;
    let leader = false, connected = false, knownIdentity = false, initialized = false;
    let lastStored = 0, lastStoredDays = -1, lastStoredSeq = -1, observedSeq = 0;
    let queue = Promise.resolve(), cycling = null;
    const enqueue = task => {
      const p = queue.then(()=>closed ? undefined : task());
      queue = p.catch(()=>{});
      return p;
    };
    function once(set, id) {
      if (set.has(id)) return false;
      set.add(id);
      if(set.size>1024) set.delete(set.values().next().value);
      return true;
    }
    function eventPosition(kind, x, y, id) {
      if (validPoint(x) && validPoint(y)) return {x,y};
      if(kind==='feed' || kind==='water') {
        // A model may request feeding without specifying a location. Both windows
        // must place it in exactly the same part of the pond.
        let s = 37;
        for(const c of String(id)) s=(Math.imul(s,31)+c.charCodeAt(0))>>>0;
        return habitat.sample('water',()=>((s=(Math.imul(s,1664525)+1013904223)>>>0)/4294967296));
      }
      return {x:.5,y:.5};
    }
    function applyEvent(kind, x, y, id, notify=true) {
      const point=eventPosition(kind,x,y,id);
      if(kind==='feed') world.feed(point.x,point.y);
      if(once(announced,id) && notify) onEvent?.({kind,...point,seq:id});
    }
    function consume(reply, silent=false) {
      if (!Number.isSafeInteger(reply?.seq) || reply.seq<appliedSeq) return;
      world.setControls(reply.state || {});
      if(reply.state?.view)onView?.(reply.state.view);
      for(const e of (reply.events||[])) {
        if(e.seq>appliedSeq && e.seq<=reply.seq) applyEvent(e.kind,e.x,e.y,e.seq,!silent);
      }
      observedSeq=Math.max(observedSeq,reply.seq);
      appliedSeq=reply.seq;
    }

    const savedKey=channel+'.checkpoint', lockKey=channel+'.owner', commandKey=channel+'.command.';
    let storage=null, localLeader=false, lockRelease=null, requestingLock=false, useWebLocks=false;
    let lastDiskRev='', diskApplied=new Set(), diskDirty=false, diskLeaderAt=0;
    if(!local) {
      try { storage=window.localStorage; storage.getItem(savedKey); } catch {storage=null;}
      useWebLocks=!!(storage && navigator.locks?.request);
    }
    const bytesRead=k=>{try{return JSON.parse(storage?.getItem(k)||'null');}catch{return null;}};
    const bytesWrite=(k,v)=>{try{storage.setItem(k,JSON.stringify(v));return true;}catch{return false;}};
    const remove=k=>{try{storage?.removeItem(k);}catch{}};
    function restoreDisk() {
      const packet=bytesRead(savedKey);
      if(packet?.snapshot && packet.rev!==lastDiskRev) {
        world=instantiate(packet.snapshot);lastDiskRev=packet.rev;
        diskApplied=new Set(packet.commands||[]);diskDirty=false;
      }
    }
    function applyLocal(cmd, notify=true) {
      if(!once(diskApplied,cmd.id))return;
      if(cmd.state)world.setControls(cmd.state);
      if(cmd.state?.view)onView?.(cmd.state.view);
      if(cmd.event)applyEvent(cmd.event,cmd.x,cmd.y,cmd.id,notify);
      diskDirty=true;
    }
    function pendingCommands() {
      const commands=[];
      try {
        for(let i=0;i<storage.length;i++) {
          const k=storage.key(i);
          if(k?.startsWith(commandKey)) {const cmd=bytesRead(k);if(cmd?.id)commands.push(cmd);}
        }
      } catch {}
      return commands.sort((a,b)=>a.at-b.at || String(a.id).localeCompare(String(b.id)));
    }
    function writeDisk(force=false) {
      if(!storage || !localLeader || (!diskDirty&&!force))return;
      if(!useWebLocks && bytesRead(lockKey)?.client!==client) {localLeader=false;return;}
      const pending=pendingCommands();
      for(const cmd of pending)applyLocal(cmd);
      const rev=uid();
      if(bytesWrite(savedKey,{rev,snapshot:world.snapshot(),commands:[...diskApplied].slice(-128)})) {
        lastDiskRev=rev;diskDirty=false;lastStored=Date.now();
        for(const cmd of pending)if(diskApplied.has(cmd.id))remove(commandKey+cmd.id);
      }
    }
    function assumeLocalLease() {
      restoreDisk(); localLeader=true;
      for(const cmd of pendingCommands())applyLocal(cmd);
      if(!lastDiskRev || diskDirty)writeDisk(true);
    }
    function electLocal() {
      if(!storage){localLeader=true;return;}
      if(document.hidden)return;
      if(useWebLocks) {
        if(localLeader||requestingLock)return;
        requestingLock=true;
        navigator.locks.request(lockKey,{ifAvailable:true},async lock=>{
          if(!lock||closed||document.hidden)return;
          assumeLocalLease();
          await new Promise(resolve=>{lockRelease=resolve;});
          lockRelease=null;
        }).catch(()=>{useWebLocks=false;}).finally(()=>{requestingLock=false;});
      } else {
        const old=bytesRead(lockKey), now=Date.now();
        if(!old || old.until<now || old.client===client) {
          if(bytesWrite(lockKey,{client,until:now+10000}) && bytesRead(lockKey)?.client===client) {
            diskLeaderAt=now;
            if(!localLeader)assumeLocalLease();
          }
        } else localLeader=false;
      }
    }
    function offlineTick() {
      if(closed || !storage)return;
      if(!localLeader)restoreDisk();
      if(!localLeader || (!useWebLocks && Date.now()-diskLeaderAt>3000))electLocal();
      for(const cmd of pendingCommands())applyLocal(cmd);
      if(localLeader && Date.now()-lastStored>7000)writeDisk();
    }
    function releaseLocal() {
      if(!localLeader)return;
      writeDisk();
      localLeader=false;
      if(lockRelease)lockRelease();
      else if(!useWebLocks && bytesRead(lockKey)?.client===client)remove(lockKey);
    }
    function onStorage(e) {
      if(closed || ![savedKey,lockKey].includes(e.key)&&!e.key?.startsWith(commandKey))return;
      if(e.key===savedKey && !localLeader) restoreDisk();
      if(e.key?.startsWith(commandKey) && e.newValue) {
        const cmd=bytesRead(e.key);if(cmd?.id){applyLocal(cmd);if(localLeader)writeDisk();}
      }
    }

    async function api(path, data, limit=4500) {
      const abort=new AbortController(), timer=setTimeout(()=>abort.abort(),limit);
      try {
        const response=await fetch('/api/'+path,{signal:abort.signal,cache:'no-store',method:data?'POST':'GET',
          ...(data?{headers:{'Content-Type':'application/json'},body:JSON.stringify(data)}:{})});
        const json=await response.json();
        if(!response.ok){const err=new Error(json.message||json.error||'水塘服务暂时没有回应。');err.status=response.status;throw err;}
        return json;
      } catch(e) {
        if(e.name==='AbortError')throw new Error('等待本地水塘超时，请稍后再试。');
        throw e;
      } finally {clearTimeout(timer);}
    }
    async function saveRemote() {
      if(!leader || closed)return;
      const seq=appliedSeq, days=world.days;
      try {
        const result=await api('world',{client,revision:lastRevision,snapshot:world.snapshot(),stats:world.getStats(),appliedSeq:seq});
        lastRevision=result.revision;lastStored=Date.now();lastStoredDays=days;lastStoredSeq=seq;
      } catch(e) {
        if(e.status===409){lastRevision=-1;leader=false;return;}
        throw e;
      }
    }
    async function remoteCycle() {
      if(!knownIdentity) {
        const ident=await api('identity');
        if(ident?.app!=='willow-pond-film-eco-v1')throw new Error('当前地址没有运行柳荫水塘。');
        knownIdentity=true;
      }
      let data=await api('world/lease',{client,role,since:lastRevision});
      // A follower has a predictively advanced local copy. Rebase on canonical
      // time before allowing it to publish its first checkpoint as new writer.
      if(initialized && !leader && data.leader && !Object.hasOwn(data,'snapshot')){
        data=await api('world/lease',{client,role,since:-1});
      }
      if(Object.hasOwn(data,'snapshot')) {
        world=instantiate(data.snapshot||undefined);
        appliedSeq=data.appliedSeq||0;
      }
      lastRevision=data.revision;
      leader=!!data.leader;connected=true;
      consume(data,!initialized);
      initialized=true;
      const changed=lastStoredSeq!==appliedSeq || world.days!==lastStoredDays;
      if(leader && changed && (lastRevision===0||lastStoredSeq!==appliedSeq||Date.now()-lastStored>5000))await saveRemote();
    }
    function tick() {
      if(closed || document.hidden)return Promise.resolve();
      if(!local){offlineTick();return Promise.resolve();}
      if(!cycling)cycling=enqueue(remoteCycle).catch(()=>{
        if(connected)onNotice?.('水塘服务已断开，正在等待重新连接。');
        connected=false;leader=false;lastRevision=-1;knownIdentity=false;
      }).finally(()=>{cycling=null;});
      return cycling;
    }
    function step(seconds) {
      if(closed||document.hidden||!Number.isFinite(seconds)||seconds<=0)return;
      if(local && (!initialized||!connected))return;
      const duration=cap(seconds,0,.25);
      const previous=world.days;
      world.step(duration);
      if(!local && previous!==world.days)diskDirty=true;
    }
    async function action(input={}) {
      const {state,event,x,y}=input;
      if(local) {
        if(!connected)await tick();
        if(!connected)throw new Error('水塘服务尚未连接，请启动 Start.cmd。');
        return enqueue(async()=>{
          const data=await api('action',{...(state?{state}:{}),...(event?{event}:{}),...(validPoint(x)&&validPoint(y)?{x,y}:{})});
          consume(data);if(leader&&lastStoredSeq!==appliedSeq)await saveRemote();
        });
      }
      const cmd={id:uid(),at:Date.now(),state,event,x,y};
      if(storage)bytesWrite(commandKey+cmd.id,cmd);
      applyLocal(cmd);if(localLeader)writeDisk();
    }
    async function status() {
      if(local) {
        try {
          if(!connected)await tick();
          if(connected)return await api('status',null,7000);
        } catch {}
      }
      return {connected:false,model:'',models:[]};
    }
    async function chat(message,model,history=[]) {
      if(!local || !connected)throw new Error('自由对话需要连接 Windows 版中的本地模型。');
      const result=await api('chat',{message,model,history,observations:world.getStats()},155000);
      // Model requests run outside the synchronization queue during inference.
      // A newer action must win over an older response.
      await enqueue(async()=>{
        if(result.seq>=observedSeq)consume(result);
        if(leader&&lastStoredSeq!==appliedSeq)await saveRemote();
      });
      return result;
    }
    // Hidden wallpaper windows must not keep a lease. The next visible window
    // can resume the checkpoint; sleep never turns into hours of catch-up work.
    function visibility(){
      if(document.hidden){if(!local)releaseLocal();else if(leader)void enqueue(saveRemote).catch(()=>{});}
      else void tick();
    }
    function onPageHide(){if(!local)releaseLocal();}
    function destroy() {
      if(closed)return;
      if(!local)releaseLocal();
      closed=true;clearInterval(timer);
      document.removeEventListener('visibilitychange',visibility);
      window.removeEventListener('pagehide',onPageHide);
      window.removeEventListener('storage',onStorage);
    }
    if(!local){restoreDisk();electLocal();window.addEventListener('storage',onStorage);}
    document.addEventListener('visibilitychange',visibility);
    window.addEventListener('pagehide',onPageHide);
    const timer=setInterval(()=>{void tick();},local?1700:2300);
    void tick();
    return {get world(){return world;},get connected(){return connected;},get local(){return local;},
      get leader(){return local?leader:localLeader;},get revision(){return lastRevision;},step,action,status,chat,destroy};
  }
  globalThis.PondLink=Object.freeze({create});
})();
