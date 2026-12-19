/* Loading the garden starts no network requests. Local AI is explicitly enabled by the user. */
(() => {
  'use strict';
  const entry = document.currentScript?.src;
  const root = entry ? new URL('./ai/', entry) : null;
  const values = {feed:[''],season:['auto','spring','summer','autumn','winter'],weather:['auto','clear','wind','rain','storm'],observe:[''],none:['']};
  let session=null,timer=0,run=0,seq=0,busy=false;
  function load(name){
    return new Promise((resolve,reject)=>{
      const script=document.createElement('script'),url=new URL(name+'.js',root);
      url.searchParams.set('v',Date.now().toString(36));script.src=url.href;
      script.onload=()=>{script.remove();resolve();};
      script.onerror=()=>{script.remove();reject(Error('请完整解压本机桌面包，并运行 assistant.cmd。'));};
      document.head.appendChild(script);
    });
  }
  async function discover(){
    if(!root)throw Error('本机 AI 请在解压后的桌面包中连接。');
    await load('session');
    const info=window.__pondAISession;
    if(!info||!/^http:\/\/127\.0\.0\.1:[0-9]{1,5}$/.test(info.url)||!/^[a-f0-9]{64}$/.test(info.key))
      throw Error('请先双击本机桌面文件夹内的 assistant.cmd。');
    return info;
  }
  function valid(c){
    if(!c||!Object.prototype.hasOwnProperty.call(values,c.action)||!values[c.action].includes(c.value)||typeof c.reply!=='string')
      throw Error('本机模型返回了不支持的动作。');
    return {action:c.action,value:c.value,reply:c.reply.slice(0,600)};
  }
  async function ask(message,summary){
    const info=await discover(),ctrl=new AbortController(),clock=setTimeout(()=>ctrl.abort(),100000);
    try{
      let response;
      try{response=await fetch(info.url+'/api/ask',{method:'POST',headers:{'Content-Type':'application/json','X-Pond-Key':info.key},cache:'no-store',
        body:JSON.stringify({message:String(message).slice(0,1000),summary:summary||{}}),signal:ctrl.signal});}
      catch(_){throw Error('可在 assistant.cmd 打开的本机控制页输入指令。');}
      const data=await response.json();if(!response.ok)throw Error(data.error||'本机模型暂时无法回答。');return valid(data);
    }finally{clearTimeout(clock);}
  }
  function disconnect(){run++;clearInterval(timer);timer=0;busy=false;session=null;seq=0;}
  async function connect(callback){
    if(typeof callback!=='function')throw Error('缺少指令接收器。');
    disconnect();const mine=run,info=await discover();await load('commands');if(mine!==run)return;
    const first=window.__pondAICommands;seq=first&&first.id===info.id?first.seq:0;session=info;
    timer=setInterval(async()=>{
      if(busy||mine!==run)return;busy=true;
      try{await load('commands');if(mine!==run)return;
        const batch=window.__pondAICommands;if(!batch||batch.id!==info.id){disconnect();return;}
        for(const row of batch.rows||[]){
          if(!Number.isSafeInteger(row.seq)||row.seq<=seq)continue;
          seq=row.seq;if(Date.now()-row.at<45000)callback(valid(row.command));
        }
      }catch(_){/* Ordinary wildlife keeps running when the local controller is closed. */}
      finally{if(mine===run)busy=false;}
    },1200);
  }
  window.PondAssistant=Object.freeze({ask,connect,disconnect,get connected(){return !!session;}});
})();
