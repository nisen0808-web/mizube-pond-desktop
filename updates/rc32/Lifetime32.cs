using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    Tex DescribeView32(IP view){
        IP texture=Nil;
        try{
            Method<GetResource32>(view,7)(view,out texture);
            Tex t;Method<Describe32>(texture,10)(texture,out t);
            return t;
        }finally{Drop(ref texture);}
    }
    static long Bytes32(Tex t,int levels){
        long total=0;
        for(int i=0;i<levels;i++){
            total+=4L*t.w*t.h;
            if(t.w==1 && t.h==1)break;
            t.w=Math.Max(t.w/2,1);t.h=Math.Max(t.h/2,1);
        }
        return total;
    }
    readonly List<string> checked32=new List<string>();
    void InspectNative32(bool cached){
        Require31(nativeOrdinary32 && !Pooled && shortChains32.Count==12,"ordinary native path");
        // This instance was created under WARP. Also exercise the train
        // shader path by re-uploading just its four images after selection.
        if(cached){
            foreach(string name in trains){
                using(var d=new Decoded()){
                    d.ReadImage(Assembly.GetExecutingAssembly(),name+".png",efficient);
                    IP original=textures[name];
                    textures.Remove(name);
                    Drop(ref original);
                    Store32(d);
                }
            }
        }
        Require31(shortChains32.Count==(cached?16:12),"train selection");
        long full=0,live=0;
        foreach(string name in shortChains32){
            Tex t=DescribeView32(textures[name]);
            Require31(t.levels==NativeLevels(name) && t.fmt==87,"unexpected chain "+name);
            full+=Bytes32(t,32);
            live+=Bytes32(t,t.levels);
            checked32.Add(name);
        }
        Require31(full>live,"no native savings");
        Console.WriteLine("PASS RC32 selected BGRA mip bytes hardwareShader={0} textures={1} complete={2} native={3} delta={4}",cached,checked32.Count,full,live,full-live);
    }
    void CheckDetached32(){
        Require31(screen==Nil && rt==Nil && readback==Nil && skyView==Nil && nextSkyView==Nil &&
            skyTarget==Nil && nextSkyTarget==Nil && skyTick==-1 && skyScreenWidth==0 && skyScreenHeight==0,"detach");
    }
    void CheckFull32(){
        Require31(!nativeOrdinary32 && shortChains32.Count==0 && textures.Count==60,"full restore");
        foreach(string name in checked32){
            Tex t=DescribeView32(textures[name]);
            Require31(Bytes32(t,t.levels)==Bytes32(t,32),"missing lower mips "+name);
        }
        Require31(DeviceHealthy,"device removed");
    }
    string Hash32(SHA256 hash,double time){
        Draw(time,time,false);
        return Convert.ToBase64String(hash.ComputeHash(Capture()));
    }
    void Repeat32(SHA256 hash){
        Require31(skyView!=Nil,"native sky missing");
        Tex sky=DescribeView32(skyView);
        long released=Bytes32(sky,sky.levels)*2;
        string[] refs=new string[2];
        int first=0,last=0;
        using(var p=Process.GetCurrentProcess()){
            for(int i=0;i<66;i++){
                DetachWindow();CheckDetached32();
                int index=i%2;
                Panorama=index==0;
                Resize(640,180+180*index);
                string value=Hash32(hash,82.31);
                Require31(skyView!=Nil && nextSkyView!=Nil && skyTick>=0,"cache rebuild");
                if(i<2)refs[index]=value;
                else Require31(refs[index]==value,"cache mismatch "+i);
                if(i==1 || i==65){
                    p.Refresh();
                    if(i==1)first=p.HandleCount;else last=p.HandleCount;
                }
            }
        }
        Console.WriteLine("PASS RC32 64 repeated offscreen detach/rebuild hashes, native cache logical bytes={0}, process handles after warmup={1} end={2}",released,first,last);
        CheckFull32();
        Park();Park();
        Require31(Parked && textures.Count==0 && skyView==Nil && nextSkyView==Nil && readback==Nil,"ordinary park");
    }
    sealed partial class TileScene {
        internal void Validate32(ref long peak,bool done){
            long sum=0;
            foreach(var slot in active){
                Require31(slot.task!=null,"unowned decode");sum+=slot.bytes;
            }
            Require31(sum==reserved && reserved<=InitialBudget,"refill budget");
            // DropPool abandons the whole generation until ResetQueue runs.
            if(storage!=Nil || active.Count!=0 || done)
                Require31(loaded+pending.Count+active.Count==files.Count,"lost slot");
            peak=Math.Max(peak,reserved);
            if(done)Require31(loaded==files.Count && reserved==0 && pending.Count==0 &&
                active.Count==0 && draining==null && !ReadyToMap,"unfinished refill");
        }
    }
    void RefillTest32(SHA256 hash){
        var names=new List<string>();
        foreach(string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
            if(name!="SaverPreview.png" && name.EndsWith(".png",StringComparison.Ordinal))names.Add(name);
        Panorama=false;
        Resize(960,270);
        IP* empty=stackalloc IP[8];
        for(int i=0;i<8;i++)empty[i]=Nil;
        bind(context,0,8,empty);last=Nil;
        foreach(IP v in textures.Values)Marshal.Release(v);
        textures.Clear();
        tiles=new TileScene(this,names);
        Require31(tiles.Initialize(null),"forced tiled WARP unavailable");
        tiles.LoadFirst(tiles.Upload,null);
        BindScene();
        string[] refs=new string[4];
        double[] times={7,82.3,153.45,228.1};
        for(int k=0;k<4;k++)refs[k]=Hash32(hash,times[k]);
        long peak=0;
        int interrupted=0,pre=0;
        for(int cycle=0;cycle<4;cycle++){
            Park();Park();
            Require31(Parked && !PoolLoading,"not parked");
            var timer=Stopwatch.StartNew();
            bool cancelBefore=true,cancelAfter=true;
            while(true){
                Require31(timer.Elapsed.TotalSeconds<90,"refill timeout");
                bool complete=Refill();
                Require31(tiles!=null,"unexpected pool fallback");
                tiles.Validate32(ref peak,complete);
                if(complete)break;
                if(cancelBefore && CheckBeforeMap){
                    DropPool();cancelBefore=false;pre++;
                    Require31(!PoolLoading,"pre-map cancel");
                }else if(!cancelBefore && cancelAfter && InterruptMapped()){
                    interrupted++;cancelAfter=false;
                    tiles.Validate32(ref peak,false);
                }
                Thread.Sleep(1);
            }
            Require31(!Parked && textures.Count==names.Count,"bad wake");
            for(int k=0;k<4;k++)Require31(refs[k]==Hash32(hash,times[k]),"wake frame "+cycle+" / "+k);
        }
        Require31(pre==4 && interrupted==4 && peak>0 && DeviceHealthy,"missing interruptions");
        Console.WriteLine("PASS RC32 forced tiled WARP: 4 refill cycles, 4 pre-map cancels, 4 mapped interrupts, 16 hashes, observed reserved peak bytes={0}, cap={1}",peak,TileScene.InitialBudget);
    }
    static void Deadlines32(){
        var rt=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        var poll=(Func<double,double,double,bool,double>)Delegate.CreateDelegate(typeof(Func<double,double,double,bool,double>),rt.GetMethod("PollDeadline32",flags));
        var wait=(Func<double,double,double,double>)Delegate.CreateDelegate(typeof(Func<double,double,double,double>),rt.GetMethod("Remaining32",flags));
        Require31(poll(10,10.25,10.18,true)==10.18 && poll(10,10.25,10.18,false)==10.25 &&
                  poll(10,10.25,0,true)==10.25 && poll(10,10.12,10.18,true)==10.12,"poll");
        Require31(wait(10.2,10.18,.25)==0 && wait(10,11,.05)==.05,"wait clamp");
        for(int i=0;i<100000;i++){
            double t=i*.013,confirm=t+.18;
            double now=t+(i%180)*.001;
            double due=poll(t,t+.25,confirm,true);
            Require31(Math.Abs(now+wait(now,due,.25)-confirm)<1e-9,"deadline drift");
        }
        Console.WriteLine("PASS RC32 100000 simulated early wakes retained the 180 ms confirmation deadline");
    }
}
