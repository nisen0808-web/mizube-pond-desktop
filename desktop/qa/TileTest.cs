// Build against the shipping binary. Offscreen render targets only.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

class TileTest {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static object Get(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
    static bool Flag(object o,string n){return (bool)o.GetType().GetProperty(n,F).GetValue(o,null);}
    static object Call(object o,string n){return o.GetType().GetMethod(n,F).Invoke(o,null);}
    static void Require(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);}
    static Renderer Create(){
        return (Renderer)Activator.CreateInstance(typeof(Renderer),F,null,
            new object[]{IntPtr.Zero,7680,2160,false,null,true},null);
    }
    static readonly double[] times={4.9,65.2,81.1,153.45,209.1,227.45,382.1,818.5,1799.9};
    static string[] Frames(Renderer r){
        byte[] pixels=null;
        var hashes=new string[times.Length];
        using(var sha=SHA256.Create()){
            for(int i=0;i<times.Length;i++){
                r.Draw(times[i],times[i],false);
                pixels=r.Capture(pixels);
                hashes[i]=Convert.ToBase64String(sha.ComputeHash(pixels));
            }
        }
        return hashes;
    }
    static void Match(Renderer r,string[] reference,string stage){
        var frames=Frames(r);
        for(int i=0;i<times.Length;i++)
            if(reference[i]!=frames[i])throw new Exception("Frame mismatch at "+times[i]);
        Require(true,stage+": "+frames.Length+" full 7680x2160 frame hashes match");
    }
    static void Restore(Renderer r){
        var timer=Stopwatch.StartNew();
        while(!(bool)Call(r,"Refill")){
            var bank=Get(r,"tiles");
            if(bank!=null && ((long)Get(bank,"reserved")>152L*1024*1024 ||
                ((System.Collections.IList)Get(bank,"active")).Count>Math.Min(4,Environment.ProcessorCount)))
                throw new Exception("Decode window exceeded");
            if(!Flag(r,"Pooled") || timer.Elapsed.TotalSeconds>60)throw new Exception("Incomplete refill");
            Thread.Sleep(4);
        }
        Require(!Flag(r,"Parked") && Flag(r,"DeviceHealthy") &&
            (long)Get(Get(r,"tiles"),"reserved")==0 && (int)Get(Get(r,"tiles"),"loaded")==61,
            "complete healthy refill and no outstanding pixel reservations");
    }
    static unsafe int FailMap(IntPtr c,IntPtr t,int n,IntPtr a,IntPtr b,IntPtr p,int k,int* flags,int* offsets,int* counts,int o){
        return unchecked((int)0x80004005);
    }
    static void Run(bool required){
        string[] reference;
        using(var normal=new Renderer(IntPtr.Zero,7680,2160))reference=Frames(normal);
        using(var r=Create()){
            if(!Flag(r,"Pooled")){
                if(required)throw new Exception("Tile support required for this test");
                Match(r,reference,"ordinary fallback");
                Console.WriteLine("SKIP tile-specific checks: no compatible pool");
                return;
            }
            Match(r,reference,"initial");
            Call(r,"DropPool");
            Require(!Flag(r,"Parked") && Flag(r,"Pooled"),"accidental drop while playing ignored");
            var device=Get(r,"device");
            Call(r,"Park");
            bool refused=false;
            try{r.Draw(2,false);}catch(InvalidOperationException){refused=true;}
            Require(refused && Flag(r,"Parked") && !Flag(r,"PoolLoading"),"unmapped scene never drawn");
            Restore(r);Match(r,reference,"restored");
            Call(r,"Park");
            for(int i=0;i<3;i++){
                var timer=Stopwatch.StartNew();
                while(!Flag(r,"PoolLoading")){
                    if((bool)Call(r,"Refill") || timer.Elapsed.TotalSeconds>30)throw new Exception("cannot queue");
                    Thread.Sleep(2);
                }
                Require(Flag(r,"Parked"),"async work queued");
                Thread.Sleep(i*65);
                Require(!(bool)Call(r,"Refill"),"partial refill remains hidden");
                Call(r,"DropPool");
                Require(Flag(r,"Parked") && !Flag(r,"PoolLoading"),"cancel during decode");
            }
            Restore(r);
            Require(device.Equals(Get(r,"device")),"same D3D device");
            Match(r,reference,"after interruptions");
            Call(r,"Park");
            var queue=(System.Collections.IList)Get(Get(r,"tiles"),"order");
            var fault=queue[4];
            fault.GetType().GetField("file",F).SetValue(fault,"missing-for-decoder-test.png");
            var timeout=Stopwatch.StartNew();
            while(Flag(r,"Pooled")){
                if((bool)Call(r,"Refill") || timeout.Elapsed.TotalSeconds>30)throw new Exception("decode failure missed");
                Thread.Sleep(3);
            }
            Require(Flag(r,"Parked") && Flag(r,"DeviceHealthy"),"failed queued decode releases the pool");
        }
        // Reset only this isolated test process to inject a separate failure.
        typeof(Renderer).GetField("disableTiles",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,false);
        using(var r=Create()){
            Call(r,"Park");
            var bank=Get(r,"tiles");var map=bank.GetType().GetField("map",F);
            map.SetValue(bank,Delegate.CreateDelegate(map.FieldType,typeof(TileTest).GetMethod("FailMap",BindingFlags.Static|BindingFlags.NonPublic)));
            Require(!(bool)Call(r,"Refill") && !Flag(r,"Pooled") && Flag(r,"Parked") &&
                Flag(r,"DeviceHealthy"),"map failure keeps a valid parked presentation target");
        }
        using(var r=Create())Require(!Flag(r,"Pooled"),"map failure falls back on following load");
    }
    [STAThread] static int Main(string[] args){
        try{Run(Array.IndexOf(args,"--required")>=0);return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
