'use strict';
const fs=require('node:fs');
const {fixHost,transform}=require('./patch.cjs');
function check(ok,msg){if(!ok)throw Error(msg);}
function refuses(fn,msg){try{fn();}catch(e){return;}throw Error(msg);}
const base=fs.readFileSync('Host24.fixture','utf8').replace(/\r\n/g,'\n');
const tpl=fs.readFileSync('HandoffTrace.cs.in','utf8').replace(/\r\n/g,'\n');
const inputs={
    'README.md':'# Mizube Desktop 3.1 RC24\n\n## RC24 test history\n',
    'desktop/README.txt':'\uFEFF3.1 RC24 编译与验证\r\n',
    'desktop/使用说明.txt':'3.1 RC24 候选版\n',
    'desktop/src/Program.cs':'[assembly: AssemblyInformationalVersion("3.1.0-rc.24")]\n',
    'desktop/src/Host.cs':base,
    'desktop/qa/SaverLifecycle22.cs':'if(v!="3.1.0-rc.24" && v!="3.1.0-rc.23")Fail();',
    'desktop/qa/SaverWait23.cs':'bool supported = version == "3.1.0-rc.24";',
    'desktop/qa/SaverHandoff24.cs':'modern=version=="3.1.0-rc.24";',
    'desktop/qa/CheckCpu.cmd':'@echo off\r\nexit /b 0\r\n'
};
const output=transform(inputs);
check(Object.keys(output).length===11,'file count');
check(output['desktop/qa/SaverLifecycle22.cs'].includes('&& v!="3.1.0-rc.25"'),'negative guard');
check(output['desktop/qa/SaverHandoff24.cs'].includes('|| version=="3.1.0-rc.25"'),'positive guard');
check(output['desktop/README.txt'].startsWith('\uFEFF3.1 RC25'),'BOM');
check(!/(^|[^\r])\n/.test(output['desktop/qa/CheckCpu.cmd']),'CRLF');
check(output['README.md'].includes('## RC24 test history'),'benchmark attribution');
refuses(()=>transform(output),'refuse repeated upgrade');
refuses(()=>fixHost(base+base),'refuse duplicate method');
refuses(()=>fixHost(base.replace('now+.25','now+.75')),'refuse modified lease');
refuses(()=>fixHost(base.replace('power.OnSuspend','other.OnSuspend')),'refuse missing edge hook');
refuses(()=>transform({...inputs,'desktop/qa/SaverWait23.cs':'unknown'}),'reject unknown guard');
for(const [name,body] of [['Baseline',base],['Candidate',output['desktop/src/Host.cs']]]){
    const traced=body.replace('releaseAt=0;', 'releaseAt=0;releases++;renderer=null;');
    check(traced!==body,'test stub');
    fs.writeFileSync(name+'.cs',tpl.replace('// INSERT_HOST',()=>traced));
}
console.log('PASS RC24 fragment migration, negative controls and generated C# trace inputs');
