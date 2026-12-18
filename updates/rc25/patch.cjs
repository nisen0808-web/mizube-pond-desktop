'use strict';
// No dependency installation. The package driver validates the complete input
// SHA-256 and passes decoded UTF-8 source strings only, never executable code.
const fs = require('node:fs');
const path = require('node:path');
const asset = name => fs.readFileSync(path.join(__dirname,name),'utf8').replace(/\r\n/g,'\n');
const oldHost = asset('Host24.fixture');
const handoff = asset('YieldToSaver.cs.inc').trimEnd();
const step = asset('PowerStep.cs.inc').trimEnd();

function once(text,pattern,change,what) {
    let count=0;
    const next=text.replace(pattern,(...args)=>{ count++;return change(...args); });
    if(count!==1) throw Error(what+': expected one match, got '+count);
    return next;
}

function block(text,before,after,what){
    // Match whole lines, tolerate indentation and LF/CRLF differences.
    const escape=line=>line.trim().replace(/[.*+?^$()|[\]\\{}]/g,'\\$&');
    const parts=before.trim().split('\n').map(escape);
    const re=new RegExp('^([ \\t]*)'+parts.join('[ \\t]*\\n[ \\t]*')+'[ \\t]*$','gm');
    return once(text,re,(_,indent)=>indent+after,what);
}

function fixHost(src) {
    const oldLease=oldHost.slice(oldHost.indexOf('bool YieldToSaver'),oldHost.indexOf('void Release()'));
    const oldPower=oldHost.slice(oldHost.indexOf('if(YieldToSaver(now))'),oldHost.indexOf('\n}\n\nvoid RegisterPower'));
    let s=block(src,oldLease,handoff,'RC24 lease method');
    s=block(s,oldPower,step,'RC24 Step power gate');
    // The UI thread can process a visible/hidden pair between two idle ticks.
    // Only a genuine transition to Hidden calls OnSuspend. Overlapping
    // blockers (lock while already dark) therefore preserve the deadline.
    s=once(s,/(\bpower\.OnSuspend\s*=\s*delegate\s*(?:\(\s*\)\s*)?\{)/g,
        m=>m+' saverSleepUntil=0;', 'power edge');
    for(const re of [/\bvoid Release\(\)\s*\{(?=\s*releaseAt=0;)/g,
                     /\bvoid Load\(IntPtr hwnd,int w,int h\)\s*\{(?=\s*parkAt=0;)/g])
        s=once(s,re,m=>m+'\n            saverSleepUntil=0;','renderer lifetime');
    return s;
}

function support25(s,name) {
    let n=0;
    // Keep all comparison versions runnable, including RC23 vs RC24 vs RC25.
    s=s.replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.24"/g,
        (match,x,op)=>{n++;return '('+match+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.25")';});
    if(!n) throw Error('Check unrecognized version guard in '+name);
    return s.replace(/Expected RC23 or RC24/g,'Expected RC23, RC24 or RC25');
}

function transform(files) {
    const out=Object.create(null);
    function edit(key,fn) {
        const src=files[key];
        if(typeof src!=='string')throw Error('Missing '+key);
        const next=fn(src.replace(/\r\n/g,'\n'));
        if(next===src.replace(/\r\n/g,'\n'))throw Error('No edits for '+key);
        out[key]=src.includes('\r\n')?next.replace(/\n/g,'\r\n'):next;
    }
    edit('desktop/src/Program.cs',s=>once(s,/AssemblyInformationalVersion\("3\.1\.0-rc\.24"\)/g,
        ()=> 'AssemblyInformationalVersion("3.1.0-rc.25")','product identity'));
    edit('desktop/src/Host.cs',fixHost);
    for(const test of ['SaverLifecycle22','SaverWait23','SaverHandoff24'])
        edit('desktop/qa/'+test+'.cs',s=>support25(s,test));
    edit('desktop/qa/CheckCpu.cmd',s=>once(s,/^exit \/b 0[ \t]*$/gmi,()=>[
        '"%csc%" /nologo /platform:x64 /codepage:65001 /out:DetachedSleepTest25.exe qa\\DetachedSleepTest25.cs src\\DetachedSleep25.cs || exit /b 1',
        'DetachedSleepTest25.exe || exit /b 1','exit /b 0'].join('\n'),'CPU test hook'));
    out['desktop/src/DetachedSleep25.cs']=asset('DetachedSleep25.cs');
    out['desktop/qa/DetachedSleepTest25.cs']=asset('DetachedSleepTest25.cs');
    const note='关屏、锁屏或会话断开时，桌面在屏保交接后保留的设备按连续隐藏时间计时。即使屏保提前退出，或在隐藏期间再次启动，计时也会继续。达到 30 秒且后台切换完成后释放。恢复可见会取消计时。';
    for(const file of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        edit(file,s=>{
            const next=s.replace(/3\.1 RC24/g,'3.1 RC25').replace(/在 RC24/g,'在 RC25');
            if(next===s)throw Error('Missing title in '+file);
            const i=next.indexOf('\n',next.indexOf('3.1 RC25'));
            if(i<0)throw Error('Missing heading in '+file);
            return next.slice(0,i)+'\n\n'+(file==='README.md'?'## RC25 关屏后的资源回收\n\n':'')+note+'\n'+next.slice(i);
        });
    }
    return out;
}

module.exports={fixHost,transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
