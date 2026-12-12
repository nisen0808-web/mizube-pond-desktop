/* Individual-based, time-compressed pond. Positions are in the artwork's UV space.
   Ages are model days, headings are physical angles, and a model year is 365 days. */
(function (root) {
  'use strict';
  const ASPECT=32/9, TAU=2*Math.PI, YEAR=365, SEASON=YEAR/4, DAY_SECONDS=18, FIXED=1/24;
  const seasons=['spring','summer','autumn','winter'], weathers=['clear','wind','rain','storm'];
  const names={fish:'小鱼',shrimp:'淡水虾',turtle:'乌龟',rabbit:'野兔',squirrel:'松鼠',grasshopper:'蚂蚱',algae:'微藻',paramecium:'草履虫',rotifer:'轮虫'};
  // Initial residents, carrying capacity, maturity, adult lifespan, gestation/incubation,
  // recovery between broods, representative surviving brood and locomotion (screen-heights/s).
  const traits={
    fish:        {zone:'water',initial:12,cap:29,mature:15,life:190,inc:2, gap:14,litter:4,move:.045, mode:'swim',   kind:'eggs'},
    shrimp:      {zone:'water',initial:15,cap:37,mature:10,life:105,inc:2.8,gap:10,litter:5,move:.028, mode:'forage', kind:'brood'},
    turtle:      {zone:'water',initial:5, cap:10,mature:43,life:700,inc:6, gap:38,litter:2,move:.021, mode:'swim',   kind:'eggs'},
    rabbit:      {zone:'land', initial:5, cap:13,mature:12,life:172,inc:4, gap:19,litter:3,move:.066, mode:'hop',    kind:'gestation'},
    squirrel:    {zone:'land', initial:5, cap:11,mature:21,life:245,inc:5, gap:25,litter:2,move:.071, mode:'scurry', kind:'gestation'},
    grasshopper: {zone:'land', initial:9, cap:24,mature:9, life:56, inc:2, gap:9, litter:4,move:.051, mode:'hop',    kind:'eggs'}
  };
  const microTraits={
    algae:{initial:21,cap:45,mature:.8,life:10,cycle:1.7,mode:'division'},
    paramecium:{initial:14,cap:32,mature:1,life:14,cycle:2.5,mode:'division'},
    rotifer:{initial:9,cap:23,mature:2.2,life:21,cycle:3.2,mode:'egg'}
  };
  // Typical adult silhouette length in artwork-height units.
  const footprint={fish:.114,shrimp:.071,turtle:.126,rabbit:.143,squirrel:.149,grasshopper:.047};
  const animalKeys=Object.keys(traits), microKeys=Object.keys(microTraits), keys=animalKeys.concat(microKeys);
  const emptyCounts=()=>Object.fromEntries(keys.map(k=>[k,0]));
  const defaults={season:'auto',weather:'auto',speed:1,paused:false};
  const clamp=(v,l=0,h=1)=>Math.max(l,Math.min(h,v));
  const distance=(a,b)=>Math.hypot((a.x-b.x)*ASPECT,a.y-b.y);
  const clone=v=>JSON.parse(JSON.stringify(v));
  const coordinate=v=>Number.isFinite(v)&&v>=0&&v<=1;
  function newHabitat(){
    const water=(x,y)=>((x-.5)/.37)**2+((y-.55)/.31)**2<1;
    return {isWater:water,isLand:(x,y)=>!water(x,y),sample(zone,rng){
      if(zone==='shore'||zone==='bank'){
        const angle=rng()*TAU,r=zone==='shore'?.95:1.04;
        return {x:.5+.37*r*Math.cos(angle),y:.55+.31*r*Math.sin(angle)};
      }
      for(let n=0;n<400;n++){const x=.02+.96*rng(),y=.04+.91*rng();if(water(x,y)===(zone==='water'))return {x,y};}
      return zone==='water'?{x:.5,y:.55}:{x:.12,y:.2};
    }};
  }
  function create(options={}) {
    const habitat=options.habitat||newHabitat();
    const animals=[],microbes=[],nests=[],food=[],events=[],births=emptyCounts(),byId=new Map();
    let controls={...defaults},rng=(Number(options.seed)>>>0)||0x51ac47e9,nextId=1,days=0,carry=0,bioNext=.25;
    let weatherState={current:'clear',next:2.25};
    const climate={};
    function rand(){rng=(rng+0x6D2B79F5)>>>0;let a=rng;a=Math.imul(a^(a>>>15),a|1);a^=a+Math.imul(a^(a>>>7),a|61);return ((a^(a>>>14))>>>0)/4294967296;}
    const between=(a,b)=>a+(b-a)*rand();
    const countAt=(list,key)=>list.reduce((n,a)=>n+(a.species===key),0);
    function valid(z,x,y){return coordinate(x)&&coordinate(y)&&(z==='water'?habitat.isWater(x,y):habitat.isLand(x,y));}
    function sample(zone){
      const p=habitat.sample(zone,rand);
      return {x:p.x,y:p.y};
    }
    function near(zone,point,radius,tries=15){
      for(let i=0;i<tries;i++){
        const angle=rand()*TAU, r=radius*Math.sqrt(rand());
        const x=point.x+Math.cos(angle)*r/ASPECT,y=point.y+Math.sin(angle)*r;
        if(valid(zone,x,y))return {x,y};
      }
      return valid(zone,point.x,point.y)?{x:point.x,y:point.y}:sample(zone);
    }
    function event(type,species,text){
      events.unshift({day:Math.floor(days)+1,type,species,text});
      if(events.length>26)events.pop();
    }
    function controlsFrom(raw={}){
      if(raw&&typeof raw==='object'){
        if(['auto',...seasons].includes(raw.season))controls.season=raw.season;
        if(['auto',...weathers].includes(raw.weather))controls.weather=raw.weather;
        if([1,12,60].includes(raw.speed))controls.speed=raw.speed;
        if(typeof raw.paused==='boolean')controls.paused=raw.paused;
      }
    }
    function updateClimate(){
      const yearDay=days%YEAR,autoIndex=Math.floor(yearDay/SEASON), progress=yearDay/SEASON-autoIndex;
      const s=controls.season==='auto'?autoIndex:seasons.indexOf(controls.season),w=controls.weather==='auto'?weatherState.current:controls.weather;
      const phase=s+progress;
      climate.season=seasons[s];climate.seasonPhase=phase;climate.seasonProgress=progress;climate.weather=w;
      climate.temperature=+(14+12.5*Math.cos((phase-1.42)*Math.PI/2)-(w==='storm'?2:0)).toFixed(2);
      climate.wind=w==='storm'?.97:w==='wind'?.78:w==='rain'?.48:.17+.07*Math.sin(days*.4);
      climate.storm=w==='storm'?1:0;
      const precipitation=w==='storm'?.96:w==='rain'?.67:0;
      climate.snow=climate.season==='winter'?precipitation:0;climate.rain=climate.season==='winter'?0:precipitation;
      climate.seasonIndex=s;climate.spring=seasons[s]==='spring';
    }
    function setControls(raw){controlsFrom(raw);updateClimate();return {...controls};}
    function appearance(a,t){
      const f=clamp(a.age/t.mature);
      a.stage=f<1?'juvenile':'adult';
      a.size=a.genes*(.38+.62*Math.sqrt(f));
    }
    function animal(species,p,age,sex,lineage=null){
      const t=traits[species],a={id:nextId++,species,...p,heading:rand()*TAU,age,sex,genes:between(.92,1.08),life:t.life*between(.84,1.25),
        behavior:t.mode,energy:between(.68,.95),phase:rand()*TAU,home:{...p},goal:{...p},decide:days+between(.05,.35),ready:days+between(0,.72),
        mateId:null,pairUntil:0,broodUntil:0,generation:lineage?lineage.generation:0,
        parentIds:lineage?[lineage.mother,lineage.father]:[]};
      appearance(a,t);animals.push(a);byId.set(a.id,a);return a;
    }
    function micro(species,p,age,parent=null){
      const t=microTraits[species],a={id:nextId++,species,...p,heading:rand()*TAU,age,genes:between(.92,1.08),life:t.life*between(.8,1.25),
        sex:species==='rotifer'?'female':null,behavior:species==='algae'?'drift':'forage',energy:.83,phase:rand()*TAU,
        ready:days+between(.5,t.cycle),generation:parent?parent.generation+1:0,parentIds:parent?[parent.id]:[]};
      appearance(a,t);microbes.push(a);return a;
    }
    function waterBodyFits(x,y,angle,length){
      const dx=Math.cos(angle)*length,dy=Math.sin(angle)*length;
      return valid('water',x+dx*.5/ASPECT,y+dy*.5)&&valid('water',x-dx*.5/ASPECT,y-dy*.5)&&
        valid('water',x-dy*.23/ASPECT,y+dx*.23)&&valid('water',x+dy*.23/ASPECT,y-dx*.23);
    }
    function founderSite(species,partner){
      const z=traits[species].zone,l=footprint[species];
      let best=null,high=-1;
      for(let i=0;i<170;i++){
        let p;
        if(partner&&i<135){
          const angle=rand()*TAU,r=between(l*1.13,.36);
          p={x:partner.x+Math.cos(angle)*r/ASPECT,y:partner.y+Math.sin(angle)*r};
          if(!valid(z,p.x,p.y))continue;
          // Place a founder's partner on the same continuous bank or stretch of water.
          if([.25,.5,.75].some(t=>!valid(z,partner.x+t*(p.x-partner.x),partner.y+t*(p.y-partner.y))))continue;
        }else p=sample(z);
        if(z==='water'&&(!waterBodyFits(p.x,p.y,0,l*1.06)||!waterBodyFits(p.x,p.y,Math.PI/2,l*1.06)))continue;
        let gap=2;
        for(const other of animals){
          const required=.57*(l+footprint[other.species]*other.size);
          gap=Math.min(gap,distance(other,p)/required);
        }
        if(gap>=1.03)return p;
        if(gap>high){high=gap;best=p;}
      }
      return best||sample(z);
    }
    function founders(){
      for(const species of animalKeys){
        const t=traits[species];
        let partner;
        for(let i=0;i<t.initial;i++){
          const age=i<t.initial-2?between(t.mature,t.mature+8):between(1,t.mature*.78);
          const p=founderSite(species,i%2?partner:null);
          animal(species,p,age,i%2?'male':'female');
          if(i%2===0)partner=p;
        }
      }
      for(const species of microKeys){
        const t=microTraits[species];
        for(let i=0;i<t.initial;i++)micro(species,sample('water'),between(.2,t.mature*1.8));
      }
    }
    function closeMatch(a,b){
      return b&&b.species===a.species&&b.sex!==a.sex&&b.stage==='adult'&&b.ready<=days&&!b.broodUntil&&b.energy>.35;
    }
    function unpair(a){
      const b=byId.get(a.mateId);
      if(b&&b.mateId===a.id){b.mateId=null;b.decide=days;}
      a.mateId=null;a.decide=days;
    }
    function productive(species){
      if(climate.season==='winter')return false;
      if(climate.season==='autumn'&&(species==='turtle'||species==='squirrel'))return false;
      return climate.weather!=='storm'||traits[species].zone==='water';
    }
    function room(species){
      return traits[species].cap-countAt(animals,species)-nests.filter(n=>n.species===species).reduce((s,n)=>s+n.count,0);
    }
    function hatchSite(mother){
      if(mother.species!=='turtle')return {x:mother.x,y:mother.y};
      let best=null;
      for(let i=0;i<22;i++){
        const q=sample('bank');
        if(valid('land',q.x,q.y)&&(!best||distance(q,mother)<distance(best,mother)))best=q;
      }
      return best||sample('land');
    }
    function court(){
      for(const a of animals){
        if(a.sex!=='female')continue;
        const t=traits[a.species];
        if(a.mateId!==null){
          const b=byId.get(a.mateId);
          if(!closeMatch(a,b)||a.pairUntil<days||!productive(a.species)||room(a.species)<1){unpair(a);continue;}
          if(distance(a,b)<Math.max(.065,.96*footprint[a.species])){
            const n=Math.min(room(a.species),1+Math.floor(rand()*t.litter)),duration=t.inc*between(.88,1.14);
            const pos=hatchSite(a);
            nests.push({id:nextId++,species:a.species,kind:t.kind,...pos,count:n,laid:days,hatch:days+duration,mother:a.id,father:b.id,
              generation:Math.max(a.generation,b.generation)+1});
            a.ready=days+t.gap+duration;b.ready=days+t.gap*.6;
            if(t.kind!=='eggs')a.broodUntil=days+duration;
            unpair(a);
            event('mating',a.species,names[a.species]+(t.kind==='gestation'?'配对，进入孕期':t.kind==='brood'?'配对，雌虾开始抱卵':'配对并产下卵'));
          }
        }else if(a.stage==='adult'&&a.energy>.45&&a.ready<=days&&!a.broodUntil&&productive(a.species)&&room(a.species)>0){
          let best=null,dist=.95;
          for(const b of animals){
            if(!closeMatch(a,b)||b.mateId!==null)continue;
            const d=distance(a,b);
            if(d<dist){best=b;dist=d;}
          }
          if(best){
            a.mateId=best.id;best.mateId=a.id;best.pairUntil=a.pairUntil=days+9;
            a.behavior=best.behavior='court';
          }
        }
      }
    }
    function hatch(){
      for(let i=nests.length-1;i>=0;i--){
        const n=nests[i],mother=byId.get(n.mother),t=traits[n.species];
        if(n.kind!=='eggs'&&mother){n.x=mother.x;n.y=mother.y;}
        if(n.hatch>days)continue;
        nests.splice(i,1);
        if(mother)mother.broodUntil=0;
        if(n.kind!=='eggs'&&!mother)continue;
        const amount=Math.min(n.count,t.cap-countAt(animals,n.species));
        let nursery=n;
        if(n.species==='turtle'){
          let nearest=null;
          for(let tries=0;tries<40;tries++){
            const p=sample('shore');
            if(valid('water',p.x,p.y)&&(!nearest||distance(n,p)<distance(n,nearest)))nearest=p;
          }
          if(nearest)nursery=nearest;
        }
        for(let k=0;k<amount;k++){
          const p=near(t.zone,nursery,.038,35);
          animal(n.species,p,0,rand()<.5?'female':'male',n);
        }
        if(amount){
          births[n.species]+=amount;
          event('birth',n.species,names[n.species]+(n.kind==='gestation'?'添了 ':'孵出了 ')+amount+' 只幼体');
        }
      }
    }
    function microcycle(dt){
      const growth=climate.season==='winter'?.45:climate.season==='summer'?1.16:1;
      const toAdd=[];const counts=emptyCounts();
      for(let i=microbes.length-1;i>=0;i--){
        const a=microbes[i],t=microTraits[a.species];a.age+=dt*growth;appearance(a,t);
        if(a.age>a.life){microbes.splice(i,1);continue;}
        counts[a.species]++;
      }
      for(const a of microbes){
        const t=microTraits[a.species];
        if(a.ready>days||a.stage!=='adult'||counts[a.species]>=t.cap)continue;
        a.ready=days+t.cycle*between(.82,1.4)/growth;
        if(t.mode==='division'){
          a.age=0;a.generation++;appearance(a,t);
          toAdd.push([a.species,near('water',a,.023),a]);counts[a.species]++;
        }else if(a.eggDue){if(a.eggDue<=days){toAdd.push([a.species,near('water',a,.015),a]);counts[a.species]++;a.eggDue=0;}}
        else {a.eggDue=days+.6;a.ready=a.eggDue;}
      }
      for(const [s,p,parent] of toAdd){micro(s,p,0,parent);births[s]++;}
      for(const s of microKeys)if(counts[s]<3)micro(s,sample('water'),microTraits[s].mature);
    }
    function reinforce(){
      // Occasional immigrants keep a habitat occupied after an unlucky demographic collapse.
      for(const s of animalKeys){
        const t=traits[s],group=animals.filter(a=>a.species===s);
        if(group.length>=t.cap-1||nests.some(n=>n.species===s))continue;
        for(const sex of ['female','male'])if(!group.some(a=>a.sex===sex)){
          const p=group.length?near(t.zone,group[0],.08):sample(t.zone);
          const newcomer=animal(s,p,t.mature*1.12,sex);
          group.push(newcomer);event('arrival',s,'一只'+names[s]+'来到池边');
        }
      }
    }
    function biology(){
      let climateChanged=false;
      if(days>=weatherState.next){
        const r=rand(),wet=climate.season==='spring'?.08:0;
        weatherState.current=r<.46-wet?'clear':r<.65-wet?'wind':r<.90?'rain':'storm';
        weatherState.next=days+between(2,6);climateChanged=true;
      }
      if(climateChanged)updateClimate();
      for(let i=animals.length-1;i>=0;i--){
        const a=animals[i],t=traits[a.species];
        if(a.age>=a.life){unpair(a);byId.delete(a.id);animals.splice(i,1);continue;}
        const was=a.stage;
        a.age+=.25;appearance(a,t);
        if(was==='juvenile'&&a.stage==='adult')event('mature',a.species,'一只'+names[a.species]+'已长成');
        a.energy=clamp(a.energy+((a.behavior==='forage'||a.behavior==='graze'||a.behavior==='rest')?.012:-.003),.24,1);
      }
      for(let i=food.length-1;i>=0;i--)if(food[i].until<days||food[i].amount<=0)food.splice(i,1);
      hatch();court();microcycle(.25);reinforce();
    }
    function foodNearby(a){
      let best=null,dist=.8;
      for(const f of food){if(f.amount<=0)continue;const d=distance(f,a);if(d<dist){dist=d;best=f;}}
      return best;
    }
    function chooseGoal(a){
      const t=traits[a.species],r=rand(), severe=climate.weather==='storm'||climate.season==='winter';
      a.decide=days+between(.10,.42);
      if(a.mateId!==null)return;
      if(t.zone==='water'&&food.length){
        const f=foodNearby(a);
        if(f){a.goal={x:f.x,y:f.y};a.behavior='forage';return;}
      }
      const shelterChance=severe?.72:climate.weather==='rain'?(a.species==='grasshopper'?.66:.40):
        climate.weather==='wind'?(a.species==='grasshopper'?.58:.20):0;
      if(t.zone==='land'&&r<shelterChance || climate.season==='winter'&&t.zone==='water'&&r<.40){
        a.behavior='shelter';a.goal=a.home;return;
      }
      if(a.broodUntil>days&&r<.25){a.behavior='brood';a.goal=near(t.zone,a,.08);return;}
      if(r<.12){a.behavior='rest';a.goal={x:a.x,y:a.y};return;}
      a.behavior=(r<.33||a.energy<.50)?(t.zone==='land'?'graze':'forage'):t.mode;
      const base=distance(a,a.home)>.38&&r<.6?a.home:a;
      a.goal=near(t.zone,base,between(.045,.15));
      if(a.species==='fish'&&r>.68){
        const other=animals.find(b=>b.species==='fish'&&a.id!==b.id&&distance(a,b)<.13);
        if(other)a.goal=near('water',other,.09);
      }
    }
    function moveAnimal(a,ds,dd) {
      const t=traits[a.species];
      if(days>=a.decide)chooseGoal(a);
      const mate=byId.get(a.mateId),goal=mate||a.goal;
      if(mate)a.behavior='court';
      const dx=(goal.x-a.x)*ASPECT,dy=goal.y-a.y,dist=Math.hypot(dx,dy);
      if(dist<.006){
        if(a.behavior==='forage'&&food.length){
          const f=foodNearby(a);if(f&&distance(a,f)<.045){f.amount-=dd*.14;a.energy=clamp(a.energy+dd*.22);}
        }
        return;
      }
      const wanted=Math.atan2(dy,dx),turn=Math.atan2(Math.sin(wanted-a.heading),Math.cos(wanted-a.heading));
      a.heading+=clamp(turn,-ds*4.6,ds*4.6);
      let gait=1;
      if(a.behavior==='rest')gait=0;
      else if(a.behavior==='shelter')gait=dist>.04?.8:.26;
      else if(a.behavior==='graze'||a.behavior==='forage')gait=.70;
      if(climate.season==='winter')gait*=.68;
      a.phase=(a.phase+ds*(a.species==='grasshopper'?9:a.species==='rabbit'?6.3:3.8)*gait)%TAU;
      if(a.species==='rabbit'||a.species==='grasshopper')gait*=.15+1.8*Math.max(0,Math.sin(a.phase));
      const standOff=mate ? .72*footprint[a.species] : 0;
      const length=Math.min(Math.max(0,dist-standOff),t.move*ds*gait*(.70+.30*a.size));
      for(const offset of [0,.52,-.52,1.15,-1.15,1.8,-1.8]){
        const h=a.heading+offset,x=a.x+Math.cos(h)*length/ASPECT,y=a.y+Math.sin(h)*length;
        if(valid(t.zone,x,y)&&(t.zone!=='water'||waterBodyFits(x,y,h,footprint[a.species]*a.size))){
          a.x=x;a.y=y;a.heading=h;return;
        }
      }
      a.decide=days;
    }
    function motion(dt,dd){
      // Accelerated calendar also speeds up motion gently so the 60x view stays readable.
      const ds=dt*Math.sqrt(controls.speed);
      for(const a of animals)moveAnimal(a,ds,dd);
      for(const a of microbes){
        a.phase=(a.phase+ds*(a.species==='paramecium'?3:1.8))%TAU;
        a.heading+=ds*(.7*Math.sin(a.phase+a.id)+.14*Math.cos(days*.3));
        const v=ds*(a.species==='algae'?.0015:a.species==='rotifer'?.0031:.0058);
        const x=a.x+Math.cos(a.heading)*v/ASPECT,y=a.y+Math.sin(a.heading)*v;
        if(valid('water',x,y)){a.x=x;a.y=y;}else a.heading+=Math.PI*.73;
      }
    }
    function step(seconds) {
      if(!Number.isFinite(seconds)||seconds<=0||controls.paused)return;
      carry+=seconds;
      let loops=Math.floor((carry+1e-10)/FIXED);
      carry-=loops*FIXED;if(carry<0)carry=0;
      const dd=FIXED*controls.speed/DAY_SECONDS;
      while(loops-->0){
        days+=dd;
        updateClimate();
        motion(FIXED,dd);
        while(days+1e-9>=bioNext){biology();bioNext+=.25;}
      }
    }
    function feed(x,y){
      if(!valid('water',x,y))return false;
      if(food.length>=10)food.shift();
      food.push({id:nextId++,x,y,amount:1,until:days+4});
      for(const a of animals)if(traits[a.species].zone==='water')a.decide=days;
      return true;
    }
    function getStats(){
      const population=emptyCounts(),juveniles=emptyCounts();
      for(const a of [...animals,...microbes]){population[a.species]++;if(a.stage==='juvenile')juveniles[a.species]++;}
      return {day:Math.floor(days)+1,days,year:Math.floor(days/YEAR)+1,season:climate.season,weather:climate.weather,
        population,juveniles,births:{...births},totalAnimals:animals.length,totalMicrobes:microbes.length,
        events:events.map(a=>({...a}))};
    }
    function snapshot(){
      return clone({version:1,days,rng,nextId,controls,animals,microbes,nests,food,births,events,weatherState,carry,bioNext});
    }
    function restore(input) {
      if(!input||input.version!==1||!Array.isArray(input.animals)||!Array.isArray(input.microbes)
        ||input.animals.length>220||input.microbes.length>160||!Number.isFinite(input.days)||input.days<0)return false;
      const s=clone(input),all=s.animals.concat(s.microbes);
      const validPoint=p=>p&&coordinate(p.x)&&coordinate(p.y);
      const nums=(o,fields)=>fields.every(k=>typeof o[k]==='number'&&Number.isFinite(o[k]));
      if(all.some(a=>!a||!validPoint(a)||!Number.isSafeInteger(a.id)||!nums(a,['age','heading','genes','life','phase','ready'])))return false;
      if(new Set(all.map(a=>a.id)).size!==all.length||s.animals.some(a=>!animalKeys.includes(a.species)||!validPoint(a.goal)||!validPoint(a.home)
        ||!valid(traits[a.species].zone,a.x,a.y)||!nums(a,['energy','decide','generation'])))return false;
      if(s.microbes.some(a=>!microKeys.includes(a.species)||!valid('water',a.x,a.y))||!Array.isArray(s.nests)||s.nests.length>80
        ||s.nests.some(n=>!n||!animalKeys.includes(n.species)||!validPoint(n)||!nums(n,['hatch','count','generation'])))return false;
      if(!Array.isArray(s.food)||s.food.length>10||s.food.some(f=>!validPoint(f)||!nums(f,['amount','until'])))return false;
      if(!s.weatherState||!weathers.includes(s.weatherState.current)||!nums(s.weatherState,['next'])||!nums(s,['rng','nextId','carry','bioNext'])||
        s.nextId<=Math.max(0,...all.map(a=>a.id))||s.carry<0||s.carry>FIXED+.0001||s.bioNext<s.days-.01||s.bioNext>s.days+.26)return false;
      controlsFrom(s.controls);days=s.days;rng=s.rng>>>0;nextId=s.nextId;carry=s.carry;bioNext=s.bioNext;weatherState=s.weatherState;
      animals.push(...s.animals);microbes.push(...s.microbes);nests.push(...s.nests);food.push(...s.food);
      for(const a of animals)byId.set(a.id,a);
      for(const k of keys)births[k]=Number.isSafeInteger(s.births?.[k])&&s.births[k]>=0?s.births[k]:0;
      if(Array.isArray(s.events))events.push(...s.events.filter(e=>e&&typeof e.text==='string'&&e.text.length<250).slice(0,26));
      return true;
    }
    if(!restore(options.snapshot))founders();
    updateClimate();
    return {animals,microbes,nests,food,climate,events,get days(){return days;},step,setControls,getControls:()=>({...controls}),snapshot,getStats,feed};
  }
  root.PondLife=Object.freeze({create});
})(globalThis);
