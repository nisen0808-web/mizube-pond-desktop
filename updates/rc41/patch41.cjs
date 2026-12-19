'use strict';
const fs=require('node:fs');
const path=require('node:path');
const previous=require('../rc37/patch37.cjs');
const read=name=>fs.readFileSync(path.join(__dirname,name),'utf8');
const normalize=s=>s.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n').trimEnd();
const restore=(src,s)=>(src.startsWith('\uFEFF')?'\uFEFF':'')+(src.includes('\r\n')?s.replace(/\n/g,'\r\n'):s);
function transform(inputs){
    const changes=previous.transform(inputs);
    const timing=require('./edit41.cjs');
    for(const file of timing.files){const key='desktop/src/'+file;changes[key]=timing.edit(file,changes[key]??inputs[key]);}
    const required={
        'GpuMemorySample.cs':['Snapshot39','ReadNative39'],
        'SaverShow.cs':['retry40.Allowed(now)','gpu.Monitor36();','gpu.Presented38'],
        'RenderPasses.cs':['reverse39'],
        'Scene.cs':['viewWidth39','watch38.Begin();'],
        'Gpu.cs':['Presented38++;','Monitor36();','guard35.Cooling(start)','PrimaryWait35();'],
        'OutputTiming.cs':['ResetTiming35();watch36=null;'],
        'Host.cs':['ParkedIdle33()', 'parkedHandoff33 && layer!=null','!renderer.WindowDecodePending && saverSleepUntil==0','Remaining32(clock.Now','Renderer.QuietCap31','DetachedSleep25.Due'],
        'LoadGuard.cs':['recoverySeconds33'],
        'TextureLoading.cs':['BatchCount31(sizes31','Store32(d)','CopyRegion32'],
        'DeviceRecovery.cs':['DropSky32();','fresh.InheritPlan35(original);'],
        'DesktopPower.cs':['RecheckSession27','limitDue29'],
        'Coverage.cs':['ReadKind28','ComplexHit30'],
        'SaverRest26.cs':['WaitIdle31','WaitDark27']
    };
    for(const [file,markers] of Object.entries(required))
        for(const marker of markers)if(!changes['desktop/src/'+file].includes(marker))throw Error('Incomplete integration '+file+' '+marker);
    const prog='desktop/src/Program.cs';
    const version='AssemblyInformationalVersion("3.1.0-rc.37")';
    if(changes[prog].split(version).length!==2)throw Error('Unexpected product version');
    changes[prog]=changes[prog].replace(version,'AssemblyInformationalVersion("3.1.0-rc.41")');
    for(const qa of ['SaverLifecycle22','SaverWait23','SaverHandoff24']){
        const key='desktop/qa/'+qa+'.cs';
        changes[key]=changes[key].replace(/(\b[A-Za-z_]\w*(?:\.\w+)*)\s*(==|!=)\s*"3\.1\.0-rc\.37"/g,
            (m,x,op)=>'('+m+(op==='=='?' || ':' && ')+x+op+'"3.1.0-rc.41")')
            .replace(/Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31, RC32, RC33, RC34 or RC37/g,'Expected RC23, RC24, RC25, RC26, RC27, RC28, RC29, RC30, RC31, RC32, RC33, RC34, RC37 or RC41');
        if(!changes[key].includes('"3.1.0-rc.41"'))throw Error('Missing version guard: '+qa);
    }
    const note='从原始 RC24 源码累积更新至 RC41，含卡顿记录、共享显存采样、渲染缓存和屏保恢复。桌面与屏保使用同一构建。构建时不会更换桌面、屏保或自启项。';
    for(const key of ['README.md','desktop/README.txt','desktop/使用说明.txt']){
        const src=changes[key];
        const s=normalize(src).replace(/3\.1 RC37/g,'3.1 RC41').replace(/在 RC37/g,'在 RC41');
        const pos=s.indexOf('\n',s.indexOf('3.1 RC41'));
        if(pos<0 || !s.includes('3.1 RC41'))throw Error(key);
        changes[key]=restore(src,s.slice(0,pos)+'\n\n'+(key==='README.md'?'## RC41 桌面和屏保整合\n\n':'')+note+s.slice(pos)+'\n');
    }
    return changes;
}
module.exports={transform};
if(require.main===module)process.stdout.write(JSON.stringify(transform(JSON.parse(fs.readFileSync(0,'utf8')))));
