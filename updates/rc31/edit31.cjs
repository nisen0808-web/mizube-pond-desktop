'use strict';
const files=['Scene.hlsl','Scene.cs','TextureLoading.cs','PlaybackPolicy.cs','Host.cs','SaverRest26.cs'];
function edit(file,source){
    const sentinels=['if(crest>0)flicker=', 'scaleX-2f/this.width','DecodeBudget31','QuietCap31(','SaverRest26.WaitIdle31','bool WaitIdle31'];
    if(source.includes(sentinels[files.indexOf(file)]))throw Error('Already updated: '+file);
    const crlf=source.includes('\r\n'),bom=source.startsWith('\uFEFF');
    let s=source.replace(/^\uFEFF/,'').replace(/\r\n/g,'\n');
    const once=(before,after)=>{
        if(s.split(before).length!==2)throw Error('Expected one '+file+' anchor: '+before.slice(0,72));
        s=s.replace(before,()=>after);
    };
    if(file==='Scene.hlsl'){
        const border=[
            '    // Non-panoramic display: a soft extension behind the full original composition.',
            '    float2 borderUV=(uv-.5)*float2(.73,.97)+.5;',
            '    return float4(paint.SampleLevel(linearClamp,borderUV,6.2).rgb*float3(.30,.38,.42),1);'
        ].join('\n');
        once('\n'+border,'');
        const matte='    float2 wp=p/size;\n    float3 weights=matte.SampleLevel(linearClamp,wp,view.z).rgb;';
        once(matte,[
            '    // Layer 4 sits behind an opaque painting. Keep a two-pixel overlap.',
            '    [branch] if(frame.z>=3.5){',
            '        [branch] if(all(abs(uv-.5)<pose.xy))discard;',
            '        float2 borderUV=(uv-.5)*float2(.73,.97)+.5;',
            '        return float4(paint.SampleLevel(linearClamp,borderUV,6.2).rgb*float3(.30,.38,.42),1);',
            '    }',matte
        ].join('\n'));
        once('    if(frame.z<3.5){\n        float3 delta=ripple(p,frame.x);',
             '    {\n        [branch] if(weights.x==0 || weights.z==1)return 0;\n        float3 delta=ripple(p,frame.x);');
        const occ='            float occ=skyline.SampleLevel(linearClamp,suv,view.z+1.1).a;';
        once(occ+'\n','');
        once('            [branch] if(occ<1 && f>0){',
             '            float occ=1;\n            [branch] if(f>0)occ=skyline.SampleLevel(linearClamp,suv,view.z+1.1).a;\n            [branch] if(occ<1 && f>0){');
        once('        float flicker=sin(.013*p.x','        float flicker=0;\n        [branch] if(crest>0)flicker=sin(.013*p.x');
    }else if(file==='Scene.cs'){
        const mark='        // Leaves and curtains use jointA for the second cell and mix.';
        once(mark,[
            '        if(layer==4){',
            '            p[20]=Math.Max(0f,.5f*scaleX-2f/this.width);',
            '            p[21]=Math.Max(0f,.5f*scaleY-2f/this.height);',
            '        }',mark
        ].join('\n'));
    }else if(file==='TextureLoading.cs'){
        const head='    void LoadTextures(Func<bool> cancelled,bool preferTiles){';
        once(head,[
            '    // Budget the raw BGRA planes only. Driver, bitmap and atlas scratch',
            '    // allocations are separate. Decode an oversized sheet by itself.',
            '    const long DecodeBudget31=80L*1024*1024;',
            '    static long Plane31(byte[] h){',
            '        if(h.Length!=24 || h[0]!=137 || h[1]!=80 || h[2]!=78 || h[3]!=71 ||',
            '           h[4]!=13 || h[5]!=10 || h[6]!=26 || h[7]!=10 ||',
            '           h[8]!=0 || h[9]!=0 || h[10]!=0 || h[11]!=13 ||',
            '           h[12]!=73 || h[13]!=72 || h[14]!=68 || h[15]!=82)throw new InvalidDataException("PNG IHDR");',
            '        int w=h[16]<<24 | h[17]<<16 | h[18]<<8 | h[19];',
            '        int t=h[20]<<24 | h[21]<<16 | h[22]<<8 | h[23];',
            '        if(w<1 || w>16384 || t<1 || t>16384)throw new InvalidDataException("PNG dimensions");',
            '        return 4L*w*t;',
            '    }',
            '    static long[] RawSizes31(Assembly a,List<string> names,Func<bool> cancelled){',
            '        var sizes=new long[names.Count];',
            '        for(int i=0;i<names.Count;i++){',
            '            if(cancelled!=null && cancelled())throw new OperationCanceledException();',
            '            using(var stream=a.GetManifestResourceStream(names[i])){',
            '                if(stream==null)throw new InvalidDataException(names[i]);',
            '                using(var r=new BinaryReader(stream))sizes[i]=Plane31(r.ReadBytes(24));',
            '            }',
            '        }',
            '        return sizes;',
            '    }',
            '    static int BatchCount31(long[] sizes,int start,int max){',
            '        long total=sizes[start];int n=1;',
            '        while(n<max && start+n<sizes.Length && total+sizes[start+n]<=DecodeBudget31)',
            '            total+=sizes[start+n++];',
            '        return n;',
            '    }',head
        ].join('\n'));
        once('        for(int start=0;start<names.Count;start+=max){',
             '        long[] sizes31=RawSizes31(assembly,names,cancelled);\n        int count31=1;\n        for(int start=0;start<names.Count;start+=count31){');
        once('            var batch=new Decoded[Math.Min(max,names.Count-start)];',
             '            count31=BatchCount31(sizes31,start,max);\n            var batch=new Decoded[count31];');
    }else if(file==='PlaybackPolicy.cs'){
        const old='    internal static int PlaybackCap(double seconds,int cap) {';
        once(old,old+'\n        return QuietCap31(seconds,cap,false,0);\n    }\n    internal static int QuietCap31(double seconds,int cap,bool efficient,double hz) {');
        once('        int ceiling=gap<=3?120:60;',
             '        int ceiling=gap<=3?120:60;\n        // Keep the existing event margins and six seconds of normal approach.\n        if(efficient && hz>=119 && gap>6)ceiling=48;');
    }else if(file==='Host.cs'){
        once('if(!preview && adaptive)limit=TrainCap(position+Delta(now),limit);',
             'if(!preview && adaptive)limit=Renderer.QuietCap31(position+Delta(now),limit,renderer!=null && renderer.UsesEfficientGraphics,refresh);');
        once('            clock.Rest(wait);',[
            '            // Preserve the next coverage deadline and let Stop wake a covered desktop.',
            '            if(!preview && windowPaused && !needsStill && (power==null || !power.Hidden) &&',
            '               wait>0 && wait<=.25 && SaverRest26.WaitIdle31(stop,(uint)Math.Ceiling(wait*1000)))return;',
            '            clock.Rest(wait);'
        ].join('\n'));
    }else if(file==='SaverRest26.cs'){
        const mark='    static bool WaitCore(EventWaitHandle stop,uint timeoutMs){';
        once(mark,'    internal static bool WaitIdle31(EventWaitHandle stop,uint ms){return WaitCore(stop,ms);}\n'+mark);
    }else throw Error(file);
    return (bom?'\uFEFF':'')+(crlf?s.replace(/\n/g,'\r\n'):s);
}
module.exports={files,edit};
