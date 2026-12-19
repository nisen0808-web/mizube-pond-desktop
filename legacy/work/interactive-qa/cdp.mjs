import {spawn} from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

export const qa=path.dirname(fileURLToPath(import.meta.url));
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
export async function waitFor(fn,desc='condition',timeout=12000) {
  const start=Date.now();
  let last;
  while(Date.now()-start<timeout) {
    try {const result=await fn();if(result) return result;} catch(err) {last=err;}
    await sleep(170);
  }
  throw Error('Timed out waiting for '+desc+(last?' '+last.message:''));
}
class Client {
  constructor(url) {
    this.socket=new WebSocket(url);this.seq=0;this.pending=new Map();this.listeners=[];
    this.socket.addEventListener('message',ev=>{
      const m=JSON.parse(ev.data);
      if(m.id) {
        const h=this.pending.get(m.id);
        if(!h) return;
        this.pending.delete(m.id);
        if(m.error) h.reject(Error(m.error.message));else h.resolve(m.result);
      } else for(const f of this.listeners) f(m);
    });
    this.ready=new Promise((resolve,reject)=>{
      this.socket.addEventListener('open',resolve,{once:true});
      this.socket.addEventListener('error',reject,{once:true});
    });
  }
  async send(method,params={},sessionId) {
    await this.ready;
    const id=++this.seq;
    const p=new Promise((resolve,reject)=>this.pending.set(id,{resolve,reject}));
    this.socket.send(JSON.stringify({id,method,params,sessionId}));return p;
  }
}
export async function launch() {
  fs.mkdirSync(qa,{recursive:true});
  const chrome='C:/Program Files/Google/Chrome/Application/chrome.exe';
  const profile=fs.mkdtempSync(path.join(qa,'tmp-chrome-'));
  const err=fs.openSync(path.join(qa,'chrome-log.txt'),'w');
  const child=spawn(chrome,['--headless=new','--no-sandbox','--no-first-run','--disable-search-engine-choice-screen',
    '--no-default-browser-check','--disable-component-update','--disable-background-networking',
    '--disable-extensions','--disable-crashpad-for-testing','--disable-breakpad','--disable-crash-reporter',
    '--disable-backgrounding-occluded-windows','--disable-renderer-backgrounding',
    '--disable-background-timer-throttling','--enable-unsafe-swiftshader',
    '--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:['ignore','ignore',err]});
  const portFile=path.join(profile,'DevToolsActivePort');
  let client;
  try {
    const port=await waitFor(()=>fs.existsSync(portFile)&&fs.readFileSync(portFile,'utf8').split(/\r?\n/)[0], 'headless Chrome',18000);
    const version=await (await fetch('http://127.0.0.1:'+port+'/json/version')).json();
    client=new Client(version.webSocketDebuggerUrl);await client.ready;
  } catch(e) {child.kill();throw e;}
  const close=async()=>{try{await client.send('Browser.close')}catch{};client.socket.close();child.kill();};
  async function page(url,width=1280,height=720,preload='') {
    const context=await client.send('Target.createBrowserContext');
    const target=await client.send('Target.createTarget',{url:'about:blank',browserContextId:context.browserContextId,background:false});
    const session=await client.send('Target.attachToTarget',{targetId:target.targetId,flatten:true});
    const sid=session.sessionId,errors=[],issues=[];
    client.listeners.push(({method,params,sessionId})=>{
      if(sid!==sessionId) return;
      if(method==='Runtime.exceptionThrown') errors.push(params.exceptionDetails?.exception?.description || params.exceptionDetails?.text);
      if(method==='Runtime.consoleAPICalled'&&params.type==='error') errors.push(params.args.map(a=>a.value??a.description).join(' '));
      if(method==='Network.responseReceived' && params.response.status>=400) issues.push([params.response.status,params.response.url]);
    });
    const send=(method,params)=>client.send(method,params,sid);
    await Promise.all(['Page.enable','Runtime.enable','Network.enable'].map(m=>send(m,{})));
    await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
    if(preload) await send('Page.addScriptToEvaluateOnNewDocument',{source:preload});
    const evaluate=async expression=>{
      const r=await send('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true,userGesture:true});
      if(r.exceptionDetails) throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
      return r.result.value;
    };
    await send('Page.navigate',{url});
    await waitFor(()=>evaluate('document.readyState==="complete" && location.href!=="about:blank"'), 'page ready');
    async function screenshot(name) {
      const f=await send('Page.captureScreenshot',{format:'png',fromSurface:true});
      fs.writeFileSync(path.join(qa,name),Buffer.from(f.data,'base64'));
    }
    async function click(x,y) {
      await send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y});
      await send('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',buttons:1,clickCount:1});
      await send('Input.dispatchMouseEvent',{type:'mouseReleased',x,y,button:'left',clickCount:1});
    }
    return {evaluate,send,screenshot,click,errors,issues,bring:()=>send('Page.bringToFront',{})};
  }
  return {page,close};
}
