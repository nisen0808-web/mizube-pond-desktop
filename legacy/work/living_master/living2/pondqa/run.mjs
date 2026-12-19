import fs from "node:fs"; import path from "node:path";import {fileURLToPath,pathToFileURL} from "node:url";
import {launch,waitFor} from "../../../pond-qa/cdp.mjs";
const qa=path.dirname(fileURLToPath(import.meta.url));
const target=pathToFileURL(path.join(qa,"proof.html")).href;
const browser=await launch();
try{
 for(const renderer of ["gpu","2d"]){
  const page=await browser.page(target+(renderer==="2d"?"?2d":""),960,270);
  await waitFor(()=>page.evaluate("window.ready || window.failed"),"pond QA",60000);
  console.log(renderer,await page.evaluate("PondFlow.renderer || window.failed"),page.errors);
  const stamped=new Set([0,1,2,4,8,31.99,32]);
  for(const t of stamped){const data=await page.evaluate("render(960,"+t+");jpeg()"); fs.writeFileSync(path.join(qa,renderer+"-960-"+t+".jpg"),Buffer.from(data,"base64"));}
  for(const t of [0,2]){const data=await page.evaluate("render(3840,"+t+");jpeg([1650,560,800,360])");fs.writeFileSync(path.join(qa,renderer+"-device-crop-"+t+".png"),Buffer.from(data,"base64"));}
  if(renderer==="gpu"){
   const out=path.join(qa,"frames");fs.mkdirSync(out,{recursive:true});
   for(let i=0;i<=42;i++){
    const data=await page.evaluate("render(960,"+i/14+");jpeg()");
    fs.writeFileSync(path.join(out,"f"+String(i).padStart(3,"0")+".jpg"),Buffer.from(data,"base64"));
   }
  }
 }
}finally{await browser.close();}
