import {launch} from './cdp.mjs';
import {truth,pause} from './helpers.mjs';
import {pathToFileURL} from 'node:url';
import path from 'node:path';
const instrument=`window.__wx={starts:[],peak:0};{
 const start=AudioBufferSourceNode.prototype.start;
 AudioBufferSourceNode.prototype.start=function(...args){window.__wx.starts.push({length:this.buffer?.length,loop:this.loop,rate:this.playbackRate.value,when:args[0]||0});return start.apply(this,args)};
 const proto=WebGLRenderingContext.prototype,loc=proto.getUniformLocation,uni=proto.uniform1f,names=new WeakMap;
 proto.getUniformLocation=function(p,n){const l=loc.call(this,p,n);if(l)names.set(l,n);return l};
 proto.uniform1f=function(l,v){if(l&&names.get(l)==='uFlash')window.__wx.peak=Math.max(window.__wx.peak,v);return uni.call(this,l,v);};
}`;
let browser;
try{
 browser=await launch();const page=await browser.page(pathToFileURL(path.resolve('outputs/Willow_Pond_Try.html')).href,1280,360,instrument);
 await truth(page,'window.PondApp?.renderer==="webgl"','pond GL');
 await page.evaluate('document.querySelector("#journal").click();document.querySelector("#tab-climate").click();const e=document.querySelector("#weather");e.value="storm";e.dispatchEvent(new Event("change",{bubbles:true}));document.querySelector("#audio").click()');
 const wx=await truth(page,'window.__wx.peak>.10 && window.__wx.starts.length>=2 && ({...window.__wx,weather:PondApp.world.climate.weather})','storm lightning and actual Web Audio thunder',24000);
 console.log('storm',JSON.stringify(wx),page.errors);
}finally{if(browser)await browser.close();}
