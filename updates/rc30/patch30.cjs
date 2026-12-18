'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc29/patch29.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
function coverage(src){
    if(normalize(src)!==normalize(read('../rc29/Coverage29.cs')))throw Error('Expected RC29 coverage');
    return restore(src,normalize(read('Coverage30.cs'))+'\n');
}
function transform(inputs){
    const changes=previous.transform(inputs);
    const key='desktop/src/Coverage.cs';
    changes[key]=coverage(changes[key]);
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.29")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.30")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.29"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.30")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28 or RC29/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29 or RC30');
        if(!changes[key].includes('"3.1.0-rc.30"'))throw Error('Missing version guard: '+qa);
    }
    const note='普通应用的复杂窗口区域部分进入本屏时复核实际形状。只有空洞相交时不再误触发暂停，露出一个像素仍暂停。区域读取失败和镜像布局沿用外接矩形判断。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC29/g,'3.1 RC30').replace(/在 RC29/g,'在 RC30');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC30'));
        if(pos<0 || !s.includes('3.1 RC30'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC30 异形窗口暂停检测\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={coverage,transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
