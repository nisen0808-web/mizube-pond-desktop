"""Build a private file:// browser fixture using the actual approved painting."""
from pathlib import Path
from io import BytesIO
from base64 import b64encode
from PIL import Image
import sys

here=Path(__file__).resolve().parent
root=here.parents[2]
def data(data,mime):
    return "data:"+mime+";base64,"+b64encode(data).decode()
im=Image.open(root/"native.png").convert("RGB")
im.thumbnail((3072,864),Image.Resampling.LANCZOS)
mem=BytesIO(); im.save(mem,"JPEG",quality=92,subsampling=0)
src=data(mem.getvalue(),"image/jpeg")
mask=data((here.parent/"shore.png").read_bytes(),"image/png")
template=r'''<!doctype html><meta charset="utf-8"><body>pending
<script src="../../water.js"></script><script>
const firefox2d=location.search.includes("force2d");
if(firefox2d) {
 const orig=HTMLCanvasElement.prototype.getContext;
 HTMLCanvasElement.prototype.getContext=function(type,...args) {
  return type==="webgl"?null:orig.call(this,type,...args);
 };
}
const get=src=>new Promise((resolve,reject)=>{const i=new Image;i.onload=()=>resolve(i);i.onerror=reject;i.src=src;});
(async()=>{
 const art=await get("PAINT_DATA"), matte=await get("MASK_DATA");
 await PondWater.load(()=>Promise.resolve(matte));
 const c=document.createElement('canvas');c.width=3072;c.height=864;
 const ctx=c.getContext("2d",{willReadFrequently:true});
 const ref=()=>{ctx.setTransform(1,0,0,1,0,0);ctx.drawImage(art,0,0);};
 const snap=()=>ctx.getImageData(0,0,c.width,c.height).data;
 ref();const baseline=snap();
 ctx.clearRect(0,0,c.width,c.height);ctx.drawImage(matte,0,386,3072,478);const mask=snap();
 function getStats(data) {
   let err=0,wcount=0,stillMax=0,moving=0;
   let pos=0,histo=new Array(256).fill(0);
   for(let i=0;i<data.length;i+=4,++pos) {
     const d=Math.max(Math.abs(data[i]-baseline[i]),Math.abs(data[i+1]-baseline[i+1]),Math.abs(data[i+2]-baseline[i+2]));
     if (mask[i+3]===0) stillMax=Math.max(stillMax,d);
     if (mask[i+3]>=220) {err+=d;wcount++;histo[d]++;if(d>=3)moving++;}
   }
   let cum=0,p95=0;for(;p95<255;p95++){cum+=histo[p95];if(cum>=wcount*.95)break;}
   return {mean:err/wcount,movingRatio:moving/wcount,p95,landMax:stillMax};
 }
 const stats={};
 let endpointUnchanged=true;
 for(const t of [0,4.25,9,16,23,31.988,32]){
  ref();const before=t===0||t===32?snap():null;
  PondWater.draw(ctx,t,32); const after=snap();stats[t]=getStats(after);
  if(before){for(let i=0;i<before.length;i++){if(before[i]!==after[i]){endpointUnchanged=false;break;}}}
 }
 // A moving-reflection proxy must survive at its current position; no parked-train reload.
 ref();ctx.fillStyle="#ff00f0";ctx.fillRect(1650,481,58,16);PondWater.draw(ctx,9,32);
 const marker=ctx.getImageData(1675,488,1,1).data;
 const record={backend:PondWater.renderer,endpointUnchanged,stats,marker:Array.from(marker)};
 if (!endpointUnchanged || stats[9].mean<.8 ||
     stats[9].mean>32 || stats[9].landMax>2 || marker[0]<245 || marker[1]>15)
     record.problem="unexpected result";
 document.body.innerText=JSON.stringify(record);
})().catch(e=>document.body.innerText=String(e.stack||e))
</script>'''
(here/"proof.html").write_text(template.replace("PAINT_DATA",src).replace("MASK_DATA",mask),encoding="utf-8")
