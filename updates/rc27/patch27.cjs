'use strict';
const fs=require('node:fs');
const path=require('node:path');
const rc26=require('../rc26/patch26.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8').replace(/\r\n/g,'\n').trimEnd();
const restore=(before,after)=>before.includes('\r\n')?after.replace(/\n/g,'\r\n'):after;
function once(src,anchor,replacement){
    const pos=src.indexOf(anchor);
    if(pos<0 || pos!==src.lastIndexOf(anchor))throw Error('Unexpected boundary: '+anchor);
    return src.slice(0,pos)+replacement+src.slice(pos+anchor.length);
}
function host(original){
    let s=original.replace(/\r\n/g,'\n');
    if(s.includes('HoldDark27('))throw Error('Already applied');
    s=once(s,'bool saverMayRest26;',read('HoldDark27.cs.inc')+'\n        bool saverMayRest26;');
    s=once(s,'bool dormant26=',read('SessionWatch.cs.inc')+'\n            bool dormant26=');
    s=once(s,'if(YieldToSaver(now)){','if(HoldDark27(now))return;\n            if(YieldToSaver(now)){');
    s=once(s,'if(dormant26 && !surveyed26){\n                power.Survey();powerPoll=now+.8;',
        'if(dormant26 && !surveyed26){\n                power.Survey();powerPoll=now+.8;\n                if(power.Hidden && HoldDark27(now))return;');
    // The abbreviated QA fixture omits the performance logger.
    if(s.includes('string state=yielding?"saver"'))
        s=once(s,'string state=yielding?"saver"','string state=darkIdle27?"sleep":yielding?"saver"');
    return restore(original,s);
}
function power(original){
    const s=original.replace(/\r\n/g,'\n');
    if(!/void\s+ReadInitialLock\s*\(\s*\)/.test(s) || s.includes('RecheckSession27(') ||
       !['off','sleeping','locked','disconnected'].every(x=>new RegExp('\\b'+x+'\\b').test(s)))
        throw Error('Unrecognized session reader');
    return restore(original,once(s,'internal bool SaverSignalsReady26',
        read('SessionPower.cs.inc')+'\n    internal bool SaverSignalsReady26'));
}
function transform(files){
    const out=rc26.transform(files);
    out['desktop/src/Host.cs']=host(out['desktop/src/Host.cs']);
    out['desktop/src/DesktopPower.cs']=power(out['desktop/src/DesktopPower.cs']);
    out['desktop/src/SaverRest26.cs']=read('SaverRest26.cs')+'\n';
    out['desktop/src/Program.cs']=once(out['desktop/src/Program.cs'],
        'AssemblyInformationalVersion("3.1.0-rc.26")','AssemblyInformationalVersion("3.1.0-rc.27")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        out[key]=out[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.26"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.27")')
            .replace(/Expected RC23, RC24, RC25 or RC26/g,'Expected RC23, RC24, RC25, RC26 or RC27');
        if(!out[key].includes('"3.1.0-rc.27"'))throw Error('Missing guard in '+qa);
    }
    const note='桌面无设备、无窗口且没有加载任务时，若已关屏、锁定或断开会话并且系统通知已注册，桌面继续让出绘制权，不再定期检查屏保。最长等待 5 秒，消息和退出信号可提前唤醒。恢复可见后先重新争取绘制权，屏保仍在运行时保持暂停。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const s=out[key].replace(/\r\n/g,'\n').replace(/3\.1 RC26/g,'3.1 RC27').replace(/在 RC26/g,'在 RC27');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC27'));
        if(pos<0 || !s.includes('3.1 RC27'))throw Error(key);
        out[key]=restore(out[key],s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC27 关屏与解锁\n\n':'')+note+s.slice(pos));
    }
    return out;
}
module.exports={host,power,transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
