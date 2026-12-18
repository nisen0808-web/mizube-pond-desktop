'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc30/patch30.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
const render=require('./edit31.cjs');
function transform(inputs){
    const changes=previous.transform(inputs);
    for(const f of render.files){
        const key='desktop/src/'+f;
        changes[key]=render.edit(f,changes[key]??inputs[key]);
    }
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.30")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.31")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.30"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.31")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29 or RC30/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30 or RC31');
        if(!changes[key].includes('"3.1.0-rc.31"'))throw Error('Missing version guard: '+qa);
    }
    const note='保留原始素材和分辨率。桌面和屏保跳过不可见的倒影与部分水面运算，普通贴图加载按预计展开大小分批。桌面同时开启空闲降帧和高效绘图、刷新率至少 119 Hz 且原始上限高于 60 帧或不限帧时，远离列车与剧烈动作的时段最高 48 帧。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC30/g,'3.1 RC31').replace(/在 RC30/g,'在 RC31');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC31'));
        if(pos<0 || !s.includes('3.1 RC31'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC31 渲染与加载\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
