'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc32/patch32.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
const render=require('./edit33.cjs');
function transform(inputs){
    const changes=previous.transform(inputs);
    for(const f of render.files){
        const key='desktop/src/'+f;
        changes[key]=render.edit(f,changes[key]??inputs[key]);
    }
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.32")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.33")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.32"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.33")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31 or RC32/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31, RC32 or RC33');
        if(!changes[key].includes('"3.1.0-rc.33"'))throw Error('Missing version guard: '+qa);
    }
    const note='关屏或锁定且纹理已释放、无加载任务时，桌面让出绘制权，等待通知或退出信号。恢复前重新检查屏保。持续超载且同档恢复反复失败时逐步延长降载时间，正常播放仍按原有设置。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC32/g,'3.1 RC33').replace(/在 RC32/g,'在 RC33');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC33'));
        if(pos<0 || !s.includes('3.1 RC33'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC33 后台休眠与稳定性\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
