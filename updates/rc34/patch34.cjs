'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc33/patch33.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
function transform(inputs){
    const changes=previous.transform(inputs);
    const required={
        'Host.cs':['ParkedIdle33()', 'parkedHandoff33 && layer!=null','!renderer.WindowDecodePending && saverSleepUntil==0','Remaining32(clock.Now','Renderer.QuietCap31','DetachedSleep25.Due'],
        'LoadGuard.cs':['recoverySeconds33'],
        'TextureLoading.cs':['BatchCount31(sizes31','Store32(d)','CopyRegion32'],
        'DeviceRecovery.cs':['DropSky32();'],
        'DesktopPower.cs':['RecheckSession27','limitDue29'],
        'Coverage.cs':['ReadKind28','ComplexHit30'],
        'SaverRest26.cs':['WaitIdle31','WaitDark27']
    };
    for(const [file,markers] of Object.entries(required))
        for(const marker of markers)if(!changes['desktop/src/'+file].includes(marker))throw Error('Incomplete integration '+file+' '+marker);
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.33")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.34")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.33"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.34")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31, RC32 or RC33/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31, RC32, RC33 or RC34');
        if(!changes[key].includes('"3.1.0-rc.34"'))throw Error('Missing version guard: '+qa);
    }
    const note='本源码由 RC24 原始归档和 RC25 至 RC33 累积修改生成。桌面与屏保使用同一构建。测试包不会更换现有桌面、屏保或自启项。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC33/g,'3.1 RC34').replace(/在 RC33/g,'在 RC34');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC34'));
        if(pos<0 || !s.includes('3.1 RC34'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC34 桌面和屏保整合\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
