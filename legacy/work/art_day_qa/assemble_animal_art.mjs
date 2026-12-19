import fs from 'node:fs';
import path from 'node:path';
import {launch} from '../pond-qa/cdp.mjs';
const w='work/art_day_qa',out='outputs/Mizube_Daylight_Artwork_7680x2160.jpg';
if(!fs.existsSync(w+'/prior-animals-8k.jpg'))fs.copyFileSync(out,w+'/prior-animals-8k.jpg');
const browser=await launch();
try{
 const page=await browser.page('data:text/html,<title>Daylight</title>',1440,405);
 const pics=[[w+'/prior-animals-8k.jpg','jpeg'],['art_day/plate-detail.jpg','jpeg'],[w+'/contrast-species.png','png']].map(([f,m])=>'data:image/'+m+';base64,'+fs.readFileSync(f).toString('base64'));
 const result=await page.evaluate('('+ render.toString()+')('+JSON.stringify(pics)+')');
 for(const [key,f] of Object.entries({full:out,preview:w+'/keyframe-preview.jpg',detail:w+'/final-animal-details.jpg'}))fs.writeFileSync(f,Buffer.from(result[key].split(',')[1],'base64'));
}finally{await browser.close();}
async function render(uris){
 const [old,clean,paint]=await Promise.all(uris.map(s=>{const i=new Image();i.src=s;return i.decode().then(()=>i)}));
 const can=(w,h)=>{const c=document.createElement('canvas');c.width=w;c.height=h;return c};
 const c=can(7680,2160),g=c.getContext('2d',{alpha:false}),sx=c.width/2172,sy=c.height/611;
 g.drawImage(old,0,0);g.imageSmoothingEnabled=true;g.imageSmoothingQuality='high';
 // All masks below refer to the source landscape or the corresponding native painting panel.
 function layer(image,box,drawImage,contour,blur){
  const [x,y,w,h]=box,ly=can(Math.ceil(w*sx),Math.ceil(h*sy)),brush=ly.getContext('2d');
  brush.setTransform(sx,0,0,sy,-x*sx,-y*sy);brush.imageSmoothingQuality='high';drawImage(brush,image);
  const mask=can(ly.width,ly.height),pen=mask.getContext('2d');pen.setTransform(sx,0,0,sy,-x*sx,-y*sy);pen.filter='blur('+blur*sx+'px)';
  pen.fillStyle='white';pen.beginPath();for(let k=0;k<contour.length;k++){const a=contour[k];if(k===0)pen.moveTo(...a);else pen.lineTo(...a)}pen.closePath();pen.fill();
  brush.setTransform(1,0,0,1,0,0);brush.globalCompositeOperation='destination-in';brush.drawImage(mask,0,0);
  g.drawImage(ly,Math.round(x*sx),Math.round(y*sy));
 }
 const background=(ctx,im)=>ctx.drawImage(im,0,0,2172,611);
 layer(clean,[410,16,113,86],background,[[429,76],[425,46],[444,31],[463,30],[482,37],[489,43],[507,52],[506,78],[486,86],[435,86]],2.8);
 layer(clean,[383,459,137,101],background,[[394,541],[392,510],[413,485],[441,481],[445,469],[466,475],[501,490],[509,502],[504,525],[475,542],[428,547]],3.2);
 function painted({anchor,at,scale,box,vertices,feather}){
  const loc=([x,y])=>[at[0]+(x-anchor[0])*scale,at[1]+(y-anchor[1])*scale];
  layer(paint,box,(ctx,im)=>{ctx.translate(...at);ctx.scale(scale,scale);ctx.translate(-anchor[0],-anchor[1]);ctx.drawImage(im,0,0)},vertices.map(loc),feather);
 }
 painted({anchor:[493,445],at:[463,75],scale:.139,box:[407,13,100,82],feather:.53,
 vertices:[[191,128],[212,99],[244,77],[298,49],[317,43],[377,53],[409,68],[437,97],[454,140],[462,180],[449,224],[440,247],[417,273],[393,299],[376,339],[377,357],[391,343],[400,322],[419,300],[455,280],[485,269],[518,270],[548,267],[573,248],[584,226],[589,210],[605,200],[621,224],[631,208],[641,204],[650,224],[650,247],[667,264],[675,293],[685,316],[674,331],[670,338],[682,346],[671,367],[639,377],[612,378],[572,396],[544,393],[520,384],[508,398],[528,412],[551,413],[566,433],[535,444],[516,441],[509,455],[485,462],[460,454],[436,447],[398,446],[373,442],[345,438],[302,424],[273,403],[251,377],[238,343],[235,315],[239,290],[235,271],[254,244],[279,223],[294,202],[308,180],[308,157],[285,150],[258,148],[227,155],[199,153],[196,140]]});
 painted({anchor:[1561,511],at:[450,530],scale:.142,box:[399,457,111,94],feather:.67,
 vertices:[[1273,453],[1282,423],[1280,398],[1294,389],[1306,403],[1319,397],[1312,363],[1321,331],[1341,295],[1384,267],[1420,246],[1481,228],[1536,221],[1576,224],[1617,238],[1653,261],[1677,280],[1630,243],[1597,219],[1592,207],[1604,198],[1628,204],[1651,214],[1707,249],[1746,287],[1762,303],[1747,247],[1733,197],[1728,143],[1733,108],[1742,91],[1751,88],[1763,98],[1780,123],[1794,162],[1808,222],[1816,298],[1820,321],[1845,347],[1864,379],[1878,409],[1889,449],[1883,477],[1858,489],[1833,498],[1789,499],[1763,486],[1725,491],[1685,504],[1654,526],[1580,538],[1508,537],[1451,526],[1404,523],[1365,512],[1335,492],[1307,483],[1288,471]]});
 const p=can(1920,540);p.getContext('2d').drawImage(c,0,0,p.width,p.height);
 const d=can(970,300),dg=d.getContext('2d');dg.drawImage(c,376*sx,16*sy,174*sx,110*sy,0,0,485,300);dg.drawImage(c,365*sx,456*sy,179*sx,111*sy,485,0,485,300);
 return {full:c.toDataURL('image/jpeg',.98),preview:p.toDataURL('image/jpeg',.93),detail:d.toDataURL('image/jpeg',.97)};
}
