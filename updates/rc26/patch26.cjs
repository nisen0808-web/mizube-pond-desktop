'use strict';
// Consume the original RC24 archive through the verified RC25 transform.
// The prior module is a build input; no RC25 release is required.
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc25/patch.cjs');
const read=(name,base='.')=>fs.readFileSync(path.join(__dirname,base,name),'utf8').replace(/\r\n/g,'\n').trimEnd();
const oldLease=read('YieldToSaver.cs.inc','../rc25');
const oldStep=read('PowerStep.cs.inc','../rc25');
const nextStep=read('PowerStep.cs.inc');
const nextLease=read('YieldToSaver.cs.inc');
const ready=read('Signals.cs.inc');
const normalize=s=>s.replace(/\r\n/g,'\n');
const restore=(before,after)=>before.includes('\r\n')?after.replace(/\n/g,'\r\n'):after;

function replaceOne(s,anchor,value) {
    const at=s.indexOf(anchor);
    if(at===-1 || s.indexOf(anchor,at+1)!==-1)
        throw Error('Missing or ambiguous boundary: '+anchor.slice(0,45));
    return s.slice(0,at)+value+s.slice(at+anchor.length);
}
function power(s) {
    const ref=normalize(s);
    if(!/\bbool\s+registered\b/.test(ref) || !/\bIntPtr\s+displayToken\b/.test(ref) ||
       ref.includes('SaverSignalsReady26'))
        throw Error('Unrecognized DesktopPower notification fields');
    return restore(s,replaceOne(ref,'public bool Hidden',ready+'\n    public bool Hidden'));
}
function updateHost(s){
    return restore(s,replaceOne(replaceOne(normalize(s),oldLease,nextLease),oldStep,nextStep));
}
function transform(input){
    const result=previous.transform(input);
    result['desktop/src/Host.cs']=updateHost(result['desktop/src/Host.cs']);
    result['desktop/src/DesktopPower.cs']=power(input['desktop/src/DesktopPower.cs']);
    result['desktop/src/Program.cs']=replaceOne(result['desktop/src/Program.cs'],
        'AssemblyInformationalVersion("3.1.0-rc.25")','AssemblyInformationalVersion("3.1.0-rc.26")');
    for(const test of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+test+'.cs';
        const old=result[key];
        result[key]=old.replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.25"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.26")')
            .replace(/Expected RC23, RC24 or RC25/g,'Expected RC23, RC24, RC25 or RC26');
        if(!result[key].includes('"3.1.0-rc.26"'))throw Error('Missing guard in '+test);
    }
    result['desktop/src/SaverRest26.cs']=read('SaverRest26.cs')+'\n';
    result['desktop/qa/SaverRestTest26.cs']=read('SaverRestTest26.cs')+'\n';
    const cpu='desktop/qa/CheckCpu.cmd';
    result[cpu]=restore(result[cpu],replaceOne(normalize(result[cpu]),'DetachedSleepTest25.exe || exit /b 1\nexit /b 0',[
        'DetachedSleepTest25.exe || exit /b 1',
        '"%csc%" /nologo /platform:x64 /codepage:65001 /out:SaverRestTest26.exe qa\\SaverRestTest26.cs src\\SaverRest26.cs || exit /b 1',
        'SaverRestTest26.exe || exit /b 1','exit /b 0'].join('\n')));
    const note='屏保接管后，若桌面已完全释放设备且系统通知已注册，暂停定期电源查询。关屏、锁定或会话断开时，后台空闲等待上限从 250 毫秒调整为 1 秒。系统消息与退出信号可提前唤醒桌面。取回绘制权时先刷新电源状态。';
    for(const file of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const s=normalize(result[file]).replace(/3\.1 RC25/g,'3.1 RC26').replace(/在 RC25/g,'在 RC26');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC26'));
        if(pos<0 || !s.includes('3.1 RC26'))throw Error('Title: '+file);
        result[file]=restore(result[file],s.slice(0,pos)+'\n\n'+
            (file==='README.md'?'## RC26 屏保接管后的后台等待\n\n':'')+note+s.slice(pos));
    }
    return result;
}
module.exports={transform,power,updateHost,nextLease,nextStep};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
