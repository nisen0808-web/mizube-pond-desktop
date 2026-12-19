import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import crypto from 'node:crypto';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {launch,waitFor} from '../../../pond-qa/cdp.mjs';

const here=path.dirname(fileURLToPath(import.meta.url)), stageProbe=process.argv.includes('--stage-probe'),test=stageProbe||process.argv.includes('--test');
if(!test&&!process.argv.includes('--locked'))throw Error('Waiting for locked art and scene timing.');
const root=path.resolve(here,test&&!stageProbe?'../../release-test':'../stage'), outputs=path.resolve(here,'../../../../outputs');
const W=7680,H=2160, frameBytes=W*H*3/2, frameCount=stageProbe?2:test?240:3840, span=stageProbe?2:test?120:480;
const ffmpeg='ffmpeg.exe';
const probe='./ffprobe.exe';
const gpu=fs.readFileSync(path.join(here,'capture-nv12.js'),'utf8');
const mime={'.js':'application/javascript','.html':'text/html','.json':'application/json','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp','.gif':'image/gif','.css':'text/css'};
if(!fs.existsSync(path.join(root,'index.html')))throw Error('Missing website entry '+root);
const hash=crypto.createHash('sha256').update(gpu).update(fs.readFileSync(fileURLToPath(import.meta.url)));
const frozen=new Map();
function fingerprint(dir){for(const d of fs.readdirSync(dir,{withFileTypes:true}).sort((a,b)=>a.name.localeCompare(b.name))){
  const f=path.join(dir,d.name);
  if(d.isDirectory()){if(d.name!=='host')fingerprint(f);}else if(mime[path.extname(f)]){const bytes=fs.readFileSync(f);frozen.set(f,bytes);hash.update(path.relative(root,f));hash.update(bytes);}
}}
fingerprint(root);
const stamp=hash.digest('hex').slice(0,18), cache=path.join(here,(stageProbe?'stage-probe-':test?'test-':'segments-')+stamp);
fs.mkdirSync(cache,{recursive:true});fs.mkdirSync(outputs,{recursive:true});
const segCount=Math.ceil(frameCount/span),identifier=i=>String(i).padStart(3,'0');
const filename=(n,rate)=>path.join(cache,'s'+identifier(n)+'-'+rate+'.mp4');
const destination=rate=>test?path.join(cache,'proof-'+rate+'.mp4'):path.join(outputs,'Mizube_Living_7680x2160_'+rate+'fps.mp4');
const sleep=ms=>new Promise(ok=>setTimeout(ok,ms));
let browser,active=null;
const server=http.createServer(async(req,res)=>{
  try{
    const u=new URL(req.url,'http://localhost');
    if(req.method==='POST'&&u.pathname==='/capture'){
      const lane=active, n=Number(u.searchParams.get('n'));
      if(!lane||lane.expected!==n||lane.busy||lane.failure)throw Error('Unexpected frame '+n);
      lane.busy=true;
      try{
        const segments=[];let len=0;
        for await(const b of req){len+=b.length;if(len>frameBytes*1.25)throw Error('Image packet too large');segments.push(b);}
        const data=Buffer.concat(segments,len), runs=data.readUInt32LE(0);
        if(runs===0xffffffff){if(len!==frameBytes+4)throw Error('Wrong keyframe length');data.copy(lane.frame,0,4);}
        else{
          let offset=4+8*runs;
          if(offset>len)throw Error('Truncated run list');
          for(let i=0;i<runs;i++){
            const pos=data.readUInt32LE(4+8*i),sz=data.readUInt32LE(8+8*i);
            if(pos+sz>frameBytes||offset+sz>len)throw Error('Invalid changed region');
            data.copy(lane.frame,pos,offset,offset+sz);offset+=sz;
          }
          if(offset!==len)throw Error('Invalid packet tail');
        }
        const put=e=>new Promise((ok,bad)=>e.p.stdin.write(lane.frame,err=>err?bad(err):ok()));
        const jobs=[put(lane.full)];if(!(n%2))jobs.push(put(lane.half));
        await Promise.all(jobs);
        lane.expected++;lane.bytes+=len;
        if(n%120===119)console.log(new Date().toISOString(),'Frames',n+1,'/',frameCount,'captured and sent to both timelines.');
        res.writeHead(204);res.end();
      }catch(e){lane.failure=e;throw e;}finally{lane.busy=false;}
      return;
    }
    const f=path.resolve(root,decodeURIComponent(u.pathname).slice(1)||'index.html');
    if(req.method!=='GET'||!f.startsWith(root+path.sep)||!frozen.has(f)){res.writeHead(404);res.end();return;}
    const data=frozen.get(f);res.writeHead(200,{'Content-Type':mime[path.extname(f)]||'application/octet-stream','Content-Length':data.length});res.end(data);
  }catch(e){try{res.writeHead(500);res.end(e.message);}catch{}}
});
function processDone(proc){
  let log='';proc.stderr.on('data',v=>log=(log+v.toString()).slice(-8000));
  const done=new Promise((ok,bad)=>{proc.on('error',bad);proc.on('close',code=>code===0?ok():bad(Error('media process exit '+code+' '+log)));});
  done.catch(()=>{});return done;
}
function encoder(rate,out){
  const high=rate===120;
  const args=['-y','-nostdin','-v','error','-f','rawvideo','-pix_fmt','nv12','-s',W+'x'+H,'-framerate',String(rate),
    '-color_range','tv','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-i','pipe:0','-an','-c:v','hevc_nvenc',
    '-preset','p5','-tune','hq','-profile:v','main','-rc','vbr','-b:v',high?'44M':'30M','-maxrate',high?'56M':'42M','-bufsize',high?'39M':'30M',
    '-bf','3','-g',String(2*rate),'-pix_fmt','yuv420p','-tag:v','hvc1','-color_range','tv','-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709',
    '-bsf:v','hevc_metadata=colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1:video_full_range_flag=0','-video_track_timescale','15360',out];
  const p=spawn(ffmpeg,args,{windowsHide:true,stdio:['pipe','ignore','pipe']});
  p.stdin.on('error',()=>{});return {p,done:processDone(p)};
}
async function inspect(file,rate,count){
  const p=spawn(probe,['-v','error','-show_entries','stream=codec_name,codec_tag_string,width,height,pix_fmt,avg_frame_rate,nb_frames,duration','-of','json',file],{stdio:['ignore','pipe','pipe'],windowsHide:true});
  let out='';p.stdout.on('data',b=>out+=b);await processDone(p);
  const streams=JSON.parse(out).streams,s=streams[0];
  if(streams.length!==1||s.width!==W||s.height!==H||s.codec_name!=='hevc'||s.codec_tag_string!=='hvc1'||s.pix_fmt!=='yuv420p'||s.avg_frame_rate!==rate+'/1'||Number(s.nb_frames)!==count||Math.abs(Number(s.duration)-count/rate)>0.00001)throw Error('Invalid media '+file+' '+out);
}
async function hasSegment(id,length){
  const proof=path.join(cache,'s'+identifier(id)+'.ready');
  if(!fs.existsSync(proof))return false;
  try{
    const r=JSON.parse(fs.readFileSync(proof,'utf8'));
    if(r.stamp!==stamp||r.length!==length)return false;
    for(const rate of [120,60]){const f=filename(id,rate);if(fs.statSync(f).size!==r[rate])return false;await inspect(f,rate,length*rate/120);}
    return true;
  }catch{return false;}
}
async function segment(id,first,last){
  const a=filename(id,120), b=filename(id,60), aTemp=a.replace('.mp4','.working.mp4'), bTemp=b.replace('.mp4','.working.mp4');
  const full=encoder(120,aTemp),half=encoder(60,bTemp);
  active={expected:first,busy:false,failure:null,frame:Buffer.allocUnsafe(frameBytes),full,half,bytes:0};
  try{
    browser=await launch();
    const page=await browser.page('http://127.0.0.1:'+server.address().port+'/?capture=1',W,H);
    await page.send('Network.disable');
    await waitFor(()=>page.evaluate("window.MizubeScene?.ready===true && document.getElementById('scene').width===7680 && document.getElementById('scene').height===2160"),'scene ready',65000);
    await page.evaluate(gpu);
    console.log('Segment',id+1,'/',segCount,'GPU',await page.evaluate("window.capture=initNativeCapture(document.getElementById('scene'));capture.renderer"));
    for(let start=first;start<last;start+=24){
      const end=Math.min(last,start+24);
      await page.evaluate(`(async()=>{
        let pending=Promise.resolve();
        for(let n=${start};n<${end};n++){
          await window.MizubeScene.renderAt(${stageProbe?'15.8+':''}n/120);
          const {data}=window.capture.packet();
          await pending;
          pending=fetch('/capture?n='+n,{method:'POST',body:data}).then(async r=>{if(!r.ok)throw Error(await r.text());});
        }
        await pending;return true;
      })()`);
      if(active.failure)throw active.failure;
      if(active.expected!==end)throw Error('Source timeline mismatch');
    }
    if(page.errors.length)throw Error('Scene errors '+page.errors.join('; '));
    full.p.stdin.end();half.p.stdin.end();await Promise.all([full.done,half.done]);
    await Promise.all([inspect(aTemp,120,last-first),inspect(bTemp,60,(last-first)/2)]);
    fs.renameSync(aTemp,a);fs.renameSync(bTemp,b);
    const record={stamp,length:last-first,120:fs.statSync(a).size,60:fs.statSync(b).size,transferred:active.bytes};
    const proof=path.join(cache,'s'+identifier(id)+'.ready');fs.writeFileSync(proof+'.tmp',JSON.stringify(record));fs.renameSync(proof+'.tmp',proof);
  }finally{
    active=null;
    for(const enc of [full,half]){if(enc.p.exitCode===null)enc.p.kill();}
    if(browser){await browser.close().catch(()=>{});browser=null;}
  }
}
async function finish(rate){
  const list=path.join(cache,'timeline-'+rate+'.txt'),tmp=path.join(cache,'merged-'+rate+'.mp4');
  fs.writeFileSync(list,Array.from({length:segCount},(_,i)=>"file '"+path.basename(filename(i,rate))+"'").join('\n')+'\n');
  const p=spawn(ffmpeg,['-y','-nostdin','-v','error','-f','concat','-safe','1','-i',list,'-map','0:v:0','-c:v','copy','-tag:v','hvc1','-video_track_timescale','15360','-movflags','+faststart',tmp],{stdio:['ignore','ignore','pipe'],windowsHide:true});
  await processDone(p);await inspect(tmp,rate,frameCount*rate/120);
  fs.renameSync(tmp,destination(rate));console.log('Final',destination(rate),fs.statSync(destination(rate)).size);
}
try{
  await new Promise(ok=>server.listen(0,'127.0.0.1',ok));
  for(let i=0;i<segCount;i++){
    const first=i*span, last=Math.min(frameCount,first+span);
    if(await hasSegment(i,last-first)){console.log('Restored verified checkpoint',i+1);continue;}
    for(let attempt=0;;attempt++){try{await segment(i,first,last);break;}catch(e){console.error(e.message);if(attempt>=2)throw e;await sleep(800);}}
  }
  await Promise.all([finish(120),finish(60)]);
}finally{if(browser)await browser.close().catch(()=>{});server.closeAllConnections();server.close();}
