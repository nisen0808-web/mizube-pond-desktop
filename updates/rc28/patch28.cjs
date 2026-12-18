'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc27/patch27.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
function upgrade(src){
    // Do not overwrite a different coverage implementation, even if a
    // subsequent change still has the expected names and signatures.
    const old=normalize(read('../reference/Coverage.cs'));
    if(normalize(src)!==old)throw Error('Coverage source differs from the verified reference');
    return restore(src,normalize(read('Coverage28.cs'))+'\n');
}
function transform(inputs){
    const changes=previous.transform(inputs);
    const k='desktop/src/Coverage.cs';
    changes[k]=upgrade(inputs[k]);
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.27")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.28")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.27"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.28")')
            .replace(/Expected RC23, RC24, RC25, RC26 or RC27/g,'Expected RC23, RC24, RC25, RC26, RC27 or RC28');
        if(!changes[key].includes('"3.1.0-rc.28"'))throw Error('Missing version guard: '+qa);
    }
    const note='检查桌面遮挡时直接识别窗口类别，复用临时矩形列表，提前过滤不会遮住画面也不会触发暂停的工具窗口。保留原有窗口顺序、暂停条件及恢复等待时间。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC27/g,'3.1 RC28').replace(/在 RC27/g,'在 RC28');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC28'));
        if(pos<0 || !s.includes('3.1 RC28'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC28 窗口检查\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={upgrade,transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
