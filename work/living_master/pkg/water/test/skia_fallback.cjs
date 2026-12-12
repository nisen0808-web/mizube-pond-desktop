const fs = require("fs");
const path = require("path");
const vm = require("vm");
const canvasLib=require(path.join(process.env.USERPROFILE,".cache","codex-runtimes","codex-primary-runtime",
 "dependencies","node","node_modules","@napi-rs","canvas"));
global.window=global;
global.Image=canvasLib.Image;
global.HTMLCanvasElement=canvasLib.Canvas;
global.location={search:"?force2d"};
global.document={createElement(tag){return canvasLib.createCanvas(300,150);},body:{}};
Object.defineProperty(document.body,"innerText",{set(result){
 const report=JSON.parse(result);
 console.log(JSON.stringify(report));
 fs.writeFileSync(path.join(__dirname,"skia-report.json"),JSON.stringify(report,null,2));
 if(report.problem)process.exitCode=1;
}});
vm.runInThisContext(fs.readFileSync(path.join(__dirname,"..","..","water.js"),"utf8"));
const html=fs.readFileSync(path.join(__dirname,"proof.html"),"utf8");
const src=html.split('</script><script>')[1].split('</script>')[0];
vm.runInThisContext(src);
