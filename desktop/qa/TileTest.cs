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
    static readonly double[] times={4.9,44,65.2,81.1,150.05,153.45,209.1,227.45,230.95,382.1,818.5,1799.9};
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
        Require(true,stage+": "+frames.Length+" full frame hashes match");
    }
    static void Restore(Renderer r){
        var timer=Stopwatch.StartNew();
        while(!(bool)Call(r,"Refill")){
            var bank=Get(r,"tiles");
            if(bank!=null && ((long)Get(bank,"reserved")>140L*1024*1024 ||
                ((System.Collections.IList)Get(bank,"active")).Count>Math.Min(4,Environment.ProcessorCount)))
                throw new Exception("Decode window exceeded");
            if(!Flag(r,"Pooled") || timer.Elapsed.TotalSeconds>60)throw new Exception("Incomplete refill");
            Thread.Sleep(4);
        }
        Require(!Flag(r,"Parked") && Flag(r,"DeviceHealthy") &&
            (long)Get(Get(r,"tiles"),"reserved")==0 && (int)Get(Get(r,"tiles"),"loaded")==60,
            "complete healthy refill and no outstanding pixel reservations");
    }
    static unsafe int FailMap(IntPtr c,IntPtr t,int n,IntPtr a,IntPtr b,IntPtr p,int k,int* flags,int* offsets,int* counts,int o){
        return unchecked((int)0x80004005);
    }
    static void CheckNative(Renderer r){
        var images=(System.Collections.IDictionary)Get(Get(r,"tiles"),"images");
        int trimmed=0,saved=0,total=0;
        var backing=new System.Collections.Generic.HashSet<int>();
        foreach(System.Collections.DictionaryEntry p in images){
            int want=0;
            switch((string)p.Key){
                case "matte":case "house25down":case "house25east":want=1;break;
                case "branch250":case "branch251":case "perch25":want=2;break;
                case "desk27type":want=3;break;
                case "train0":case "train1":case "train2":case "train3":
                case "mirror0":case "mirror1":case "mirror2":case "mirror3":want=1;break;
                case "field0":case "field1":case "field2":
                case "gcan0":case "gcan1":case "gcan2":case "gcan3":
                case "gcan4":case "gcan5":case "gcan6":want=2;break;
                case "skyline":case "atmos":case "horizon":case "banks":case "scuds":case "fuji":want=3;break;
                case "plate":want=5;break;
            }
            if((int)Get(p.Value,"levels")!=want)throw new Exception("Unexpected mip policy "+p.Key);
            int skip=(int)Get(p.Value,"skip"),offset=(int)Get(p.Value,"offset"),count=(int)Get(p.Value,"count");
            if(skip!=0 && (skip!=240 || ((string)p.Key!="matte" && (string)p.Key!="plate")))
                throw new Exception("Unexpected first-row skip on "+p.Key);
            total+=count;
            if(skip!=0)saved+=skip-1;
            for(int j=0;j<count-skip+(skip==0?0:1);j++)
                if(!backing.Add(offset+j))throw new Exception("Overlapping physical tiles");
            if(want>0)trimmed++;
        }
        int tiles=(int)Get(Get(r,"tiles"),"tiles");
        Require(tiles==total-saved && backing.Count==tiles && backing.Contains(0) && backing.Contains(tiles-1),
            "non-overlapping backing, saved "+saved+" tiles");
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--require-trim")>=0)
            Require(saved==478,"both native top bands share padding tiles");
        Require(trimmed==32 && images.Count==60 && !images.Contains("gsky"),"32 bounded sheets, all other chains intact");
    }
    static void CheckResize(string[] reference){
        string[] small;
        using(var normal=new Renderer(IntPtr.Zero,1920,540))small=Frames(normal);
        // Exercise the actual 4x4 preparation used on the replacement worker.
        var t=typeof(Renderer).Assembly.GetType("RendererChange");
        var change=Activator.CreateInstance(t,true);
        t.GetField("PreferTiles",F).SetValue(change,true);
        t.GetField("working",F).SetValue(change,true);
        t.GetMethod("Prepare",F).Invoke(change,new object[]{0,false,true,7680,2160});
        using(var r=(Renderer)Get(change,"ready")){
            Require(r!=null && Flag(r,"Pooled"),"replacement prepared offscreen");
            CheckNative(r);
            var bank=Get(r,"tiles");
            int before=(int)Get(bank,"tiles");
            r.Resize(7680,2160);
            Require(Object.ReferenceEquals(bank,Get(r,"tiles")),"attach retains the native pool");
            Match(r,reference,"7680x2160 from scratch target");
            r.Resize(1920,540);
            var full=Get(r,"tiles");
            int after=(int)Get(full,"tiles");
            foreach(object image in ((System.Collections.IDictionary)Get(full,"images")).Values)
                if((int)Get(image,"skip")!=0)throw new Exception("Skipped rows after resize");
            Require(!(bool)Get(r,"nativeTiles") && after>before,
                "full mip storage restored, 64KiB tiles "+before+" -> "+after);
            Match(r,small,"1920x540 after shrink");
            Call(r,"Park");Restore(r);
            Match(r,small,"1920x540 after refill");
            r.Resize(7680,2160);
            Require(Object.ReferenceEquals(full,Get(r,"tiles")),"size changes do not churn full pools");
            Match(r,reference,"7680x2160 after return");
        }
    }
    static void AwaitBoundary(Renderer r){
        var timer=Stopwatch.StartNew();
        while(!Flag(r,"CheckBeforeMap")){
            if((bool)Call(r,"Refill") || timer.Elapsed.TotalSeconds>30 ||
               (IntPtr)Get(Get(r,"tiles"),"storage")!=IntPtr.Zero)
                throw new Exception("pool allocated before visibility check");
            Thread.Sleep(2);
        }
        if(!Flag(r,"PoolLoading") || !Flag(r,"Parked"))throw new Exception("wrong pending state");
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
            CheckNative(r);
            Match(r,reference,"initial");
            Call(r,"DropPool");
            Require(!Flag(r,"Parked") && Flag(r,"Pooled"),"accidental drop while playing ignored");
            var device=Get(r,"device");
            Call(r,"Park");
            bool refused=false;
            try{r.Draw(2,false);}catch(InvalidOperationException){refused=true;}
            Require(refused && Flag(r,"Parked") && !Flag(r,"PoolLoading"),"unmapped scene never drawn");
            for(int i=0;i<16;i++){
                AwaitBoundary(r);
                Call(r,"DropPool");
                if(Flag(r,"CheckBeforeMap") || Flag(r,"PoolLoading") || !Flag(r,"Parked"))
                    throw new Exception("pending upload retained");
            }
            Require(true,"16 pre-upload cancellations without a backing pool");
            Restore(r);Match(r,reference,"restored");
            Call(r,"Park");
            for(int i=0;i<3;i++){
                AwaitBoundary(r);
                Require(!(bool)Call(r,"Refill") && (IntPtr)Get(Get(r,"tiles"),"storage")!=IntPtr.Zero,
                    "pool allocated after visibility check");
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
        CheckResize(reference);
        using(var r=Create()){
            Call(r,"Park");
            var bank=Get(r,"tiles");var map=bank.GetType().GetField("map",F);
            AwaitBoundary(r);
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
