(() => {
  'use strict';
  const norm = points => points.map(([x,y])=>({x:x/2172,y:y/724}));
  const outline = norm([[164,461],[182,416],[228,389],[268,363],[310,351],[330,314],[346,279],[389,257],[446,244],[517,230],[593,215],[687,208],[805,196],[898,184],[992,181],[1044,174],[1115,172],[1183,163],[1253,156],[1350,147],[1468,148],[1527,162],[1552,188],[1586,204],[1653,213],[1698,229],[1722,252],[1761,266],[1820,282],[1859,292],[1912,319],[1939,347],[1954,380],[1946,406],[1922,432],[1873,457],[1814,485],[1752,492],[1675,523],[1607,531],[1536,552],[1465,565],[1394,575],[1350,589],[1300,599],[1252,614],[1177,622],[1095,627],[1019,632],[936,637],[872,648],[790,651],[724,651],[659,649],[601,644],[532,637],[480,627],[424,624],[382,614],[350,600],[321,580],[276,558],[251,543],[236,522],[207,510],[195,496],[180,487]]);
  const meadows = [
    [[0,464],[164,467],[235,555],[343,622],[580,669],[865,673],[1018,648],[1102,633],[1440,582],[1620,535],[1766,503],[1880,460],[1963,398],[1970,335],[2083,320],[2172,337],[2172,724],[0,724]],
    [[828,71],[1022,50],[1192,69],[1304,36],[1517,44],[1508,119],[1415,139],[1277,137],[1023,148],[864,164],[811,141]],
    [[1908,105],[2078,104],[2172,119],[2172,310],[2087,282],[2012,230],[1901,171]],
    [[25,247],[91,214],[167,214],[180,257],[127,294],[30,303]]
  ].map(norm);
  const noFoot = [[130,355,105,47],[92,427,81,44],[220,601,57,31],[1970,578,69,36],[1249,655,43,22]];
  function contains(poly,x,y) {
    let inside=false,prev=poly[poly.length-1];
    for(const p of poly){
      if((p.y>y)!==(prev.y>y) && x<(prev.x-p.x)*(y-p.y)/(prev.y-p.y)+p.x)inside=!inside;
      prev=p;
    }
    return inside;
  }
  const area={water:[],shore:[],bank:[],land:[]};
  const width=384,height=128, cells=new Uint8Array(width*height);
  const loc=(x,y)=>Math.min(height-1,Math.floor(y*height))*width+Math.min(width-1,Math.floor(x*width));
  for(let j=0;j<height;j++)for(let i=0;i<width;i++){
    const x=(i+.5)/width,y=(j+.5)/height;
    if(contains(outline,x,y)){cells[j*width+i]=1;area.water.push(j*width+i);}
    else if(x>.014&&x<.986&&y>.035&&y<.968&&meadows.some(p=>contains(p,x,y))&&
      !noFoot.some(([cx,cy,rx,ry])=>((x*2172-cx)/rx)**2+((y*724-cy)/ry)**2<1)){
      cells[j*width+i]=2;area.land.push(j*width+i);
    }
  }
  const at=(x,y)=>x<0||y<0||x>=1||y>=1?0:cells[loc(x,y)];
  for(const index of area.water){
    const i=index%width,j=Math.floor(index/width),x=(i+.5)/width,y=(j+.5)/height;
    if([[-.014,0],[.014,0],[0,-.043],[0,.043]].some(([dx,dy])=>at(x+dx,y+dy)!==1))area.shore.push(index);
  }
  for(const index of area.land){
    const x=(index%width+.5)/width,y=(Math.floor(index/width)+.5)/height;
    if([[-.014,0],[.014,0],[0,-.043],[0,.043]].some(([dx,dy])=>at(x+dx,y+dy)===1))area.bank.push(index);
  }
  function sample(type,rng=Math.random) {
    const list=area[type]||area.land, n=list[Math.min(list.length-1,Math.floor(rng()*list.length))];
    return {x:(n%width+.12+.76*rng())/width,y:(Math.floor(n/width)+.12+.76*rng())/height};
  }
  window.PondHabitat={outline,isWater:(x,y)=>at(x,y)===1,isLand:(x,y)=>at(x,y)===2,sample};
})();
