import {waitFor} from './cdp.mjs';

export const pause = ms => new Promise(resolve => setTimeout(resolve, ms));
export const probe = `(() => {
  const keep = Object.create(null);
  Object.defineProperty(window, '__pondQA', {value:keep});
  for (const [name,method,target] of [
    ['PondLife','create','world'],['PondLandscape','mount','landscape']
  ]) {
    Object.defineProperty(window,name,{
      configurable:true, set(library) {
        const wrapped={...library, [method]:function(...args) {
          const obj=library[method].apply(this,args);keep[target]=obj;
          if(target==='world') keep.habitat=args[0]?.habitat;
          return obj;
        }};
        Object.defineProperty(window,name,{configurable:true,writable:true,value:wrapped});
      }
    });
  }
  keep.external=[];
  new PerformanceObserver(list=>{for(const e of list.getEntries()){
    if(/^https?:/i.test(e.name)&&new URL(e.name).host!==location.host)keep.external.push(e.name);
  }}).observe({entryTypes:['resource']});
})();`;
export async function truth(p,expression,desc,timeout) {
  return waitFor(()=>p.evaluate(expression),desc,timeout);
}
export async function dom(p) {
  return p.evaluate(`Array.from(document.querySelectorAll('button,input,canvas,select,textarea,[role=tab]')).map(e=>({id:e.id,tag:e.tagName,type:e.type,role:e.getAttribute('role'),text:e.innerText?.trim().slice(0,58),title:e.title,data:{...e.dataset},visible:!!e.getClientRects().length,checked:e.checked}));`);
}
export async function screen(p,name) { await p.screenshot(name+'.png'); }
export async function dims(p,width,height) {
  await p.send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
}
export async function click(p,selector) {
  const pt=await p.evaluate(`(() => {const e=document.querySelector(${JSON.stringify(selector)});if(!e)throw Error('Missing '+${JSON.stringify(selector)});const r=e.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2];})()`);
  await p.click(...pt);
}
export async function capture(p) {
  return p.evaluate(`(() => {const w=window.__pondQA.world;return {
    days:w?.days,reported:w?.getStats?.(),controls:w?.getControls?.(),climate:w?.climate,
    render:window.__pondQA.landscape?.getRenderer?.(),dimensions:[innerWidth,innerHeight],
    canvases:[...document.querySelectorAll('canvas')].map(c=>({id:c.id,w:c.width,h:c.height,rect:[c.clientWidth,c.clientHeight]})),
    animals:w?.animals?.slice(0,120).map(a=>({id:a.id,x:a.x,y:a.y,species:a.species,stage:a.stage,size:a.size,age:a.age,sex:a.sex,behavior:a.behavior})),
    microbes:w?.microbes?.slice(0,3),events:w?.events?.slice(0,3),external:window.__pondQA.external
  }})()`);
}
