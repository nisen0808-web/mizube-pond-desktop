'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc31/patch31.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
const render=require('./edit32.cjs');
function transform(inputs){
    const changes=previous.transform(inputs);
    for(const f of render.files){
        const key='desktop/src/'+f;
        changes[key]=render.edit(f,changes[key]??inputs[key]);
    }
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.31")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.32")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.31"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.32")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30 or RC31/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31 or RC32');
        if(!changes[key].includes('"3.1.0-rc.32"'))throw Error('Missing version guard: '+qa);
    }
    const note='原生 7680×2160 普通纹理按实际采样层级加载，改变尺寸时恢复完整层级。窗口解绑释放天空缓存，分块纹理唤醒解码预算改为 96 MiB。窗口消失后按原定的 180 毫秒确认期限复查。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC31/g,'3.1 RC32').replace(/在 RC31/g,'在 RC32');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC32'));
        if(pos<0 || !s.includes('3.1 RC32'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC32 资源回收与恢复\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
