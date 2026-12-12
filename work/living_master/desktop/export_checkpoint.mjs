import fs from 'node:fs';
import http from 'node:http';
import crypto from 'node:crypto';
import path from 'node:path';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../pond-qa/cdp.mjs';

const base=path.dirname(fileURLToPath(import.meta.url)), root=path.resolve(base,'../pkg');
const output=path.resolve(base,'../../../outputs/Mizube_Autoplay_7680x2160.mp4'), part=output.replace('.mp4','.working.mp4');
const ffmpeg='ffmpeg.exe';
const formats={'.html':'text/html; charset=utf-8','.js':'application/javascript','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp','.css':'text/css','.json':'application/json'};
const stamp=crypto.createHash('sha256');
function addTree(dir){for(const f of fs.readdirSync(dir,{withFileTypes:true}).sort((a,b)=>a.name.localeCompare(b.name))){
  const p=path.join(dir,f.name);if(f.isDirectory())addTree(p);else if(formats[path.extname(p)]){stamp.update(path.relative(root,p));stamp.update(fs.readFileSync(p));}
}}
addTree(root);
const store=path.join(base,'frames-'+stamp.digest('hex').slice(0,14));
fs.mkdirSync(store,{recursive:true});
const name=n=>path.join(store,String(n).padStart(4,'0')+'.jpg');
const good=b=>b.length>2048&&b.readUInt16BE(0)===0xffd8&&b.readUInt16BE(b.length-2)===0xffd9;
function save(n,b){if(!good(b))throw Error('Invalid JPEG '+n);const dest=name(n);fs.writeFileSync(dest+'.tmp',b);fs.renameSync(dest+'.tmp',dest);}
const delay=ms=>new Promise(ok=>setTimeout(ok,ms));
const service=http.createServer(async(req,res)=>{
  try{
    const u=new URL(req.url,'http://localhost');
    if(req.method==='POST'&&u.pathname==='/frame'){
      const n=Number(u.searchParams.get('n'));if(!Number.isInteger(n)||n<0||n>=768)throw Error('Invalid index');
      if(!fs.existsSync(name(n))){const pieces=[];let total=0;for await(const b of req){total+=b.length;if(total>32e6)throw Error('oversize');pieces.push(b);}save(n,Buffer.concat(pieces,total));}
      res.writeHead(204);res.end();return;
    }
    const p=path.resolve(root,decodeURIComponent(u.pathname).slice(1)||'index.html');
    if(req.method!=='GET'||!p.startsWith(root+path.sep)||!fs.existsSync(p)||!fs.statSync(p).isFile()){res.writeHead(404);res.end();return;}
    res.writeHead(200,{'Content-Length':fs.statSync(p).size,'Content-Type':formats[path.extname(p)]||'application/octet-stream'});fs.createReadStream(p).pipe(res);
  }catch(e){try{res.writeHead(500);res.end(e.message);}catch{}}
});
let chrome;
async function openScene(){
  chrome=await launch();
  const p=await chrome.page('http://127.0.0.1:'+service.address().port+'/?capture=1',7680,2160);
  await waitFor(()=>p.evaluate('MizubeScene?.ready===true && document.getElementById("scene").width===7680 && document.getElementById("scene").height===2160'),'native scene',45000);
  return p;
}
async function encode(){
  const args=['-y','-nostdin','-hide_banner','-v','error','-f','image2','-framerate','24','-start_number','0','-i',path.join(store,'%04d.jpg'),'-frames:v','768','-an',
    '-vf','scale=in_range=pc:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709:flags=bicubic,format=yuv420p,setsar=1','-c:v','hevc_nvenc','-preset','p5','-tune','hq','-rc','vbr','-cq','18','-b:v','0','-g','96',
    '-color_range','tv','-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709','-tag:v','hvc1','-movflags','+faststart',part];
  await new Promise((resolve,reject)=>{const p=spawn(ffmpeg,args,{stdio:['ignore','inherit','inherit'],windowsHide:true});p.on('error',reject);p.on('close',c=>c===0?resolve():reject(Error('FFmpeg exit '+c)));});
  fs.renameSync(part,output);
}
try{
  if(fs.existsSync(output))throw Error('Final output already exists.');
  await new Promise(ok=>service.listen(0,'127.0.0.1',ok));
  let frame=0,failed=0;
  while(frame<768){
    if(fs.existsSync(name(frame))){frame++;continue;}
    let page;
    try{
      page=await openScene();
      const end=Math.min(768,frame+96);
      console.log('Capture batch',frame,'to',end-1);
      for(;frame<end;frame++){
        if(fs.existsSync(name(frame)))continue;
        let captured=false;
        for(let retry=0;retry<2&&!captured;retry++){
          try{
            await page.evaluate(`(async()=>{MizubeScene.renderAt(${frame}/24);const c=document.getElementById('scene'), jpg=await new Promise(ok=>c.toBlob(ok,'image/jpeg',.94));if(!jpg)throw Error('Null JPEG');const r=await fetch('/frame?n=${frame}',{method:'POST',body:jpg});if(!r.ok)throw Error(await r.text());return true;})()`);
            captured=fs.existsSync(name(frame));
          }catch(err){if(fs.existsSync(name(frame))){captured=true;break;}await delay(300*(retry+1));}
        }
        if(!captured){
          const url=await page.evaluate(`(()=>{MizubeScene.renderAt(${frame}/24);return document.getElementById('scene').toDataURL('image/jpeg',.94)})()`);
          if(!url.startsWith('data:image/jpeg;base64,'))throw Error('No fallback JPEG');
          save(frame,Buffer.from(url.split(',')[1],'base64'));
        }
        failed=0;
        if((frame+1)%32===0)console.log('Rendered and saved',frame+1,'of 768;',new Date().toISOString());
      }
    }catch(err){if(++failed>=4)throw err; console.error('Interrupted at',frame,err.message,'reopening at same frame');await delay(500*failed);}
    finally{if(chrome){await chrome.close().catch(()=>{});chrome=null;}}
  }
  console.log('All 768 source frames saved; encoding final HEVC stream.');
  await encode();console.log('Complete',fs.statSync(output).size,'bytes');
}finally{service.closeAllConnections();service.close();if(chrome)await chrome.close().catch(()=>{});}
