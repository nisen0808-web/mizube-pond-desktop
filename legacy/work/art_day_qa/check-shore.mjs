import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
import {launch,waitFor} from '../pond-qa/cdp.mjs';

const labels=['rabbit','rabbit-hop','squirrel','squirrel-run'];
const expected=[[665,624],[1016,606],[956,676],[1122,633]];
const browser=await launch();
try{
 for(const file of process.argv.slice(2)){
  const page=await browser.page(pathToFileURL(path.resolve(file)).href,1920,540);
  await waitFor(()=>page.evaluate('window.PondScene?.ready'),'ready');
  const audit=await page.evaluate(`(async()=>{
   const results=[];
   for(const label of ${JSON.stringify(labels)}){
    const im=new Image();im.src=window.PondSpriteURLs?.[label]||'sprites/'+label+'.png';
    await im.decode();results.push([im.naturalWidth,im.naturalHeight]);
   }
   PondScene.freezeForCapture();PondScene.captureStep(1.1);
   const state=PondScene.state;
   return {results,remote:performance.getEntriesByType('resource').map(r=>r.name).filter(n=>/^https?:/i.test(n)),rabbits:state.shore.rabbits,squirrels:state.shore.squirrels};
  })()`);
  assert.deepEqual(audit.results,expected);
  assert.deepEqual(audit.remote,[]);
  assert.deepEqual(page.errors,[]);assert.deepEqual(page.issues,[]);
  assert.ok(audit.rabbits>0&&audit.squirrels>0);
  console.log(JSON.stringify({file,...audit,errors:page.errors,issues:page.issues}));
 }
}finally{await browser.close();}
