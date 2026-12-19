(async()=>{
  const schedule=[
    ['local-blue','海蓝电车','向右',4,16,'#206880'],
    ['local-red','朱红电车','向左',4,16,'#9e4f39'],
    ['express-blue','蓝白新干线','向右',6,6,'#264699'],
    ['express-red','绯红新干线','向左',6,6,'#a32939']
  ];
  const cycle=300,step=75,hz=240,W=7680,H=4320;
  const canvas=document.createElement('canvas');canvas.width=W;canvas.height=H;
  const g=canvas.getContext('2d',{alpha:false});
  const face='"Microsoft YaHei","Noto Sans CJK SC",sans-serif';
  const numerals='"Bahnschrift","Consolas","Microsoft YaHei",sans-serif';
  const ink='#213c3b',muted='#4e6560',paper='#f6f4ea';
  function rect(x,y,w,h,color){g.fillStyle=color;g.fillRect(x,y,w,h);}
  function write(str,x,y,size,color=ink,weight=500,family=face){
    g.font=weight+' '+size+'px '+family;g.fillStyle=color;g.fillText(str,x,y);
  }
  function arrow(x,y,left,color){
    const s=left?-1:1;g.save();g.translate(x,y);g.scale(s,1);g.lineCap='round';g.lineJoin='round';g.lineWidth=11;g.strokeStyle=color;
    g.beginPath();g.moveTo(-76,0);g.lineTo(63,0);g.moveTo(22,-34);g.lineTo(65,0);g.lineTo(22,34);g.stroke();g.restore();
  }
  function clock(sec){return String(Math.floor(sec/60)).padStart(2,'0')+':'+String(sec%60).padStart(2,'0');}
  function metric(x,label,val){write(label,x,135,58,'#c3d7cd',500);write(val,x,293,113,'#fffced',650);}
  rect(0,0,W,H,paper);
  rect(0,0,W,416,'#193c3b');
  rect(94,107,16,197,'#d6ad66');
  write('池畔列车时刻表',165,262,168,'#fffced',700);
  metric(3510,'循环时长','5 分钟');
  metric(4835,'列车入画间隔','75 秒');
  metric(6200,'拟用动画帧率','240 帧/秒');
  const artLeft=1370,artW=6210,artH=874,topY=509,stride=945,sideX=109;
  const srcX=440,srcW=6900,srcY=407,srcH=srcW*artH/artW;
  const proofs=[];
  for(let i=0;i<schedule.length;i++){
    const [id,title,direction,cars,travel,color]=schedule[i],y=topY+i*stride,head=step*i;
    const img=new Image();img.src='/'+id;await img.decode();
    if(img.width!==7680||img.height!==2160)throw Error('Unexpected geometry '+id);
    // All four crops share the same camera, track baseline and ground scale.
    g.imageSmoothingQuality='high';g.drawImage(img,srcX,srcY,srcW,srcH,artLeft,y,artW,artH);
    rect(sideX,y+11,76,13,color);
    write(clock(head),sideX,y+202,168,ink,600,numerals);
    write(title,sideX,y+358,114,color,700);
    write(cars+' 节',sideX,y+477,76,muted,500);
    rect(sideX+214,y+414,4,70,'#aebbb0');
    write(direction,sideX+274,y+477,76,ink,550);
    arrow(sideX+545,y+449,direction==='向左',color);
    write('通过 '+travel+' 秒',sideX,y+651,79,ink,600);
    write('随后空轨 '+(step-travel)+' 秒',sideX,y+767,72,muted);
    const barW=1010;rect(sideX,y+839,barW,17,'#d3dccc');rect(sideX,y+839,Math.round(barW*travel/step),17,color);
    if(i<schedule.length-1)rect(98,y+artH+34,7482,3,'#c3cfc4');
    proofs.push({id,arrives:head,leaves:head+travel,empty:step-travel,frames:travel*hz});
  }
  if(proofs.some((p,i)=>p.leaves+p.empty!==(i+1)*step)||proofs.at(-1).leaves+proofs.at(-1).empty!==cycle)throw Error('Cycle mismatch');
  const send=async(c,url,mime,quality)=>{const blob=await new Promise(ok=>c.toBlob(ok,mime,quality));const r=await fetch(url,{method:'POST',body:blob});if(!r.ok)throw Error(await r.text());};
  if(!window.layoutCheck)await send(canvas,'/final','image/png');
  const thumb=document.createElement('canvas');thumb.width=1536;thumb.height=864;
  const t=thumb.getContext('2d',{alpha:false});t.imageSmoothingQuality='high';t.drawImage(canvas,0,0,thumb.width,thumb.height);
  await send(thumb,'/preview','image/jpeg',.94);
  return {canvas:[W,H],cycle,hz,proofs};
})()
