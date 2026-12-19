'use strict';
const fs=require('node:fs'),path=require('node:path');
const inc=name=>fs.readFileSync(path.join(__dirname,name),'utf8').replace(/\r\n/g,'\n').trimEnd();
const files=['Gpu.cs','Host.cs','GpuMemorySample.cs','SaverShow.cs','Scene.cs','Scene.hlsl','RenderPasses.cs'];
function edit(file,src){
    const crlf=src.includes('\r\n');
    let s=src.replace(/\r\n/g,'\n');
    if(s.includes('// Mizube RC41'))throw Error('Already edited '+file);
    function one(old,next){
        if(s.split(old).length!==2)throw Error('Unexpected '+file+' anchor '+old.slice(0,90));
        s=s.replace(old,()=>next);
    }
    function before(old,added){one(old,added+'\n'+old);}
    function after(old,added){one(old,old+'\n'+added);}
    if(file==='Gpu.cs'){
        before('    long lastWaitTick;',inc('Watch38.cs.inc'));
        before('        double submitStart35=Now35();','        watch38.Stage(2);');
        one('        if(vsync!=0 && rc==0 && !WaitForOutput(SyncInterval))PrimaryWait35();',
            '        if(rc==0){\n            Presented38++;\n            if(vsync!=0){\n                watch38.Stage(3);\n                if(!WaitForOutput(SyncInterval)){watch38.Stage(4);PrimaryWait35();}\n            }\n        }');
        after('    public void Dispose(){\n        ReleaseScene();','        watch38.Dispose();');
        one('    void Monitor36(){','    internal void Monitor36(){');
    }else if(file==='Host.cs'){
        after('                if(renderer.Pressure36)mode+="-memory";','                mode+=renderer.Stall38;');
    }else if(file==='GpuMemorySample.cs'){
        one('    internal static bool TryRead(int pid,out long dedicated,out long shared){',
            inc('Sample39.cs.inc')+'\n    static bool ReadNative39(int pid,out long dedicated,out long shared){');
    }else if(file==='SaverShow.cs'){
        before('    sealed class SaverShow : IDisposable,IMessageFilter {',inc('Retry40.cs.inc'));
        after('    sealed class SaverShow : IDisposable,IMessageFilter {','        readonly SaverRetry40 retry40=new SaverRetry40();');
        // Match the existing code only. Keep any other saver session checks.
        one('if(!requested && !lease.DrawingPresent()){','if(!requested && retry40.Allowed(now) && !lease.DrawingPresent()){');
        one('                    if(!ThreadPool.QueueUserWorkItem(Prepare))failed=true;',
            '                    try{if(!ThreadPool.QueueUserWorkItem(Prepare))failed=true;}\n                    catch(NotSupportedException){failed=true;}');
        one('                lock(gate){gpu=ready;ready=null;still=failed;}\n                if(gpu==null){clock.Wait(still?.2:.05);return;}',
            '                lock(gate){gpu=ready;ready=null;still=failed;failed=false;}\n                if(still && gpu==null){requested=false;retry40.Failed(now);}\n                if(gpu==null){clock.Wait(requested?.05:.2);return;}\n                if(quit || disposed)return;');
        after('                    started=next=clock.Now;', '                    if(quit || disposed || power.Hidden)return;');
        before('                gpu.Draw(t%Renderer.MeadowPeriod,t%Renderer.SkyPeriod,false);','                gpu.Monitor36();\n                long submitted40=gpu.Presented38;');
        one('                double period=power.Limit>0?1.0/15:1.0/30;',
            '                if(gpu.Presented38!=submitted40)retry40.Presented(clock.Now);else retry40.Break();\n                double period=SaverRetry40.Period(power.Limit,gpu.Pressure36);');
        one('            failed=true;main.playing=false;main.Invalidate();',
            '            requested=false;retry40.Failed(clock.Now);\n            main.playing=false;main.Invalidate();');
        one('            if(power.Hidden){clock.Wait(.2);return;}','            if(power.Hidden){retry40.Break();clock.Wait(.2);return;}');
        one('if(gpu.Occluded && !gpu.ProbeVisibility()){next=clock.Now+.25;return;}',
            'if(gpu.Occluded && !gpu.ProbeVisibility()){retry40.Break();next=clock.Now+.25;return;}');
    }else if(file==='Scene.cs'){
        before('    int layer;', '    int viewWidth39=-1,viewHeight39=-1;\n    bool pano39;\n#if PROBE41\n    internal int ViewChanges39;\n#endif');
        one('p[6]=(float)Math.Cos(angle);p[7]=(float)Math.Sin(angle);','if(angle==0){p[6]=1;p[7]=(float)angle;}else{p[6]=(float)Math.Cos(angle);p[7]=(float)Math.Sin(angle);}');
        one('    public void Draw(double seconds,double skySeconds,bool vsync){',
            '    public void Draw(double seconds,double skySeconds,bool vsync){\n'+
            '        if(swap==Nil){Draw38(seconds,skySeconds,vsync);return;}\n'+
            '        watch38.Begin();\n        try{Draw38(seconds,skySeconds,vsync);}\n        finally{watch38.End();}\n    }\n'+
            '    void Draw38(double seconds,double skySeconds,bool vsync){');
        const start=s.indexOf('        double k=Panorama?'), end=s.indexOf('        phase=(float)(Tau*',start);
        if(start<0 || end<start || !s.slice(start,end).includes('lod=(float)'))throw Error('Unrecognized view math');
        const block=s.slice(start,end);
        one(block,'        bool viewPano39=Panorama;\n'+
          '        if(viewWidth39!=width || viewHeight39!=height || pano39!=viewPano39){\n'+
          block.replace('Panorama?','viewPano39?').trimEnd().split('\n').map(l=>'    '+l).join('\n')+'\n'+
          '            viewWidth39=width;viewHeight39=height;pano39=viewPano39;\n'+
          '#if PROBE41\n            ViewChanges39++;\n#endif\n        }\n');
    }else if(file==='Scene.hlsl'){
        one('    // Even on the wider shoulder |dx| >= 1050 is beyond the 385 px fade.\n    [branch] if(abs(p.x-4280)<1050)air=over(air,mountFuji(p,level));',
            '    // The monotonic x mapping gives outside >=388 at both cuts.\n    [branch] if(p.x>3288 && p.x<5244)air=over(air,mountFuji(p,level));');
        const sample='    float4 base=paint.SampleLevel(linearClamp,uv,0);';
        const mask='    float mask=1-matte.SampleLevel(linearClamp,i.world/float2(15360,4320),view.z).g;';
        one(sample+'\n'+mask,mask+'\n    [branch] if(mask==0)return float4(0,0,0,0);\n'+sample);
    }else if(file==='RenderPasses.cs'){
        // On a one-tick reverse seek the old first key becomes the second.
        one('        if(skyTick>=0 && tick==(skyTick+1)%ticks){',
            '        bool reverse39=skyTick>=0 && skyTick==(tick+1)%ticks;\n        if(reverse39 || (skyTick>=0 && tick==(skyTick+1)%ticks)){');
        one('        RenderSky((tick+1)%ticks,nextSkyTarget,nextSkyView);',
            '        if(reverse39)RenderSky(tick,skyTarget,skyView);\n        else RenderSky((tick+1)%ticks,nextSkyTarget,nextSkyView);');
        after('    void RenderSky(int tick,IP target,IP view){','#if PROBE41\n        SkyDraws39++;\n#endif');
        before('    void UpdateSky(double seconds){','#if PROBE41\n    internal int SkyDraws39;\n#endif');
    }else throw Error(file);
    s=s.trimEnd()+'\n// Mizube RC41\n';
    return crlf?s.replace(/\n/g,'\r\n'):s;
}
module.exports={edit,files};
