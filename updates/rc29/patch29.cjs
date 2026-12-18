'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc28/patch28.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
function once(src,before,after){
    const at=src.indexOf(before);
    if(at<0 || at!==src.lastIndexOf(before))throw Error('Unrecognized RC28 code: '+before.slice(0,50));
    return src.slice(0,at)+after+src.slice(at+before.length);
}
function coverage(src){
    if(normalize(src)!==normalize(read('../rc28/Coverage28.cs')))throw Error('Expected RC28 coverage');
    return restore(src,normalize(read('Coverage29.cs'))+'\n');
}
function power(src){
    const lf=normalize(src);
    if(lf.includes('ReadLimit29('))throw Error('Already patched');
    let next=once(lf,'    public void Survey(){\n        Changed=false;',
        '    public void Survey(){\n        bool urgent29=Changed || !sampled29;\n        Changed=false;');
    next=once(next,'        PowerStatus s;\n        if(GetSystemPowerStatus(out s))Limit=BatteryLimit(s.ac,s.saver);',
        '        limitDue29=true;\n        if(urgent29)ReadLimit29();');
    next=once(next,'    public int Limit {get; private set;}',normalize(read('Limit29.cs.inc')));
    return restore(src,next+'\n');
}
function transform(inputs){
    const changes=previous.transform(inputs);
    for(const [key,edit] of [['desktop/src/Coverage.cs',coverage],['desktop/src/DesktopPower.cs',power]]){
        changes[key]=edit(changes[key]);
    }
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.28")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.29")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.28"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.29")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27 or RC28/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28 or RC29');
        if(!changes[key].includes('"3.1.0-rc.29"'))throw Error('Missing version guard: '+qa);
    }
    const note='暂停时合并未使用的电量查询。显示恢复、供电状态变化时仍处理通知，计算目标帧率前读取待更新的电源状态。窗口只有隐形边框或裁剪范围落在屏幕外时减少查询，保留原有检查频率。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC28/g,'3.1 RC29').replace(/在 RC28/g,'在 RC29');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC29'));
        if(pos<0 || !s.includes('3.1 RC29'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC29 暂停与跨屏窗口\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={coverage,power,transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
