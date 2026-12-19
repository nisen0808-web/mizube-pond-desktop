using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

// Test harness only. The production device selection is unchanged.
public sealed unsafe partial class Renderer {
    static int samples31;
    static void Render31(Renderer r,StreamWriter file,SHA256 hash,int w,int h,bool fit,bool cached,params double[] times){
        Panorama=fit;
        r.Resize(w,h);
        byte[] data=null;
        foreach(double t in times){
            r.Draw(t,t,false);
            if(cached!=(r.skyView!=Nil))throw new Exception("Unexpected sky path");
            data=r.Capture(data);
            if(data.Length!=w*h*4)throw new Exception("Readback size");
            string sig=BitConverter.ToString(hash.ComputeHash(data)).Replace("-","");
            string entry=String.Format(CultureInfo.InvariantCulture,"{0}x{1} fit={2} cache={3} t={4:R} {5}",w,h,fit,cached,t,sig);
            file.WriteLine(entry);
            Console.WriteLine("RC32 frame "+entry);
            samples31++;
        }
    }
#if RC31
    static void Require31(bool ok,string detail){if(!ok)throw new Exception(detail);}
    static void Budget31(){
        var a=Assembly.GetExecutingAssembly();
        var names=new List<string>();
        foreach(var n in a.GetManifestResourceNames())
            if(n!="SaverPreview.png" && n.EndsWith(".png",StringComparison.Ordinal))names.Add(n);
        var sizes=RawSizes31(a,names,null);
        Require31(sizes.Length>10,"No assets");
        int[] workers={1,2,3};
        foreach(int workers31 in workers){
            long oldPeak=0,newPeak=0;
            int batches=0;
            for(int start=0;start<sizes.Length;start+=workers31){
                long bytes=0;
                for(int i=start;i<Math.Min(start+workers31,sizes.Length);i++)bytes+=sizes[i];
                oldPeak=Math.Max(oldPeak,bytes);
            }
            for(int start=0;start<sizes.Length;){
                int n=BatchCount31(sizes,start,workers31);
                Require31(n>=1 && n<=workers31 && start+n<=sizes.Length,"Batch size");
                long bytes=0;
                for(int i=start;i<start+n;i++)bytes+=sizes[i];
                Require31(bytes<=DecodeBudget31 || n==1,"Batch budget");
                newPeak=Math.Max(newPeak,bytes);
                batches++;
                start+=n;
            }
            Console.WriteLine("PASS RC31 raw BGRA planes only, sheets={0} workers={1} oldPeak={2} newPeak={3} batches={4}",names.Count,workers31,oldPeak,newPeak,batches);
        }
        long mb=1024*1024;
        long[] fake={81*mb,40*mb,40*mb,1};
        Require31(BatchCount31(fake,0,3)==1 && BatchCount31(fake,1,3)==2 && BatchCount31(fake,3,3)==1,"Boundary");
        try{Plane31(new byte[24]);throw new Exception("Bad PNG accepted");}catch(InvalidDataException){}
        try{RawSizes31(a,names,delegate{return true;});throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}
    }
    static void Policy31(){
        int active=0,deep=0;
        int[] caps={0,24,30,48,60,90,120,240};
        for(int tick=0;tick<900*120;tick++){
            double t=tick/120.0;
            bool train=At(t).active;
            if(train)active++;
            foreach(int cap in caps){
                int old=PlaybackCap(t,cap),next=QuietCap31(t,cap,true,120);
                Require31(QuietCap31(t,cap,true,60)==old && QuietCap31(t,cap,false,144)==old,"Mode changed");
                if(train || (cap!=0 && cap<=60) || old!=60)Require31(next==old,"Changed event or limit");
                if(next!=old)Require31(old==60 && next==48 && !train,"Unexpected reduction");
                if(train)Require31(next==cap,"Train throttled");
                if(cap==120 && old!=next)deep++;
            }
        }
        Require31(deep>0 && active==132*120,"Timeline");
        Console.WriteLine("PASS RC31 timeline samples=108000 caps=8 activeTrain={0} deepQuiet={1}",active,deep);
        Host.SampleCadence31();
        using(var stop=new ManualResetEvent(false)){
            var worker=new Thread(new ThreadStart(delegate{Thread.Sleep(25);stop.Set();}));
            worker.Start();
            var sw=System.Diagnostics.Stopwatch.StartNew();
            while(!stop.WaitOne(0) && sw.ElapsedMilliseconds<3000)
                Require31(SaverRest26.WaitIdle31(stop,2000),"Wait failed");
            sw.Stop();worker.Join();
            Require31(sw.ElapsedMilliseconds<1800 && stop.WaitOne(0),"Stop signal");
            Console.WriteLine("PASS RC31 stop wake ms={0}",sw.ElapsedMilliseconds);
        }
        Require31(!SaverRest26.WaitIdle31(null,1),"Missing event");
    }
#endif
    [STAThread] public static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
#if RC31
        Budget31();
        Policy31();
#endif
        ForceSoftware=true;
        using(var hash=SHA256.Create())
        using(var file=new StreamWriter(args[0],false)){
            foreach(bool cached in new bool[]{false,true}){
                EfficientGraphics=cached;
                Panorama=false;
                using(var r=new Renderer(IntPtr.Zero,7680,2160,false,null,false)){
                    if(!r.Software)throw new Exception("Expected WARP");
                    // Opt into hardware shader selection on the same offscreen
                    // WARP device. No swapchain and no real GPU timing claims.
                    if(cached)r.Software=false;
                    try{
#if RC32
                        r.InspectNative32(cached);
#endif
                        Render31(r,file,hash,7680,2160,false,cached,7,65.2,82.3,153.45,228.1);
                        r.DetachWindow();
#if RC32
                        r.CheckDetached32();
#endif
                        Render31(r,file,hash,7680,2160,false,cached,228.1);
                        Render31(r,file,hash,1920,540,false,cached,0,4.9,23,65.2,82.3,153.45,228.1,382.1,899.98,1799.9);
#if RC32
                        r.CheckFull32();
#endif
                        Render31(r,file,hash,1920,1080,true,cached,7,153.45);
                        Render31(r,file,hash,1920,1080,false,cached,7,153.45);
                        Render31(r,file,hash,2181,509,true,cached,82.3);
                        Render31(r,file,hash,7680,2160,true,cached,7,65.2,82.3,153.45,228.1);
#if RC32
                        r.CheckFull32();
                        if(cached)r.Repeat32(hash);
                        else r.RefillTest32(hash);
#endif
                    }finally{r.Software=true;}
                }
            }
        }
        #if RC32
        Deadlines32();
#endif
        if(samples31!=52)throw new Exception("Sample count");
        Console.WriteLine("PASS RC32 WARP capture {0} samples, 22 native, 2 paths",samples31);
        return 0;
    }
}
#if RC31
public static partial class Host {
    internal static void SampleCadence31(){
        foreach(int hz in new int[]{120,144,165,240}){
            double a=0,b=0;
            for(int i=0;i<108000;i++){
                double t=i/120.0;
                int sync;
                a+=1/Cadence(hz,Renderer.PlaybackCap(t,0),false,out sync)/120;
                b+=1/Cadence(hz,Renderer.QuietCap31(t,0,true,hz),false,out sync)/120;
            }
            if(b>a+.001 || (hz==120 && b>=a))throw new Exception("Cadence regression");
            Console.WriteLine("PASS RC31 simulated 900s even cadence uncapped {0}Hz before={1:F2} after={2:F2}",hz,a,b);
        }
    }
}
#endif
