'use strict';
const fs=require('node:fs'),path=require('node:path');
const inc=name=>fs.readFileSync(path.join(__dirname,name),'utf8').replace(/\r\n/g,'\n').trimEnd();
const files=['Gpu.cs','OutputTiming.cs','DeviceRecovery.cs','Host.cs'];
function edit(file,src){
    const crlf=src.includes('\r\n');
    let s=src.replace(/\r\n/g,'\n');
    function one(a,b){
        if(s.split(a).length!==2)throw Error('Unexpected '+file+' anchor '+a.slice(0,74));
        s=s.replace(a,()=>b);
    }
    if(file==='Gpu.cs'){
        const mark='    long lastWaitTick;';
        one(mark,mark+'\n'+inc('Timing35.cs.inc')+'\n'+inc('Memory36.cs.inc'));
        one('        lastWaitTick=SyncInterval>1 && refresh>0',
            '        Monitor36();\n        expected35=refresh>0?Math.Max(1,SyncInterval)/refresh:0;\n        lastWaitTick=SyncInterval>1 && refresh>0');
        one('        int rc=submit(chain,0,flags);','        double submitStart35=Now35();\n        int rc=submit(chain,0,flags);\n        PresentSeconds35=Now35()-submitStart35;');
        one("        if(vsync!=0 && rc==0 && !WaitForOutput(SyncInterval)) {\n            long start=System.Diagnostics.Stopwatch.GetTimestamp();\n            int waited=0;\n            do{\n                if(DwmFlush()!=0)break;\n                waited++;\n                if(waited>=SyncInterval || (lastWaitTick!=0 && System.Diagnostics.Stopwatch.GetTimestamp()>=lastWaitTick)){\n                    CompositorSynced=true;\n                    break;\n                }\n            }while(true);\n            CompositorWait=(System.Diagnostics.Stopwatch.GetTimestamp()-start)/(double)System.Diagnostics.Stopwatch.Frequency;\n        }\n        lastWaitTick=0;",'        if(vsync!=0 && rc==0 && !WaitForOutput(SyncInterval))PrimaryWait35();\n        lastWaitTick=0;');
        one('        Parked=true;\n        if(tiles!=null){','        Parked=true;\n        if(tiles!=null){\n            ReleaseOutput();');
        one('    void ResizeSurface(int w,int h){','    void ResizeSurface(int w,int h){\n        watch36=null;ResetTiming35();');
    }else if(file==='OutputTiming.cs'){
        one('        SelectedOutput=null;OutputSynced=false;','        ResetTiming35();watch36=null;\n        SelectedOutput=null;OutputSynced=false;');
        one('        volatile bool stopping;', '        volatile bool stopping;\n#if PROBE37\n        internal volatile bool Finished37;\n#endif');
        one('            }finally{Clear();}', '            }finally{Clear();\n#if PROBE37\n                Finished37=true;\n#endif\n            }');
        if(s.split('ResetTiming35();').length!==2)throw Error('Repeated release reset');
    }else if(file==='DeviceRecovery.cs'){
        one('        DropSky32();','        ReleaseOutput();\n        DropSky32();');
        one('                fresh.SyncInterval=original.SyncInterval;\n                fresh.SetOutput(original.SelectedOutput);',
            '                fresh.SetOutput(original.SelectedOutput);\n                fresh.InheritPlan35(original);');
    }else if(file==='Host.cs'){
        one('                renderer.Pooled && now>=preferWarmUntil',
            '                (renderer.Pooled || renderer.Pressure36) && now>=preferWarmUntil');
        const cap='            limit=DesktopPower.EffectiveCap(limit,guard.Limit(now));';
        one(cap,cap+'\n            if(renderer!=null && renderer.Cooling35)limit=DesktopPower.EffectiveCap(limit,60);');
        const marker='                if(renderer.Bc7Textures>0)mode+="-bc7";';
        one(marker,marker+'\n                if(renderer.Cooling35)mode+="-timer";\n                if(renderer.Pressure36)mode+="-memory";');
    }else throw Error(file);
    return crlf?s.replace(/\n/g,'\r\n'):s;
}
module.exports={edit,files};
