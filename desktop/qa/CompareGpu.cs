// Framework64 csc /unsafe /optimize+ /platform:x64 qa\CompareGpu.cs
// CompareGpu.exe <baseline Mizube.exe> <candidate Mizube.exe> [ABBA rounds, >=5]
// Each pair uses the same animation samples. Offscreen GPU draw cost only:
// no real-time limiter, HWND, Present, screen capture or changes to preferences.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using IP=System.IntPtr;

unsafe class CompareGpu {
    const int Width=7680,Height=2160,Frames=120;
    static readonly double[] Starts={7,152,47,392};
    static readonly string[] Names={"first","express","quiet","shake","all"};
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    delegate int GetAdapter(IP device,out IP adapter);
    delegate int GetDesc(IP adapter,out AdapterDesc desc);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AdapterDesc {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string name;
        public uint vendor,id,subsystem,revision;
        public UIntPtr vram,system,shared;
        public long luid;
    }
    delegate int CreateQuery(IP device,uint* desc,out IP query);
    delegate void Mark(IP context,IP query);
    delegate int GetData(IP context,IP query,void* data,uint bytes,uint flags);
    delegate void Flush(IP context);
    struct Disjoint {public ulong frequency;public int bad,padding;}
    static T Method<T>(IP target,int slot) where T:class {
        IP address=Marshal.ReadIntPtr(Marshal.ReadIntPtr(target),slot*IP.Size);
        return Marshal.GetDelegateForFunctionPointer(address,typeof(T)) as T;
    }
    static AdapterDesc Adapter(IP device){
        var id=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        IP dxgi=IP.Zero,adapter=IP.Zero;
        try{
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref id,out dxgi));
            Marshal.ThrowExceptionForHR(Method<GetAdapter>(dxgi,7)(dxgi,out adapter));
            AdapterDesc desc;
            Marshal.ThrowExceptionForHR(Method<GetDesc>(adapter,8)(adapter,out desc));
            return desc;
        }finally{
            if(adapter!=IP.Zero)Marshal.Release(adapter);
            if(dxgi!=IP.Zero)Marshal.Release(dxgi);
        }
    }
    sealed class Bench:IDisposable {
        readonly IDisposable renderer;
        readonly Action<double,bool> draw;
        readonly IP context;
        readonly Mark begin,end;
        readonly Flush flush;
        readonly GetData read;
        readonly IP[] queries=new IP[2*Frames+1];
        readonly bool efficient;
        ulong frequency;
        public readonly AdapterDesc adapter;
        public Bench(Assembly assembly,bool cache){
            var type=assembly.GetType("Renderer",true);
            efficient=cache;
            type.GetField("EfficientGraphics").SetValue(null,cache);
            type.GetField("UseBc7").SetValue(null,false);
            renderer=(IDisposable)Activator.CreateInstance(type,IP.Zero,Width,Height);
            try{
                if((bool)type.GetProperty("Software").GetValue(renderer,null))
                    throw new InvalidOperationException("Hardware required, renderer fell back to WARP");
                if((bool)type.GetProperty("UsesEfficientGraphics",Instance).GetValue(renderer,null)!=cache)
                    throw new InvalidOperationException("Unexpected graphics mode");
                IP device=(IP)type.GetField("device",Instance).GetValue(renderer);
                adapter=Adapter(device);
                context=(IP)type.GetField("context",Instance).GetValue(renderer);
                draw=(Action<double,bool>)Delegate.CreateDelegate(typeof(Action<double,bool>),renderer,"Draw");
                begin=Method<Mark>(context,27);end=Method<Mark>(context,28);
                read=Method<GetData>(context,29);flush=Method<Flush>(context,111);
                var create=Method<CreateQuery>(device,24);
                uint* desc=stackalloc uint[2];desc[1]=0;
                for(int i=0;i<queries.Length;i++){
                    desc[0]=i==0?3u:2u; // D3D11_QUERY_TIMESTAMP_DISJOINT, then timestamp pairs
                    Marshal.ThrowExceptionForHR(create(device,desc,out queries[i]));
                }
            }catch{Dispose();throw;}
        }
        public void Dispose(){
            foreach(IP q in queries)if(q!=IP.Zero)Marshal.Release(q);
            renderer.Dispose();
        }
        void Read(int i,void* data,uint size,long deadline){
            for(;;){
                int hr=read(context,queries[i],data,size,1);
                if(hr==0)return;
                Marshal.ThrowExceptionForHR(hr);
                if(Stopwatch.GetTimestamp()>=deadline)throw new TimeoutException("GPU timestamp readback");
                Thread.Sleep(1);
            }
        }
        public double Measure(double start){
            begin(context,queries[0]);
            for(int i=0;i<Frames;i++){
                end(context,queries[1+2*i]);
                draw(start+i/120.0,false);
                end(context,queries[2+2*i]);
            }
            end(context,queries[0]);flush(context);
            // Drain this renderer before starting its partner. Never overlap
            // their command streams or count the CPU readback as draw time.
            long deadline=Stopwatch.GetTimestamp()+10*Stopwatch.Frequency;
            Disjoint clock=new Disjoint();
            Read(0,&clock,(uint)sizeof(Disjoint),deadline);
            if(clock.bad!=0 || clock.frequency==0 || (frequency!=0 && frequency!=clock.frequency))
                throw new InvalidOperationException("Disjoint or unstable GPU clock");
            frequency=clock.frequency;
            ulong ticks=0,previous=0;
            for(int i=0;i<Frames;i++){
                ulong a=0,b=0;
                Read(1+2*i,&a,8,deadline);Read(2+2*i,&b,8,deadline);
                if(b<=a || a<previous)throw new InvalidOperationException("Nonmonotonic GPU timestamps");
                ticks+=b-a;previous=b;
            }
            if(efficient && (IP)renderer.GetType().GetField("skyView",Instance).GetValue(renderer)==IP.Zero)
                throw new InvalidOperationException("Efficient sky cache unavailable");
            return ticks*1000.0/frequency/Frames;
        }
    }
    static double Median(double[] v){
        Array.Sort(v);return .5*(v[(v.Length-1)/2]+v[v.Length/2]);
    }
    static void Report(string name,double[,] a,double[,] b,int column){
        int n=a.GetLength(0),wins=0;
        var saved=new double[n];var baseline=new double[n];var candidate=new double[n];
        for(int i=0;i<n;i++){
            baseline[i]=a[i,column];candidate[i]=b[i,column];
            saved[i]=100*(1-candidate[i]/baseline[i]);
            if(saved[i]>0)wins++;
        }
        Console.WriteLine("{0} median A={1:F4} B={2:F4} ms/frame, paired median reduction={3:F2}%, faster={4}/{5}",
            name,Median(baseline),Median(candidate),Median(saved),wins,n);
    }
    static void Compare(Assembly baseline,Assembly candidate,bool efficient,int rounds){
        using(var a=new Bench(baseline,efficient))
        using(var b=new Bench(candidate,efficient)){
            if(a.adapter.luid!=b.adapter.luid)throw new InvalidOperationException("Different GPU adapters");
            Console.WriteLine("mode={0} hardware={1} warmup={2} frames each",
                efficient?"efficient":"original",a.adapter.name,Starts.Length*Frames);
            foreach(double start in Starts){a.Measure(start);b.Measure(start);}
            int count=Starts.Length;
            var x=new double[rounds,count+1];var y=new double[rounds,count+1];
            for(int i=0;i<rounds;i++){
                for(int j=0;j<count;j++){
                    int k=(i+j)%count;
                    double start=Starts[k];
                    double a1=a.Measure(start),b1=b.Measure(start);
                    double b2=b.Measure(start),a2=a.Measure(start);
                    x[i,k]=(a1+a2)*.5;y[i,k]=(b1+b2)*.5;
                    x[i,count]+=x[i,k]/count;y[i,count]+=y[i,k]/count;
                }
                Console.WriteLine("ABBA {0}: A={1:F4} B={2:F4} ms/frame, reduction={3:F2}%",
                    i+1,x[i,count],y[i,count],100*(1-y[i,count]/x[i,count]));
            }
            for(int k=0;k<=count;k++)Report(Names[k],x,y,k);
        }
    }
    [STAThread] static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        int rounds=5;
        if(args.Length<2 || args.Length>3 || (args.Length==3 && (!int.TryParse(args[2],out rounds) || rounds<5))){
            Console.Error.WriteLine("CompareGpu.exe <baseline.exe> <candidate.exe> [ABBA rounds >= 5]");return 2;
        }
        try{
            // LoadFile keeps the two same-name .NET Framework builds distinct.
            var a=Assembly.LoadFile(Path.GetFullPath(args[0]));
            var b=Assembly.LoadFile(Path.GetFullPath(args[1]));
            if(a==b)throw new ArgumentException("Separate executable paths required");
            Console.WriteLine("A={0} MVID={1}",FileVersionInfo.GetVersionInfo(a.Location).ProductVersion,a.ManifestModule.ModuleVersionId);
            Console.WriteLine("B={0} MVID={1}",FileVersionInfo.GetVersionInfo(b.Location).ProductVersion,b.ManifestModule.ModuleVersionId);
            Console.WriteLine("{0}x{1} offscreen, unpaced 1/120 s samples, {2} frames/scene, {3} ABBA rounds",Width,Height,Frames,rounds);
            Compare(a,b,false,rounds);Compare(a,b,true,rounds);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
