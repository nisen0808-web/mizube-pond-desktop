import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {launch} from '../../../../pond-qa/cdp.mjs';
const here=path.dirname(fileURLToPath(import.meta.url));
const out=path.resolve(here,'../../new/mammals/squirrel');
const manifest=JSON.parse(fs.readFileSync(path.join(here,'meta.json'),'utf8'));
manifest.branch=JSON.parse(fs.readFileSync(path.join(here,'clear.json'),'utf8'));
const code=fs.readFileSync(path.join(here,'runtime-source.js'),'utf8').replace('/* ARTWORK */ null',JSON.stringify(manifest));
fs.writeFileSync(path.join(out,'runtime.js'),code);
const browser=await launch();
try{
 const preview=await browser.page('data:text/html,<title>Original squirrel motion proof</title>',960,440);
 await preview.evaluate(code);
 const images={};for(const n of ['branch.webp',...manifest.pages])images['mammals/squirrel/'+n]='data:image/webp;base64,'+fs.readFileSync(path.join(out,n)).toString('base64');
 const input='data:image/png;base64,'+fs.readFileSync(path.join(here,'zone.png')).toString('base64');
 const res=await preview.evaluate('('+render.toString()+')('+JSON.stringify(images)+','+JSON.stringify(input)+')');
 fs.writeFileSync(path.join(here,'motion-proof.json'),JSON.stringify(res.stats,null,2));
 fs.writeFileSync(path.join(here,'motion-contact.jpg'),Buffer.from(res.picture.split(',')[1],'base64'));
 if(res.stats.endpointDifferences||res.stats.frames[2].changed<10000)throw Error('motion verification failed');
 console.log(res.stats);
}finally{await browser.close();}
async function render(assets,source){
 async function decode(uri){let i=new Image();i.src=uri;await i.decode();return i;}
 const backdrop=await decode(source);await PondTreeSquirrel.load(key=>decode(assets[key]));
 const c=document.createElement('canvas');c.width=1360;c.height=540;const g=c.getContext('2d',{willReadFrequently:true});
 const sh=document.createElement('canvas');sh.width=1360;sh.height=810;const k=sh.getContext('2d');
 const times=[0,1.69,3.83,5.79,7.61,13.87];let initial;
 function draw(t){g.clearRect(0,0,c.width,c.height);g.drawImage(backdrop,387,110,1360,540,0,0,1360,540);g.save();g.translate(-2887,-110);PondTreeSquirrel.draw(g,t,32);g.restore();return g.getImageData(0,0,1360,540).data;}
 const stats={frames:[],endpointDifferences:0};
 for(let i=0;i<times.length;i++){const time=times[i],frame=draw(time);if(!initial)initial=frame;let changed=0;
  for(let j=0;j<frame.length;j+=4)if(Math.abs(frame[j]-initial[j])+Math.abs(frame[j+1]-initial[j+1])+Math.abs(frame[j+2]-initial[j+2])>18)changed++;
  stats.frames.push({time,changed});k.drawImage(c,(i%2)*680,Math.floor(i/2)*270,680,270);}
 const end=draw(32);for(let j=0;j<end.length;j++)if(end[j]!==initial[j])stats.endpointDifferences++;
 return {stats,picture:sh.toDataURL('image/jpeg',.95)};
}
