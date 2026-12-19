// This second entry point is compiled only for QA, from the same src and
// embedded images as Mizube.exe. It never creates a desktop or changes settings.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    static readonly Assembly Images=typeof(Renderer).Assembly;
    static readonly List<string> Pngs=new List<string>();
    static readonly Dictionary<string,string> Reference=new Dictionary<string,string>();
    static readonly int OwnerThread=Thread.CurrentThread.ManagedThreadId;
    static object Field(object o,string name){
        return o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(o);
    }
    static void Require11(bool value,string reason){if(!value)throw new Exception(reason);}
    static void Clean11(TileScene q){
        Require11(((IList)Field(q,"active")).Count==0 && (long)Field(q,"reserved")==0 &&
            Field(q,"draining")==null,"unfinished work after constructor");
        foreach(var slot in (IList)Field(q,"order"))Require11(Field(slot,"task")==null,"pending slot");
    }
    static string PixelHash(Decoded image,int startRow=0){
        var p=image.data;
        byte[] row=new byte[checked(4*p.Width)];
        using(var hash=SHA256.Create()){
            for(int y=startRow;y<p.Height;y++){
                Marshal.Copy(IntPtr.Add(p.Scan0,y*p.Stride),row,0,row.Length);
                hash.TransformBlock(row,0,row.Length,row,0);
            }
            hash.TransformFinalBlock(row,0,0);
            return p.Width+"x"+(p.Height-startRow)+":"+Convert.ToBase64String(hash.Hash);
        }
    }
    // Make only the first open ineligible for zero-copy input. A correct
    // fallback must reopen the resource for the normal GDI+ path.
    sealed class RetrySource : Assembly {
        public int Opens;
        public override Stream GetManifestResourceStream(string name){
            if(++Opens==1)return new MemoryStream();
            return Images.GetManifestResourceStream(name);
        }
    }
    static void DecoderChecks(){
        System.Drawing.Imaging.BitmapData data;
        Require11(!NativePng.TryRead(null,out data) && data==null,"invalid source accepted");
        using(var input=Images.GetManifestResourceStream("matte.png") as UnmanagedMemoryStream){
            if(input!=null){
                input.Position=1;
                Require11(!NativePng.TryRead(input,out data) && data==null,"offset stream accepted");
            }
        }
        foreach(var id in new[]{"railpivot","matte"}){
            var source=new RetrySource();
            using(var d=new Decoded()){
                d.ReadImage(source,id+".png",false);
                Require11(source.Opens==2 && (IntPtr)Field(d,"transfer")==IntPtr.Zero &&
                    PixelHash(d)==Reference[id],"fallback differs "+id);
            }
        }
        foreach(var file in new[]{"plate.png","matte.png"}){
            string expected;
            using(var full=new Decoded()){
                full.ReadImage(Images,file,false);
                expected=PixelHash(full,512);
            }
            using(var tail=new Decoded()){
                tail.ReadImage(Images,file,false,512);
                bool wic=tail.originY==512;
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--require-wic")>=0)
                    Require11(wic,"expected WIC region "+file);
                Require11(tail.data.Width==7680 && tail.data.Height==(wic?1648:2160) &&
                    PixelHash(tail,512-tail.originY)==expected,"decoded suffix mismatch "+file);
                Console.WriteLine("PASS {0} sourceY={1} pixelBytes={2} visible rows match",file,
                    tail.originY,(long)Math.Abs(tail.data.Stride)*tail.data.Height);
            }
            using(var retry=new Decoded()){
                var src=new RetrySource();
                retry.ReadImage(src,file,false,512);
                Require11(src.Opens==2 && retry.originY==0 && retry.data.Height==2160 &&
                    PixelHash(retry,512)==expected,"region fallback "+file);
            }
        }
        var image=new Decoded();
        try{
            image.ReadImage(Images,"railpivot.png",false);
            Require11(PixelHash(image)==Reference[image.id],"STA decode differs");
        }finally{image.Dispose();}
        Require11((IntPtr)Field(image,"transfer")==IntPtr.Zero,"stale owner after disposal");
        Console.WriteLine("PASS offset rejection, RGB and RGBA fallback, STA decode and ownership release");
    }
    // Observe exactly what D3D receives, including source offsets, partial
    // last bands, a padded row and a negative GDI+ stride. No GPU required.
    static void RowChecks(){
        int queued=0,expected=0,copies=0,flushes=0;
        foreach(var test in new[]{new[]{7680,2160,30720},new[]{17,1,72},new[]{201,3,-812},
                                 new[]{512,256,2048},new[]{513,256,2064},new[]{1,1,4},
                                 new[]{7680,2160,30720,512},new[]{17,3,72,1},new[]{17,3,-72,1},
                                 new[]{7680,2160,30720,512,256,7552,640},
                                 new[]{7680,2160,30720,512,128,256,640},
                                 new[]{7680,2160,30736,2048,7552,7680,2160},
                                 new[]{7680,2160,30720,255,4096,4225,384},
                                 new[]{513,257,2064,128,128,513,257},new[]{513,257,-2064,128,128,513,257},
                                 new[]{7680,2160,30720,512,0,7680,2160,512},
                                 new[]{7680,2160,30720,2048,7552,7680,2160,512},
                                 new[]{513,257,-2064,128,128,513,257,128}}){
            int w=test[0],h=test[1],stride=test[2],start=test.Length>=4?test[3]:0,next=start;
            bool tile=test.Length>=7;
            int originY=test.Length==8?test[7]:0,decodedRows=h-originY;
            int left=tile?test[4]:0,right=tile?test[5]:w,end=tile?test[6]:h;
            int band=tile?TileBand:BandBytes,batch=tile?TileBatch:BatchBytes,prior=copies;
            queued=expected=0;
            IP first=Marshal.AllocHGlobal(Math.Abs(stride)*decodedRows);
            try{
                var image=new System.Drawing.Imaging.BitmapData{Width=w,Height=decodedRows,Stride=stride,
                    Scan0=stride<0?IP.Add(first,(1-decodedRows)*stride):first};
                Update copy=delegate(IP ctx,IP dst,int level,IP bounds,void* src,uint pitch,uint depth){
                    int* b=(int*)bounds;
                    int bottom=b==null?h:b[4];
                    Require11(ctx==(IP)1 && dst==(IP)2 && level==0 && depth==0,"copy target");
                    Require11(b==null?next==0 && !tile:b[0]==left && b[1]==next && b[2]==0 &&
                        b[3]==right && b[5]==1,"destination offset");
                    Require11((IP)src==IP.Add(image.Scan0,(next-originY)*stride+left*4) &&
                        pitch==(stride<0?w*4:stride),"source offset or pitch");
                    long span=(bottom-next-1)*(long)pitch+(right-left)*4;
                    Require11(bottom>next && bottom<=end && (bottom-next)*(tile?(right-left)*4:(long)pitch)<=band &&
                        (long)src>=first.ToInt64() && (long)src+span<=first.ToInt64()+Math.Abs(stride)*(long)decodedRows &&
                        (stride>0 || bottom-next==1),"band overrun");
                    expected+=(bottom-next)*(right-left)*4;
                    Require11(expected<batch+band,"missing flush");
                    next=bottom;copies++;
                };
                UploadRows((IP)1,(IP)2,image,copy,ctx=>{
                    Require11(ctx==(IP)1 && expected>=batch,"wrong flush");
                    expected=0;flushes++;
                },ref queued,start,left,right,end,tile,originY);
                if(originY>0){
                    bool rejected=false;
                    try{UploadRows((IP)1,(IP)2,image,copy,null,ref queued,originY-1,originY:originY);}
                    catch(InvalidDataException){rejected=true;}
                    Require11(rejected,"accepted row before decoded origin");
                }
                Require11(next==end && expected==queued && queued<batch,"incomplete texture");
                if(tile && stride>0 && right-left==128 && end-start<=128)
                    Require11(copies==prior+1,"128-wide tile not uploaded as one band");
            }finally{Marshal.FreeHGlobal(first);}
        }
        Require11(flushes!=0,"missing batches");
        Console.WriteLine("PASS 18 upload layouts including skipped rows, sparse boxes and negative stride, {0} copies, {1} batch flushes",copies,flushes);
    }
    static void UniformEdges(){
        // One full page, two partial edges and a 1x1 bottom corner.
        // Poison the padding and flip the logical row index for negative stride.
        const int pitch=528,size=129;
        var bytes=new byte[pitch*size];
        fixed(byte* p=bytes){
            foreach(int stride in new[]{pitch,-pitch}){
                for(int i=0;i<bytes.Length;i++)p[i]=0xa5;
                byte* start=p+(stride<0?(size-1)*pitch:0);
                for(int y=0;y<size;y++){
                    uint* row=(uint*)(start+y*stride);
                    for(int x=0;x<size;x++)
                        row[x]=x==128 && y==128 ? 0xffff0000u :
                               x==128 || y==128 ? 0xff000000u : 0u;
                }
                var data=new System.Drawing.Imaging.BitmapData{Width=size,Height=size,
                    Stride=stride,Scan0=(IP)start};
                TileScene.CheckUniform("ZKKR",0,data);
                start[128*stride+512]=1;
                bool rejected=false;
                try{TileScene.CheckUniform("ZKKR",0,data);}
                catch(UniformMismatchException){rejected=true;}
                Require11(rejected,"missed last pixel");
                rejected=false;
                try{TileScene.CheckUniform("ZKK",0,data);}
                catch(UniformMismatchException){rejected=true;}
                Require11(rejected,"truncated grid accepted");
                data.Stride=4;
                rejected=false;
                try{TileScene.CheckUniform("ZKKR",0,data);}
                catch(InvalidDataException){rejected=true;}
                Require11(rejected,"bad bitmap confused with stale index");
            }
        }
        Console.WriteLine("PASS uniform edges, both stride signs, final pixel, truncated grid and bad pitch");
    }
    // Same batch size and decode method as RC10 original-mode startup.
    static long Batches(bool hash,out long peak,Action<Decoded,bool> upload=null){
        peak=0;
        int n=Math.Min(3,Environment.ProcessorCount);
        var clock=Stopwatch.StartNew();
        for(int start=0;start<Pngs.Count;start+=n){
            var images=new Decoded[Math.Min(n,Pngs.Count-start)];
            try{
                Parallel.For(0,images.Length,i=>{
                    var image=images[i]=new Decoded();
                    image.Read(Images,Pngs[start+i],false);
                });
                long bytes=0;
                foreach(var d in images){
                    bytes+=4L*d.data.Width*d.data.Height;
                    if(hash)Reference.Add(d.id,PixelHash(d));
                    if(upload!=null)upload(d,true);
                }
                peak=Math.Max(peak,bytes);
            }finally{foreach(var d in images)if(d!=null)d.Dispose();}
        }
        return clock.ElapsedMilliseconds;
    }
    static long Pipeline(TileScene q,bool hash,out long peak){
        long max=0;
        int native=0;
        var seen=new HashSet<string>();
        var clock=Stopwatch.StartNew();
        q.LoadFirst((d,initial)=>{
            Require11(initial && Thread.CurrentThread.ManagedThreadId==OwnerThread,"wrong upload thread");
            long bytes=(long)Field(q,"reserved");
            var jobs=(IList)Field(q,"active");
            long actual=4L*d.data.Width*d.data.Height;
            foreach(var slot in jobs)actual+=(long)Field(slot,"bytes");
            Require11(bytes==actual && bytes<=96L*1024*1024,"invalid initial budget");
            Require11(jobs.Count+1<=Math.Min(4,Environment.ProcessorCount),"too many bitmaps");
            max=Math.Max(max,bytes);
            Require11(seen.Add(d.id),"duplicate texture "+d.id);
            if((IntPtr)Field(d,"transfer")!=IntPtr.Zero)native++;
            if(hash){
                Require11(Reference[d.id]==PixelHash(d),"pixel mismatch "+d.id);
                // Check the build-time GDI+ index against production decoder pixels even on WARP-only CI.
                string cells=UniformTiles.Lookup(d.id+".png",d.data.Width,d.data.Height);
                if(cells!=null)TileScene.CheckUniform(cells,d.id=="matte"?240:0,d.data);
            }
        },null);
        clock.Stop();
        Clean11(q);
        Require11(seen.Count==60,"incomplete image set");
        if(hash){
            Console.WriteLine("WIC buffers={0}, GDI+ fallback={1}",native,seen.Count-native);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--require-wic")>=0)
                Require11(native==seen.Count,"expected native decode");
        }
        peak=max;
        return clock.ElapsedMilliseconds;
    }
    static void Failures(TileScene q){
        foreach(int stopAt in new int[]{0,1,7,60}){
            bool stopped=false;
            int count=0;
            try{q.LoadFirst((d,first)=>count++,()=>count==stopAt);}
            catch(OperationCanceledException){stopped=true;}
            Require11(stopped && count==stopAt,"missed cancel "+stopAt);
            Clean11(q);
        }
        int total=0;
        bool threw=false;
        try{q.LoadFirst((d,first)=>{if(++total==5)throw new InvalidOperationException("mock view failure");},null);}
        catch(InvalidOperationException e){threw=e.Message=="mock view failure";}
        Require11(threw && total==5,"missing failed upload");
        Clean11(q);
        var bad=((IList)Field(q,"order"))[3];
        var field=bad.GetType().GetField("file");
        var file=(string)field.GetValue(bad);
        bool caught=false;
        try{
            field.SetValue(bad,"missing-test-resource.png");
            q.LoadFirst((d,first)=>{},null);
        }catch(InvalidDataException){caught=true;}
        finally{field.SetValue(bad,file);}
        Require11(caught,"missing resource not detected");
        Clean11(q);
        long peak;
        Pipeline(q,true,out peak);
        Console.WriteLine("PASS cancel 0/1/7/60, view failure, missing PNG, clean drain and 60 identical images on retry");
    }
    static string[] Sample11(Renderer r){
        double[] times={4.9,65.2,153.45,382.1};
        var frames=new string[times.Length];
        byte[] pixels=null;
        using(var sha=SHA256.Create()){
            for(int i=0;i<times.Length;i++){
                r.Draw(times[i],times[i],false);
                pixels=r.Capture(pixels);
                frames[i]=Convert.ToBase64String(sha.ComputeHash(pixels));
            }
        }
        return frames;
    }
    static void TestSoftware11(){
        ForceSoftware=true;
        using(var r=new Renderer(IntPtr.Zero,1920,540,false,null,true)){
            Require11(r.Software && !r.Pooled && r.textures.Count==60,"WARP must stay on ordinary textures");
            Console.WriteLine("PASS WARP requested pooling and correctly stayed on the ordinary path");
            var reference=Sample11(r);
            using(var queue=new TileScene(r,Pngs)){
                Require11(queue.Plan(null),"plan");
                queue.LoadFirst((d,first)=>{
                    var view=r.Upload(d.data);
                    Marshal.Release(r.textures[d.id]);
                    r.textures[d.id]=view;
                },null);
                r.last=Nil;
                r.BindScene();
                var result=Sample11(r);
                for(int i=0;i<result.Length;i++)Require11(reference[i]==result[i],"WARP frame "+i);
                Console.WriteLine("PASS WARP: four complete 1920x540 frame hashes match after ordered upload");
            }
            // Controlled diagnostic only. WARP can expose the interface yet
            // render tiled textures differently. Check old vs new with the
            // same map type, separately from the mandatory ordinary comparison.
            string[] legacy;
            using(var old=new TileScene(r,Pngs)){
                if(!old.Initialize(null)){
                    Console.WriteLine("SKIP forced tiled WARP: not exposed by the runner");
                    return;
                }
                foreach(var view in r.textures.Values)Marshal.Release(view);
                r.textures.Clear();r.last=Nil;
                long peak;
                Batches(false,out peak,old.Upload);
                r.BindScene();
                legacy=Sample11(r);
                int mismatch=0;
                for(int i=0;i<legacy.Length;i++)if(reference[i]!=legacy[i])mismatch++;
                Console.WriteLine("DIAGNOSTIC forced tiled WARP vs ordinary using RC10 batches: {0} of 4 differ",mismatch);
            }
            using(var probe=new TileScene(r,Pngs)){
                Require11(probe.Initialize(null),"tiled capability changed");
                foreach(var view in r.textures.Values)Marshal.Release(view);
                r.textures.Clear();
                r.last=Nil;
                probe.LoadFirst(probe.Upload,null);
                r.BindScene();
                var tiled=Sample11(r);
                for(int i=0;i<tiled.Length;i++)Require11(legacy[i]==tiled[i],"tiled WARP frame "+i);
                probe.Park();
                var timeout=Stopwatch.StartNew();
                while(!probe.Fill()){
                    Require11(timeout.Elapsed.TotalSeconds<90,"refill timeout");
                    Thread.Sleep(2);
                }
                r.BindScene();
                var awake=Sample11(r);
                for(int i=0;i<awake.Length;i++)Require11(legacy[i]==awake[i],"WARP wake "+i);
                Console.WriteLine("PASS forced tiled WARP: four initial and four restored frames match RC10 tiled batches");
            }
        }
    }
    [STAThread] public static int Main(){
        try{
            foreach(string s in Images.GetManifestResourceNames())
                if(s!="SaverPreview.png" && s.EndsWith(".png",StringComparison.Ordinal))Pngs.Add(s);
            Require11(Pngs.Count==60 && !Pngs.Contains("gsky.png"),"resource list");
            long oldPeak,newPeak;
            Batches(true,out oldPeak);
            RowChecks();
            UniformEdges();
            DecoderChecks();
            using(var q=new TileScene(null,Pngs)){
                Require11(q.Plan(null),"plan");
                Pipeline(q,true,out newPeak);
                Console.WriteLine("PASS 60 pixel hashes, processors={0}, batch raw bytes={1}, queued raw bytes={2}",
                    Environment.ProcessorCount,oldPeak,newPeak);
                Failures(q);
                // Interleave both paths, excluding pixel hashing, I/O and D3D uploads.
                for(int n=0;n<6;n++){
                    long a,b;
                    if(n%2==0){a=Batches(false,out oldPeak);b=Pipeline(q,false,out newPeak);}
                    else{b=Pipeline(q,false,out newPeak);a=Batches(false,out oldPeak);}
                    Console.WriteLine("DECODE pair={0} oldMs={1} newMs={2} oldBytes={3} newBytes={4}",n+1,a,b,oldPeak,newPeak);
                }
            }
            TestSoftware11();
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
