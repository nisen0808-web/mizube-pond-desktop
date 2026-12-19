import {launch} from './pond-qa/cdp.mjs';
import fs from 'node:fs';import assert from 'node:assert/strict';
let b;for(let i=0;i<3&&!b;i++){try{b=await launch()}catch(e){if(i===2)throw e}}
try{
 const pg=await b.page('data:text/html,<style>body{background:%23a3b581}</style>',1080,600);
 for (const n of ['paint','background','lens'])await pg.evaluate(fs.readFileSync('animated_pond/'+n+'.js','utf8'));
 const test=await pg.evaluate(`(async()=>{const out={domBefore:!!document.querySelector('#pond-sample')};PondLens.open(900,280);
 const count=()=>PondLens.save().patches.map(a=>[a.key,a.cells.length,a.births]);out.initial=count();out.dialog=document.querySelector('dialog').open;out.canvas=document.querySelector('canvas').width;
 PondLens.step(14,50);out.growth=count();const s=PondLens.save();PondLens.close();PondLens.load(s);PondLens.open(900,280);out.restored=count();
 PondLens.open(220,240);out.second=count();PondLens.close();out.closed=!document.querySelector('dialog').open;return out;})()`);
 console.log('lens',JSON.stringify(test));assert.equal(test.domBefore,false);assert.equal(test.dialog,true);
 assert.ok(test.growth[0][2]>0);assert.deepEqual(test.growth,test.restored);assert.equal(test.second.length,2);assert.equal(test.closed,true);
 await pg.evaluate(`PondLens.open(900,280)`);await new Promise(r=>setTimeout(r,300));await pg.screenshot('lens-browser.png');
 const result=await pg.evaluate(`(async()=>{PondLens.close();const img=new Image();img.src=POND_PLATE;await img.decode();const p=PondPaint.create(img,{water:(x,y)=>x>380&&y>190&&y<430});const board=document.createElement('canvas');board.width=760;board.height=856;const g=board.getContext('2d');for(const [i,s] of ['spring','summer','autumn','winter'].entries())g.drawImage(p.get(s),0,214*i,760,214);return board.toDataURL('image/jpeg',.88);})()`);
 fs.writeFileSync('work/jp-seasons-visual.jpg',Buffer.from(result.split(',')[1],'base64'));
 console.log('browser',JSON.stringify(pg.errors),JSON.stringify(pg.issues));
}finally {await b.close()}
