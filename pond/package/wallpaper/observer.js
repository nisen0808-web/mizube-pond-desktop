/* Local observation queries and explicit pond controls. Open conversation is
   left to the selected model. All counts below come from the current world. */
(() => {
  'use strict';
  const species=[
    ['fish','鱼','条',/鱼/],['shrimp','虾','只',/虾/],['turtle','龟','只',/龟/],
    ['rabbit','兔','只',/兔/],['squirrel','松鼠','只',/松鼠/],['grasshopper','蚂蚱','只',/蚂蚱|蝗虫|草蜢/],
    ['algae','藻类','个',/藻/],['paramecium','草履虫','个',/草履虫/],['rotifer','轮虫','个',/轮虫/]
  ];
  const seasons=[['spring','春季',/春/],['summer','夏季',/夏/],['autumn','秋季',/秋/],['winter','冬季',/冬/]];
  const weather=[['storm','雷雨',/雷|闪电|暴(?:风)?雨|风暴|暴风/],['rain','下雨',/下雨|阵雨|细雨|雨天|小雨|降雨|场雨|毛毛雨|大雨/],
    ['wind','起风',/有风|大风|起风|刮风|吹风|微风|风天/],['clear','晴天',/晴|停雨|雨停|风停|停风/]];
  const names=list=>Object.fromEntries(list.map(([k,name])=>[k,name]));
  const seasonName=names(seasons),weatherName=names(weather);
  const empty=(s,k)=>Number.isFinite(s?.[k])?s[k]:0;
  function scope(text) {
    const explicit=species.filter(([,n,u,re],i)=>re.test(text)||(i>=6&&/微生物/.test(text)));
    if(explicit.length)return explicit;
    return /微生物|水滴|镜下/.test(text)?species.slice(6):/全塘|全水塘|生物|生命/.test(text)?species:species.slice(0,6);
  }
  function observation(text,world) {
    if(/为什么|为何|怎么|会不会|会有多少|如果|假如|明天|以后|过几天|将来|估计|可能|应该|能不能|能否|可以吗|如何|最喜欢|(?:会|能|需要|喜欢).{0,14}(?:交配|配对|繁殖|生育|吃|生长|觅食|怀孕)/.test(text))return null;
    const stats=world.getStats(), chosen=scope(text);
    const current=/出生|孵化|新生|宝宝|繁殖|幼|小宝宝|后代|新添|崽|配对|交配|产卵|产仔|小鱼|小虾|小龟|小兔|小松鼠/.test(text);
    const question=/几|多少|哪些|谁|有什么|都有|有没有|有无|现状|查|记录|数量|统计|看看|了吗|吗|情况|观察|目前有|现在有/.test(text);
    const generalCount=/^(?:看看|查看|观察)?(?:鱼群|水塘|小水塘|全塘|动物|微生物)(?:概况|现状|情况|统计|数量)$/.test(text);
    if(question && /交配|配对|求偶/.test(text)) {
      const ids=new Set(chosen.map(d=>d[0])), counts={};
      for(const a of (world.animals||[]))if(ids.has(a.species)&&Number.isInteger(a.mateId)&&a.id<a.mateId)
        counts[a.species]=(counts[a.species]||0)+1;
      return {reply:Object.keys(counts).length?'当前在求偶配对的有'+chosen.filter(([k])=>counts[k]).map(([k,n])=>n+' '+counts[k]+' 对').join('、')+'。':'目前所选物种中没有观察到求偶配对。'};
    }
    if(/正在|目前|此刻|现在|哪些|谁/.test(text)&&/怀孕|孵蛋|孵卵|抱卵|待孵|在繁殖|在育幼|在孵化/.test(text)) {
      const ids=new Set(chosen.map(d=>d[0])), nests=(world.nests||[]).filter(n=>ids.has(n.species));
      if(!nests.length)return {reply:'当前选中的物种没有正在孕育或待孵化的繁殖记录。'};
      const counts=Object.fromEntries(chosen.map(([k])=>[k,0]));
      for(const n of nests)counts[n.species]++;
      return {reply:'目前正在孕育或孵化的记录有'+chosen.filter(([k])=>counts[k]).map(([k,n])=>n+' '+counts[k]+' 组').join('、')+'。'};
    }
    if(((question&&current)||generalCount||(question&&/鱼|虾|龟|兔|松鼠|蚂蚱|草蜢|蝗虫|轮虫|草履虫|藻|动物|微生物|生物|生命|全塘/.test(text)))) {
      // Distinguish currently young individuals from recorded births over time.
      const juvenile=/幼|崽|还小|未成年|小鱼|小虾|小龟|小兔|小松鼠/.test(text);
      const cumulative=/出生|孵化|新生|繁殖|后代|新添|生过|生了|有了.*宝宝/.test(text) && !/现在有小|现有.*幼/.test(text);
      const datum=cumulative?'births':juvenile||/宝宝/.test(text)?'juveniles':'population';
      const show=chosen.map(([k,name,unit])=>({name,unit,n:empty(stats[datum],k)}));
      if(datum==='population'&&chosen.length===6&&!/分别|各有|种类|哪些|有什么|都有|详情/.test(text))
        return {reply:'塘里和岸边共有 '+stats.totalAnimals+' 只动物，水样中还有 '+stats.totalMicrobes+' 个微观个体。'};
      const label=datum==='births'?'从这份生态记录开始，累计新增':datum==='juveniles'?'目前处于幼年阶段的有':'目前有';
      const subset=/哪些|谁/.test(text)?show.filter(x=>x.n>0):show;
      return {reply:subset.length?label+subset.map(x=>x.n+' '+x.unit+x.name).join('、')+'。':
        (datum==='births'?'所选物种尚未留下出生记录。':datum==='juveniles'?'当前所选物种没有幼体。':'当前没有观察到所选物种。')};
    }
    if((/今天|现在|目前|此刻|塘里|水塘/.test(text)&&/天气|季节|第几天|什么季|几月/.test(text)&&
      /几|什么|怎样|如何|吗|情况|怎样|呢|查询|查看/.test(text))||/^(?:天气|季节|第几天)[呢吗]?$/.test(text))
      return {reply:'水塘第 '+stats.day+' 天，'+(seasonName[stats.season]||stats.season)+'，天气是'+(weatherName[stats.weather]||stats.weather)+'。'};
    return null;
  }
  function clause(raw) {
    const t=raw.replace(/^(?:请你|麻烦你|请|帮我|给我|我想要|我想|我希望|顺便|同时|然后|并且|接着|再|让|把|将)+/,'');
    if(!t)return null;
    if(/^(?:恢复|开启|启用|切回|切换为|改为|换成|打开)?(?:自动|自然)(?:季节|四季|轮季|季节轮换|四季轮转)$/.test(t)||
      /^(?:季节|四季)(?:恢复|改为|设为|切回)?自动$/.test(t))return {state:{season:'auto'},label:'四季已恢复自动轮换'};
    if(/^(?:恢复|开启|启用|切回|切换为|改为|换成|打开)?(?:自动|自然)(?:天气|气候)$/.test(t)||
      /^(?:天气|气候)(?:恢复|改为|设为|切回)?自动$/.test(t))return {state:{weather:'auto'},label:'天气已恢复自动变化'};
    if(/^(?:取消暂停|继续|恢复|开始)(?:运行|模拟|生态|生长|演化|水塘|时间|播放)?$/.test(t))return {state:{paused:false},label:'水塘继续演化'};
    if(/^(?:暂停|停下|停住)(?:运行|模拟|生态|生长|演化|水塘|时间|播放|一下)?$/.test(t))return {state:{paused:true},label:'生态时间已暂停'};
    if(/^(?:(?:时间|生态|演化|水塘|速度|快进|加速|调速|切换|切)(?:到|为|至)?)*(?:恢复|调到|设为|调整为|改成|改为|换成|切到)?(?:正常|原速|常速|一倍|1[倍x×]?|12[倍x×]?|十二倍|60[倍x×]?|六十倍)(?:速度|速)?$/i.test(t)) {
      const speed=/60|六十/.test(t)?60:/12|十二/.test(t)?12:1;
      return {state:{speed},label:'时间速度已调为 '+speed+' 倍'};
    }
    if(/^(?:给)?(?:鱼群|鱼虾|小鱼|鱼儿|鱼|池塘|水塘|小动物|动物)?(?:投喂|喂食|喂鱼|喂|撒|投|洒)(?:一点|一些|点|把|一把|一次|些|一下|一小把)?(?:鱼食|饲料|食物|食|鱼群|鱼儿|小鱼|鱼)?$/.test(t))return {event:'feed',label:'已在池中投下一份饲料'};
    const a=t.replace(/^(?:(?:季节|时节|天气|气候|水塘|池塘|现在|场景)?(?:调到|设为|设成|改到|切换到|切换为|切换成|切换|换到|换成|改为|改成|变成|切到|切成|进入|来点|来一场|来场|来个|来|下起|下一场|下场|开始|变为))+/,'');
    const season=seasons.find(([k,n,re])=>re.test(a));
    if(season&&/^[春夏秋冬](?:天|季|日)?$/.test(a))return {state:{season:season[0]},label:'已切换到'+season[1]};
    const w=weather.find(([k,n,re])=>re.test(a));
    if(w&&a.length<=7&&/^(?:雷(?:阵)?雨|暴(?:风)?雨|暴风|风暴|打雷(?:闪电)?|闪电|下雨|雨天|小雨|大雨|阵雨|降雨|细雨|毛毛雨|有风|大风|起风|刮风|吹风|微风|风天|晴朗|晴天|放晴|天晴|转晴|停雨|雨停|停风|风停)$/.test(a))return {state:{weather:w[0]},label:'天气已切换为'+w[1]};
    return null;
  }
  function interpret(message,world) {
    if(typeof message!=='string'||!world||message.length>500)return null;
    const raw=message.normalize('NFKC').trim().replace(/\s+/g,'');
    if(!raw)return null;
    const text=raw.replace(/[。.!！?？]+$/g,'');
    const result=observation(text,world);
    if(result)return result;
    if(/[?？]/.test(raw)||/不要|别|不想|不是|如果|假如|为什么|能否|吗$|会怎样/.test(text))return null;
    const parts=text.split(/[,，、;；。]|然后|并且|同时|接着/).filter(Boolean);
    const sequence=parts.map(clause);
    if(!sequence.length||sequence.some(v=>!v))return null;
    const state={}, labels=[];
    let effect;
    for(const item of sequence) {
      if(item.state)Object.assign(state,item.state);
      if(item.event){if(effect)return null;effect=item.event;}
      labels.push(item.label);
    }
    return {reply:labels.join('，')+'。',action:{...(Object.keys(state).length?{state}:{}),...(effect?{event:effect,x:.52,y:.56}:{})}};
  }
  globalThis.PondObserver=Object.freeze({interpret});
})();
