/* Seasonal pigments mixed from the same registered panorama. */
(() => {
  'use strict';
  const names=['spring','summer','autumn','winter'];
  const limit=(n,a=0,b=1)=>Math.max(a,Math.min(b,n)), lerp=(x,y,t)=>x+(y-x)*t;
  function ease(a,b,n){const p=limit((n-a)/(b-a));return p*p*(3-2*p);}
  function sheet(w,h){const c=document.createElement('canvas');c.width=w;c.height=h;return c;}
  function noise(x,y,s){
    const i=Math.floor(x),j=Math.floor(y);
    function knot(a,b){let h=Math.imul(a,374761393)+Math.imul(b,668265263)+131*s; h=Math.imul(h^(h>>>13),1274126177);return ((h^(h>>>16))>>>0)/4294967295;}
    return lerp(lerp(knot(i,j),knot(i+1,j),ease(0,1,x-i)),lerp(knot(i,j+1),knot(i+1,j+1),ease(0,1,x-i)),ease(0,1,y-j));
  }
  function ramp(anchors){
    const table=new Float32Array(768);let k=1;
    for(let i=0;i<256;i++){while(k<anchors.length-1&&i>anchors[k][0])k++;
      const a=anchors[k-1],b=anchors[k];for(let j=0;j<3;j++)table[i*3+j]=lerp(a[j+1],b[j+1],limit((i-a[0])/(b[0]-a[0])));}
    return table;
  }
  const tones={
    summer:[
      [[0,15,28,32],[50,30,62,65],[92,41,94,76],[143,76,137,87],[185,124,169,102],[223,181,203,130],[255,229,234,175]],
      [[0,22,34,30],[50,47,66,61],[92,62,101,73],[143,92,142,77],[185,148,181,87],[223,202,216,115],[255,239,238,168]]],
    autumn:[
      [[0,35,36,49],[48,79,53,58],[86,132,67,57],[132,189,87,54],[173,222,114,63],[210,240,155,80],[240,249,199,121],[255,255,226,166]],
      [[0,35,39,47],[48,75,65,54],[86,112,96,56],[132,158,122,54],[173,201,151,57],[210,234,184,79],[240,249,213,122],[255,252,232,167]]],
    winter:[
      [[0,30,38,54],[48,63,74,89],[92,87,100,113],[140,118,133,146],[185,151,163,170],[224,178,189,196],[255,206,213,211]],
      [[0,35,40,57],[48,72,74,89],[92,102,100,112],[140,134,129,138],[185,159,154,157],[224,184,178,176],[255,211,205,196]]]
  };
  for(const k in tones)tones[k]=tones[k].map(ramp);
  const snowy=ramp([[0,72,89,119],[54,118,138,164],[100,157,178,197],[145,192,208,219],[184,219,229,232],[224,243,244,236],[255,252,251,239]]);
  // Exposure on upwards-facing planes, registered against the actual painted roof and terraces.
  function snowSurfaces(w,h){
    const mask=sheet(w,h),p=mask.getContext('2d');
    p.setTransform(w/2172,0,0,h/611,0,0);
    function plane(points,coverage){
      p.fillStyle='rgb('+coverage+' '+coverage+' '+coverage+')';p.beginPath();p.moveTo(...points[0]);
      for(const xy of points.slice(1))p.lineTo(...xy);p.closePath();p.fill();
    }
    plane([[1783,114],[1822,90],[1999,68],[2026,91],[2041,111],[2000,81],[1973,103],[1893,109]],235);
    plane([[1772,178],[1800,164],[1948,155],[1970,159],[1952,178],[1855,183]],236);
    plane([[301,241],[595,241],[905,235],[1240,235],[1538,235],[1538,242],[856,246],[303,253]],151);
    plane([[304,450],[492,454],[649,482],[725,518],[756,555],[706,570],[546,611],[58,611],[120,538]],150);
    plane([[1605,247],[1688,243],[1778,244],[1840,246],[1898,246],[1940,251],[1870,255],[1679,254]],135);
    const data=p.getImageData(0,0,w,h).data,weight=new Uint8Array(w*h);
    for(let i=0;i<weight.length;i++)weight[i]=data[i*4]*data[i*4+3]/255;
    return weight;
  }
  function create(source,geometry={}){
    const sw=source.naturalWidth||source.width,sh=source.naturalHeight||source.height;
    if(!sw||!sh)throw new Error('Landscape not loaded');
    const w=Math.min(3840,sw),h=Math.max(1,Math.round(sh*w/sw));
    const cache=new Map([['spring',source]]);let src,luma,leaf,dry,map,snowMap,unreadable=false,rev=0;
    const mx=321,my=93;
    function prepare(){
      if(map)return;
      map=new Float32Array(mx*my*3);
      const isWater=typeof geometry.water==='function'?(x,y)=>geometry.water(x,y):(x,y)=>y>(geometry.waterY?.(x)||198)&&y<423;
      for(let j=0,i=0;j<my;j++)for(let k=0;k<mx;k++,i+=3){
        const u=k/(mx-1),v=j/(my-1),x=u*1600,y=v*450;
        map[i]=(.36*!!isWater(x,y)+.16*!!isWater(x-7,y)+.16*!!isWater(x+7,y)+.16*!!isWater(x,y-5)+.16*!!isWater(x,y+5));
        map[i+1]=ease(.20,.76,.55*noise(u*13,v*4,701)+.31*noise(u*34,v*11,297)+.14*noise(u*72,v*24,13));
        map[i+2]=.57*noise(u*26,v*9,81)+.43*noise(u*69,v*22,953);
      }
      const paper=sheet(w,h),ctx=paper.getContext('2d',{willReadFrequently:true});
      ctx.drawImage(source,0,0,w,h);
      try{src=ctx.getImageData(0,0,w,h).data;}catch(e){if(e.name!=='SecurityError')throw e;unreadable=true;}
      paper.width=paper.height=1;
      if(!src)return;
      luma=new Uint8Array(w*h);leaf=new Uint8Array(w*h);dry=new Uint8Array(w*h);
      for(let n=0,k=0;n<w*h;n++,k+=4){
        const r=src[k],g=src[k+1],b=src[k+2],z=luma[n]=Math.round(.239*r+.647*g+.114*b);
        const ink=ease(25,75,z)*(1-.55*ease(226,252,z));
        const green=ease(-11,22,g-b)*ease(-29,1,g-r)*ease(5,34,Math.max(r,g)-b);
        const yellow=ease(13,49,r-b)*ease(6,35,g-b)*(1-ease(18,66,r-g));
        const duskLeaf=ease(2,21,g-b)*(1-ease(20,51,r-g))*ease(19,63,z);
        leaf[n]=Math.round(255*Math.max(green,duskLeaf*.55)*ink);dry[n]=Math.round(255*Math.max(green,duskLeaf*.83,yellow*.90)*ink);
      }
    }
    function fallback(season){
      const c=sheet(w,h),g=c.getContext('2d');g.drawImage(source,0,0,w,h);
      const m=sheet(mx,my),mc=m.getContext('2d'),im=mc.createImageData(mx,my);
      for(let p=0;p<mx*my;p++){
        const wet=map[p*3]>.5,v=Math.floor(p/mx)/(my-1),grove=map[p*3+1];
        const rgb=wet?(season==='winter'?[130,164,191]:season==='autumn'?[179,151,108]:[40,144,151]):
          (season==='winter'?[177,192,210]:season==='autumn'?[219,115+50*grove,51]:[62,129,84]);
        for(let d=0;d<3;d++)im.data[p*4+d]=rgb[d];
        im.data[p*4+3]=255*(wet?.19:(season==='autumn'?.56:season==='winter'?.48:.23)*ease(.04,.38,v));
      }
      mc.putImageData(im,0,0);g.globalCompositeOperation='color';g.drawImage(m,0,0,w,h);
      if(season==='winter'){g.globalCompositeOperation='screen';g.globalAlpha=.25;g.drawImage(m,0,0,w,h);}
      m.width=m.height=1;return c;
    }
    function get(season){
      if(!names.includes(season))season='spring';
      if(cache.has(season))return cache.get(season);
      prepare();
      if(unreadable){const c=fallback(season);cache.set(season,c);return c;}
      const stage=sheet(w,h),g=stage.getContext('2d'),out=g.createImageData(w,h),pix=out.data;
      const [one,two]=tones[season],winter=season==='winter',autumn=season==='autumn';
      if(winter&&!snowMap)snowMap=snowSurfaces(w,h);
      const xi=new Uint16Array(w),xf=new Float32Array(w),stride=Math.max(1,Math.round(w/1100))*w;
      for(let x=0;x<w;x++){const u=(mx-1)*x/(w-1||1);xi[x]=Math.min(mx-2,Math.floor(u));xf[x]=u-xi[x];}
      for(let y=0,p=0,k=0;y<h;y++){
        const v=y/(h-1||1),q=v*(my-1),iy=Math.min(my-2,Math.floor(q)),dy=q-iy;
        const ground=ease(.34,.65,v),flowerBank=ease(.54,.76,v),distance=.75+.25*ease(.21,.49,v);
        for(let x=0;x<w;x++,p++,k+=4){
          const a=(iy*mx+xi[x])*3,b=a+mx*3,f=xf[x];
          const ir=lerp(lerp(map[a],map[a+3],f),lerp(map[b],map[b+3],f),dy);
          const grove=lerp(lerp(map[a+1],map[a+4],f),lerp(map[b+1],map[b+4],f),dy);
          const mottled=lerp(lerp(map[a+2],map[a+5],f),lerp(map[b+2],map[b+5],f),dy);
          const r=src[k],gr=src[k+1],bl=src[k+2],z=luma[p],iz=z*3;
          const water=ir*(.12+.88*ease(-42,52,bl-Math.min(r,gr)));
          const green=lerp(dry[p],leaf[p],water)/255;
          const t=autumn?limit(.16+.70*grove+.12*ground):.17+.56*grove;
          const cover=green*(winter?.96:autumn?.95:.76)*distance*(1-water*(winter?.64:.73));
          let rr=lerp(r,lerp(one[iz],two[iz],t),cover),gg=lerp(gr,lerp(one[iz+1],two[iz+1],t),cover),bb=lerp(bl,lerp(one[iz+2],two[iz+2],t),cover);
          const air=(1-water)*ease(10,80,Math.min(gr,bl)-r)*ease(75,180,z),light=ease(30,170,z);
          if(winter){
            const sat=Math.max(r,gr,bl)-Math.min(r,gr,bl),stone=(1-ease(27,72,sat))*ground*(1-ease(18,62,bl-r));
            const normal=luma[Math.min(luma.length-1,p+stride)]-z;
            const face=limit((z-(117+34*mottled+16*grove))*.025+.39-limit(normal/85,-.38,.47));
            const accumulation=snowMap[p]/255*(.54+.42*ease(37,153,z))*(1-.25*ease(9,37,normal));
            const snow=limit((1-ir)*Math.max(accumulation,Math.max(green,stone*.75)*face*(.9+.13*mottled)));
            const frost=Math.round(limit(z*.59+90+10*mottled,0,255))*3;
            rr=lerp(rr,snowy[frost],snow);gg=lerp(gg,snowy[frost+1],snow);bb=lerp(bb,snowy[frost+2],snow);
            const glaze=water*(.22+.18*light);rr=lerp(rr,z*.8+18,glaze)+air*6;gg=lerp(gg,z*.92+15,glaze)+air*3;bb=lerp(bb,z*1.02+23,glaze)+air*7;
            rr=lerp(rr,z-2,.18);gg=lerp(gg,z+6,.11);bb=lerp(bb,z+20,.19);
          }else if(autumn){
            const wet=ir*light, pigment=green*(1-ir)*(.5+.5*grove);
            rr+=pigment*(20+16*mottled)+wet*(7+8*grove)+air*7;
            gg-=pigment*(5+6*grove);bb-=pigment*(9+4*mottled)+wet*3;
          }else{
            const lagoon=ir*light,foliage=(1-ir)*green;
            rr-=lagoon*9+foliage*12+air*2;gg+=lagoon*5+foliage*11;bb+=lagoon*11+air*3;
          }
          if((winter||autumn)&&flowerBank>0&&(x<w*.42||x>w*.85)){
            const violet=ease(14,58,bl-gr)*ease(-24,17,r-gr),orange=ease(12,45,r-gr)*ease(26,72,gr-bl);
            const bloom=flowerBank*(1-water*.42)*Math.max(violet,orange)*ease(35,104,z);
            if(winter){rr=lerp(rr,91+z*.55,bloom*.92);gg=lerp(gg,101+z*.54,bloom*.92);bb=lerp(bb,109+z*.55,bloom*.92);}
            else{rr=lerp(rr,64+z*.84,bloom*.74);gg=lerp(gg,45+z*.58,bloom*.74);bb=lerp(bb,49+z*.41,bloom*.74);}
          }
          pix[k]=rr;pix[k+1]=gg;pix[k+2]=bb;pix[k+3]=src[k+3];
        }
      }
      g.putImageData(out,0,0);cache.set(season,stage);return stage;
    }
    function warm(seq=names.slice(1)){const token=++rev,queue=seq.filter(s=>names.includes(s)&&!cache.has(s));function schedule(){if(token!==rev||!queue.length)return;const f=()=>{if(token===rev){get(queue.shift());schedule();}};if(window.requestIdleCallback)window.requestIdleCallback(f,{timeout:1400});else setTimeout(f,100);}schedule();}
    function dispose(){rev++;for(const c of cache.values())if(c!==source)c.width=c.height=1;cache.clear();cache.set('spring',source);src=luma=leaf=dry=map=null;}
    return {get,warm,dispose};
  }
  window.PondPaint=Object.freeze({create});
})();
