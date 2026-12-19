/* Live dark-field view of nearby individuals in the simulated pond. */
(() => {
  'use strict';
  const taxa={
    algae:{name:'微藻',ink:'#aad17e',reproduction:'细胞分裂',r:.094},
    paramecium:{name:'草履虫',ink:'#99cfc9',reproduction:'横向分裂',r:.108},
    rotifer:{name:'轮虫',ink:'#dfb477',reproduction:'产卵繁殖',r:.122}
  };
  const TAU=Math.PI*2,aspect=32/9;
  const dist=(a,x,y)=>Math.hypot((a.x-x)*aspect,a.y-y);
  const cap=(n,lo,hi)=>Math.max(lo,Math.min(n,hi));
  function stream(seed){
    return ()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
  }
  const rand=stream(79088);
  const grains=Array.from({length:138},()=>{const a=TAU*rand(),r=Math.sqrt(rand());return {x:r*Math.cos(a),y:r*Math.sin(a),seed:rand(),n:rand()};});
  function create(getWorld){
    const byId=id=>document.getElementById(id);
    const section=byId('microscope'),canvas=byId('micro-canvas'),ctx=canvas.getContext('2d');
    const legend=byId('micro-legend'),summary=byId('micro-summary'),detail=byId('micro-detail'),dismiss=byId('close-micro');
    let opened=false,selected=null,foundBefore=false,focusReturn=null;
    let sample={x:.5,y:.5,r:.38}, hits=[],lastT=0;
    const counters={},nums={};
    canvas.tabIndex=0;
    canvas.setAttribute('aria-label','水样中的微生物，可以点击个体或使用左右方向键查看生命记录');
    legend.replaceChildren();
    for(const [key,info] of Object.entries(taxa)){
      const item=document.createElement('span');item.className='micro-taxon';
      const pigment=document.createElement('i');pigment.style.background=info.ink;
      const n=document.createElement('b');n.textContent='0';
      item.append(pigment,document.createTextNode(info.name+' '),n);legend.append(item);counters[key]=n;nums[key]=-1;
    }
    function open(x,y){
      const world=getWorld();if(!world||!Number.isFinite(x)||!Number.isFinite(y))return;
      const distances=world.microbes.filter(a=>taxa[a.species]).map(a=>dist(a,x,y)).sort((a,b)=>a-b);
      // Keep the sample local; a sparse patch may genuinely contain few organisms.
      const r=distances.length?cap(distances[Math.min(8,distances.length-1)]*1.15,.19,.56):.32;
      sample={x,y,r};selected=null;foundBefore=false;hits=[];focusReturn=document.activeElement;
      section.hidden=false;opened=true;draw(lastT);dismiss.focus({preventScroll:true});
    }
    function close(){
      if(!opened)return;
      section.hidden=true;opened=false;hits=[];selected=null;
      if(focusReturn?.isConnected)focusReturn.focus?.({preventScroll:true});
      focusReturn=null;
    }
    function glass(w,h,r,t){
      const cx=w*.5,cy=h*.5;
      ctx.fillStyle='#0b1917';ctx.fillRect(0,0,w,h);
      const halo=ctx.createRadialGradient(cx,cy,r*.82,cx,cy,r*1.12);
      halo.addColorStop(0,'#213730');halo.addColorStop(.66,'#283b32');halo.addColorStop(.77,'#152520');halo.addColorStop(1,'#0b1917');
      ctx.fillStyle=halo;ctx.fillRect(0,0,w,h);
      ctx.beginPath();ctx.arc(cx,cy,r,0,TAU);ctx.save();ctx.clip();
      const oil=ctx.createRadialGradient(cx-r*.21,cy-r*.25,0,cx+r*.05,cy+r*.06,r*1.24);
      oil.addColorStop(0,'#324f43');oil.addColorStop(.3,'#2a463c');oil.addColorStop(.65,'#19392f');oil.addColorStop(.86,'#142d28');oil.addColorStop(1,'#10241e');
      ctx.fillStyle=oil;ctx.fillRect(cx-r,cy-r,2*r,2*r);
      for(const g of grains){
        const x=cx+(g.x+.013*Math.sin(t*.083+g.seed*31))*r,y=cy+(g.y+.010*Math.cos(t*.09+g.n*31))*r;
        const size=r*(.002+.006*g.n);
        ctx.beginPath();ctx.arc(x,y,size,0,TAU);
        ctx.fillStyle='rgba(181,200,150,'+(.07+.14*g.seed)+')';ctx.fill();
        if(g.seed>.91){ctx.strokeStyle='rgba(167,205,172,.09)';ctx.lineWidth=r*.002;ctx.beginPath();ctx.arc(x,y,size*2.2,0,TAU);ctx.stroke();}
      }
    }
    function rim(w,h,r){
      ctx.restore();
      const x=w/2,y=h/2;
      ctx.lineWidth=Math.max(1,r*.012);ctx.strokeStyle='#78856c4d';ctx.beginPath();ctx.arc(x,y,r+.5,0,TAU);ctx.stroke();
      ctx.lineWidth=Math.max(.6,r*.004);ctx.strokeStyle='#cfcca456';ctx.beginPath();ctx.arc(x,y,r*1.025,0,TAU);ctx.stroke();
      for(let i=0;i<48;i++){
        const angle=i*TAU/48,major=i%4===0,inside=1.042,out=major?1.088:1.059;
        ctx.strokeStyle=major?'#b9c5a664':'#a7b7a13f';ctx.lineWidth=major?1:.7;
        ctx.beginPath();ctx.moveTo(x+Math.cos(angle)*r*inside,y+Math.sin(angle)*r*inside);
        ctx.lineTo(x+Math.cos(angle)*r*out,y+Math.sin(angle)*r*out);ctx.stroke();
      }
    }
    function mark(x,y,r,ink){
      ctx.lineWidth=1.1;ctx.strokeStyle=ink;ctx.globalAlpha=.88;
      for(let i=0;i<4;i++){
        const a=Math.PI*.25+i*Math.PI*.50;
        ctx.beginPath();ctx.arc(x,y,r,a-.23,a+.23);ctx.stroke();
      }
      ctx.globalAlpha=1;
    }
    function caption(text,node){if(node.textContent!==text)node.textContent=text;}
    function draw(t=0){
      if(!opened)return;
      const world=getWorld();if(!world)return;
      lastT=Number.isFinite(t)?t:0;
      const w=Math.max(1,canvas.clientWidth),h=Math.max(1,canvas.clientHeight);
      const dpr=Math.min(window.devicePixelRatio||1,2),dw=Math.round(w*dpr),dh=Math.round(h*dpr);
      if(canvas.width!==dw||canvas.height!==dh){canvas.width=dw;canvas.height=dh;}
      ctx.setTransform(dpr,0,0,dpr,0,0);
      const r=Math.min(w,h)*.448;
      glass(w,h,r,lastT);
      const count={algae:0,paramecium:0,rotifer:0};
      hits=[];
      for(const a of world.microbes){
        const info=taxa[a.species];if(!info||dist(a,sample.x,sample.y)>sample.r)continue;
        const x=w*.5+(a.x-sample.x)*aspect*r/sample.r,y=h*.5+(a.y-sample.y)*r/sample.r;
        const radius=Math.max(r*.039,r*info.r*(a.size||.88));
        const target={id:a.id,a,x,y,r:radius};hits.push(target);count[a.species]++;
        window.PondFauna.micro(ctx,a.species,x,y,radius,lastT,a.heading,a.id);
      }
      const subject=hits.find(item=>item.id===selected);
      if(subject){
        foundBefore=true;
        mark(subject.x,subject.y,subject.r*1.34+3,taxa[subject.a.species].ink);
      }
      rim(w,h,r);
      for(const key of Object.keys(count))if(nums[key]!==count[key]){
        nums[key]=count[key];counters[key].textContent=String(count[key]);
      }
      caption(hits.length?'取样点附近可见 '+hits.length+' 个个体。':'这片水样暂时没有可见个体。可以等它们游进来，也可以换个位置取样。',summary);
      if(subject){
        const a=subject.a,species=taxa[a.species];
        caption(species.name+' #'+a.id+'　·　第 '+(a.generation+1)+' 代　·　'+(a.stage==='juvenile'?'幼体':'成熟')+
          '　·　年龄 '+a.age.toFixed(1)+' 天　·　'+species.reproduction,detail);
      }else if(selected!==null&&foundBefore){
        caption(world.microbes.some(a=>a.id===selected)?'选中的个体已离开视野。':'这个个体的生命周期已结束。',detail);
      }else caption(hits.length?'点一下镜下的个体，查看它的年龄和世代。':'',detail);
    }
    function selectAt(x,y){
      let winner=null,score=Infinity;
      for(const q of hits){
        const range=Math.max(q.r*1.48,12),d=Math.hypot(q.x-x,q.y-y)/range;
        if(d<=1&&d<score){score=d;winner=q;}
      }
      selected=winner?.id??null;foundBefore=!!winner;draw(lastT);
    }
    canvas.addEventListener('click',event=>{
      const box=canvas.getBoundingClientRect();selectAt(event.clientX-box.left,event.clientY-box.top);
    });
    canvas.addEventListener('keydown',event=>{
      if(!['ArrowRight','ArrowLeft','Enter'].includes(event.key)||!hits.length)return;
      event.preventDefault();const i=hits.findIndex(q=>q.id===selected),d=event.key==='ArrowLeft'?-1:1;
      const next=i<0?(d>0?0:hits.length-1):(i+d+hits.length)%hits.length;
      selected=hits[next].id;foundBefore=true;draw(lastT);
    });
    section.addEventListener('keydown',event=>{
      if(event.key==='Tab'){event.preventDefault();(document.activeElement===dismiss?canvas:dismiss).focus({preventScroll:true});}
    });
    dismiss.addEventListener('click',close);
    section.addEventListener('click',event=>{if(event.target===section)close();});
    return {open,close,draw,get isOpen(){return opened;}};
  }
  window.PondLens=Object.freeze({create});
})();
