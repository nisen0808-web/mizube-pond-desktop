/* Explicitly enabled local Ollama controls. Loading this file starts no requests or timers. */
(() => {
  'use strict';
  const root = new URL('./ai/', document.currentScript.src || document.baseURI);
  const kinds = {
    feed: [''], season: ['spring','summer','autumn','winter','auto'],
    weather: ['clear','wind','rain','storm','auto'], observe: [''], none: ['']
  };
  let session = null, timer = 0, generation = 0, cursor = 0, pollBusy = false;
  function load(name) {
    return new Promise((resolve, reject) => {
      const script = document.createElement('script');
      const url = new URL(name + '.js', root);
      url.searchParams.set('v', Date.now().toString(36));
      script.onload = () => { script.remove(); resolve(); };
      script.onerror = () => { script.remove(); reject(new Error('找不到本地 AI 连接文件。请完整解压桌面包。')); };
      script.src = url.href;
      document.head.appendChild(script);
    });
  }
  async function discover() {
    await load('session');
    const info = window.__pondAISession;
    if (!info || !/^http:\/\/127\.0\.0\.1:[0-9]{1,5}$/.test(info.url) || !/^[a-f0-9]{64}$/.test(info.key)) {
      throw new Error('请先双击桌面文件夹中的 assistant.cmd，打开本机 AI。');
    }
    return info;
  }
  function action(packet) {
    if (!packet || !Object.prototype.hasOwnProperty.call(kinds,packet.action) || !kinds[packet.action].includes(packet.value) ||
        typeof packet.reply !== 'string') throw new Error('收到不支持的操作。');
    return {action:packet.action, value:packet.value, reply:packet.reply.slice(0,600)};
  }
  async function ask(message, summary) {
    const info = await discover();
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 100000);
    let response;
    try {
      response = await fetch(info.url + '/api/ask',{method:'POST',cache:'no-store',
        headers:{'Content-Type':'application/json','X-Pond-Key':info.key},
        body:JSON.stringify({message:String(message).slice(0,1000),summary:summary || {}}),signal:controller.signal});
    } catch (error) {
      throw new Error('本窗口连接不到本机 AI。可在 assistant.cmd 打开的控制页输入指令。');
    } finally { clearTimeout(timeout); }
    const result = await response.json();
    if (!response.ok) throw new Error(result.error || '本机模型暂时无法回答。');
    return action(result);
  }
  function disconnect() {
    generation++; clearInterval(timer); timer=0; session=null; cursor=0; pollBusy=false;
  }
  async function connect(onCommand) {
    if (typeof onCommand !== 'function') throw new Error('缺少桌面命令接收器。');
    disconnect();
    const mine = generation;
    const info = await discover();
    await load('commands');
    if (generation !== mine) return;
    const start = window.__pondAICommands;
    session = info;
    cursor = start && start.id === info.id ? start.seq : 0;
    timer = setInterval(async () => {
      if (pollBusy || generation !== mine) return;
      pollBusy = true;
      try {
        await load('commands');
        if (generation !== mine) return;
        const batch = window.__pondAICommands;
        if (!batch || batch.id !== session.id) { disconnect(); return; }
        for (const row of batch.rows || []) {
          if (!Number.isSafeInteger(row.seq) || row.seq <= cursor) continue;
          cursor = row.seq;
          if (Date.now() - row.at < 45000) onCommand(action(row.command));
        }
      } catch (_) { /* A package may be temporarily unavailable while the station closes. */ }
      finally { if (generation === mine) pollBusy=false; }
    }, 1200);
  }
  window.PondAssistant = Object.freeze({ask,connect,disconnect,get connected(){return !!session;}});
})();
