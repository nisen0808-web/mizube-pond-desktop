'use strict';
const fs=require('node:fs'),path=require('node:path');
const files=['TextureLoading.cs','Gpu.cs','Scene.cs','TileScene.cs','DeviceRecovery.cs','Host.cs'];
function edit(file,src){
    const bom=src.startsWith('\uFEFF'),crlf=src.includes('\r\n');
    let s=src.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n');
    function one(a,b){
        if(s.split(a).length!==2)throw Error('Wrong anchor '+file+' '+a.slice(0,80));
        s=s.replace(a,()=>b);
    }
    function before(a,b){one(a,b+'\n'+a);}
    if(file==='TextureLoading.cs'){
        before('    sealed class Decoded : IDisposable {',fs.readFileSync(path.join(__dirname,'Chains32.cs.inc'),'utf8').replace(/\r\n/g,'\n').trimEnd());
        one('            if(tiles!=null)return;','            if(tiles!=null){nativeOrdinary32=false;return;}');
        one([
            '                foreach(var d in batch){',
            '                    if(cancelled!=null && cancelled())throw new OperationCanceledException();',
            '                    textures.Add(d.id,UploadOptional(d.id,d.data));',
            '                    if(d.plan!=null)croppedCells.Add(d.id,d.plan);',
            '                }'
        ].join('\n'),[
            '                // Dispose immediately after D3D has copied this image. The',
            '                // outer finally owns only the unconsumed slots on failure.',
            '                for(int i=0;i<batch.Length;i++){',
            '                    if(cancelled!=null && cancelled())throw new OperationCanceledException();',
            '                    using(var d=batch[i]){batch[i]=null;Store32(d);}',
            '                }'
        ].join('\n'));
        one('    IP Upload(BitmapData data){\n        Tex t=new Tex{w=data.Width,h=data.Height,levels=0,array=1,fmt=87,samples=1,bind=40,misc=1};',
            '    IP Upload(BitmapData data){return Upload(data,0);}\n    IP Upload(BitmapData data,int levels){\n        Tex t=new Tex{w=data.Width,h=data.Height,levels=levels,array=1,fmt=87,samples=1,bind=levels==1?8:40,misc=levels==1?0:1};');
        one('            makeMips(context,view);\n            return view;\n        }finally{Drop(ref image);}',
            '            if(levels!=1)makeMips(context,view);\n            IP result=view;view=Nil;\n            return result;\n        }finally{Drop(ref view);Drop(ref image);}');
    }else if(file==='Gpu.cs'){
        if(s.includes('nativeOrdinary32'))throw Error('Already updated '+file);
        before('            LoadTextures(cancelled,preferTiles);','            nativeOrdinary32=nativeTarget;');
        before('        if(NeedsFullChains(w,h))RestoreFullChains();','        EnsureScale32(w,h);');
        before('        ReleasePasses();','        nativeOrdinary32=false;shortChains32.Clear();');
    }else if(file==='Scene.cs'){
        if(s.includes('EnsureScale32'))throw Error('Already updated '+file);
        // A replacement may be constructed on a temporary 4x4 surface.
        before('        double t=Math.Round((seconds%300+300)%300,9)%300;',
               '        if(nativeOrdinary32 && (width!=7680 || height!=2160))EnsureScale32(width,height);');
    }else if(file==='DeviceRecovery.cs'){
        if(s.includes('DropSky32();'))throw Error('Already updated '+file);
        before('        Drop(ref readback);Drop(ref rt);Drop(ref screen);Drop(ref swap);',
               '        // Discard derived render targets, retaining the original artwork.\n        DropSky32();');
    }else if(file==='TileScene.cs'){
        one('        const long PixelBudget=140L*1024*1024;',
            '        // Plan already rejects any single image larger than InitialBudget.\n        const long PixelBudget=InitialBudget;');
    }else if(file==='Host.cs'){
        if(s.includes('PollDeadline32'))throw Error('Already updated '+file);
        before('        void SurveyWindows(double now,bool surveyed){',[
            '        static double PollDeadline32(double now,double pollAt,double confirm,bool held){',
            '            return held && confirm>now ? Math.Min(pollAt,confirm):pollAt;',
            '        }',
            '        static double Remaining32(double now,double deadline,double wait){',
            '            return Math.Min(wait,Math.Max(0,deadline-now));',
            '        }'
        ].join('\n'));
        const state='            windowPaused=HoldForWindows(now,any,menuOpen);';
        one(state,state+'\n            windowPoll=PollDeadline32(now,windowPoll,resumeAfter,windowPaused);');
        const rc31='            if(!preview && windowPaused && !needsStill && (power==null || !power.Hidden) &&\n               wait>0 && wait<=.25 && SaverRest26.WaitIdle31(stop,(uint)Math.Ceiling(wait*1000)))return;';
        one(rc31,[
            '            if(!preview && windowPaused && !needsStill && (power==null || !power.Hidden) && wait>0 && wait<=.25){',
            '                // An early GUI wake must not restart the entire poll interval.',
            '                if(layer!=null)wait=Remaining32(clock.Now,windowPoll,wait);',
            '                if(wait<=0 || SaverRest26.WaitIdle31(stop,(uint)Math.Ceiling(wait*1000)))return;',
            '            }'
        ].join('\n'));
    }else throw Error(file);
    return (bom?'\uFEFF':'')+(crlf?s.replace(/\n/g,'\r\n'):s);
}
module.exports={files,edit};
