import {launch} from '../interactive-qa/cdp.mjs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const browser=await launch();
try {
  const page=await browser.page(pathToFileURL(path.resolve('outputs/Willow_Pond_Try.html')).href,1600,450);
  await page.evaluate('PondFauna.ready()');
  const [fish,x,y]=await page.evaluate(`(()=>{const a=PondApp.world.animals.find(a=>a.species==='fish'&&a.y>.25&&a.y<.78&&a.x>.2&&a.x<.83);return [a.id,a.x*1600,a.y*450]})()`);
  await page.click(x,y);
  const detail=await page.evaluate(`({dialog:!document.querySelector('#subject').hidden,title:document.querySelector('#subject-name').textContent,details:document.querySelector('#subject-detail').textContent})`);
  if(!detail.dialog||!detail.details.includes('#'+fish))throw Error(JSON.stringify({fish,detail}));
  console.log(JSON.stringify({selectedFish:fish,detail,errors:page.errors}));
} finally {await browser.close();}
