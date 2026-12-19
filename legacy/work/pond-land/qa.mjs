import {launch} from '../interactive-qa/cdp.mjs';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
const root=path.resolve('pond/src');
const html=`<style>*{margin:0}canvas{display:block;width:100vw;height:100vh}</style><canvas></canvas><script src="/habitat.js"></script><script src="/landscape.js"></script><script>
const art=new Image();art.src="/assets/pond.webp";window.promise=art.decode().then(()=>{const c=document.querySelector("canvas");window.scene=PondLandscape.mount(c,art,PondHabitat);window.draw=(sea,w=0,r=0,s=0,sn=0,t=4)=>{scene.draw({climate:{season:sea,wind:w,rain:r,storm:s,snow:sn}},{x:0,y:0,w:innerWidth,h:innerHeight},t,[{x:.54,y:.52,t:2.5}]);return [scene.getRenderer(),c.width,c.height]};})
</script>`;
const server=http.createServer((req,res)=>{if(req.url==='/'){res.setHeader('content-type','text/html');return res.end(html);}
 const file=path.join(root,req.url);if(!fs.existsSync(file)){res.statusCode=404;return res.end();}
 res.setHeader('content-type',file.endsWith('.js')?'text/javascript':'image/webp');res.end(fs.readFileSync(file));});
await new Promise(done=>server.listen(0,'127.0.0.1',done));
const uri='http://127.0.0.1:'+server.address().port, browser=await launch();
try {
  for(const [name,wind,rain,storm,snow,fallback,w,h] of [
  ['spring',.20,0,0,0,false,1280,360],['autumn',.8,0,0,0,false,1280,360],
  ['winter',.8,0,.75,.9,false,1280,360],['summer',.95,.94,1,0,false,1280,360],
  ['winter',.8,0,.9,.9,true,1280,360],['spring',.23,0,0,0,false,7680,2160]]) {
    const preload=fallback?`const x=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(s,...args){return s.includes("webgl")?null:x.call(this,s,...args);};`:'';
    const page=await browser.page(uri,w,h,preload);
    const result=await page.evaluate(`(async()=>{await promise;const v=draw('${name}',${wind},${rain},${storm},${snow});return v})()`);
    const expected=fallback?'canvas2d':'webgl';if(result[0]!==expected)throw new Error('fallback unexpected '+JSON.stringify(result));
    if(result[1]!==w||result[2]!==h)throw Error(JSON.stringify(result));
    if(w<7000){
      const shot=await page.send('Page.captureScreenshot',{format:'jpeg',quality:88,fromSurface:true});
      fs.writeFileSync(path.join('work/pond-land',name+'-'+expected+'.jpg'),Buffer.from(shot.data,'base64'));
    }
    console.log(name,result,page.errors);
    if(page.errors.length)throw new Error(page.errors.join(' '));
    await page.evaluate('scene.destroy()');
  }
} finally {await browser.close();server.close();}
