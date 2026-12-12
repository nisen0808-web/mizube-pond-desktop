import http from 'node:http';
import {launch} from '../../../pond-qa/cdp.mjs';
const s=http.createServer((q,r)=>{r.setHeader('Content-Type','text/html');r.end('<!DOCTYPE html><canvas id="c" width="7680" height="2160"></canvas>')});
let browser;
try {
 await new Promise(ok=>s.listen(0,'127.0.0.1',ok));browser=await launch();
 const p=await browser.page('http://127.0.0.1:'+s.address().port+'/',7680,2160);
 await p.send('Network.disable');
 for(const codec of ['hvc1.1.6.L183.B0','hev1.1.6.L183.B0','av01.0.20M.08','vp09.00.61.08']){
   const result=await p.evaluate(`(async()=>{
     const c=document.getElementById('c'),ctx=c.getContext('2d');
     const config={codec:${JSON.stringify(codec)},width:7680,height:2160,framerate:120,bitrate:54000000,latencyMode:'realtime',hardwareAcceleration:'prefer-hardware'};
     if(config.codec.startsWith('h'))config.hevc={format:'annexb'};
     let support;
     try{support=await VideoEncoder.isConfigSupported(config)}catch(e){return {error:e.message}}
     if(!support.supported)return {supported:false};
     let chunks=0,bytes=0,err;
     try {
       const t=performance.now(),enc=new VideoEncoder({output(c){chunks++;bytes+=c.byteLength},error(e){err=e.message}});
       enc.configure(config);
       for(let i=0;i<12;i++){
         ctx.fillStyle='#346843';ctx.fillRect(0,0,c.width,c.height);ctx.fillStyle='#e3ab78';ctx.fillRect(2600+i*11,445,1500,440);
         const frame=new VideoFrame(c,{timestamp:Math.round(i*1e6/120),duration:Math.round(1e6/120)});
         enc.encode(frame,{keyFrame:i===0});frame.close();
       }
       await enc.flush();enc.close();return {supported:true,chunks,bytes,ms:Math.round(performance.now()-t),err};
     }catch(e){return {supported:true,error:e.message,cause:err}}
   })()`);
   console.log(codec,JSON.stringify(result));
 }
}finally{if(browser)await browser.close();s.closeAllConnections();s.close();}
