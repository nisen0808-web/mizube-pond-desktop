// Windows .NET Framework x64. No HWND, no screen capture, no desktop changes.
// Measures the work in Renderer.Draw with GPU timestamp queries. It cannot
// attribute DWM global counters to this application or verify panel scanout.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using IP = System.IntPtr;
unsafe class Pacing30 {
    [StructLayout(LayoutKind.Explicit, Size=292)]
    struct DwmTiming {
        [FieldOffset(0)] public int size;
        [FieldOffset(4)] public uint numerator;
        [FieldOffset(8)] public uint denominator;
        [FieldOffset(12)] public long period;
        [FieldOffset(28)] public long vblank;
        [FieldOffset(36)] public long refresh;
        [FieldOffset(56)] public long frame;
    }
    [DllImport("dwmapi.dll")] static extern int DwmGetCompositionTimingInfo(IP hwnd,ref DwmTiming t);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IP CreateWaitableTimerEx(IP attr,string name,uint flags,uint access);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IP h,ref long due,int period,IP cb,IP arg,bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IP h,uint timeout);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IP h);
    static T Call<T>(IP p, int slot) where T : class {
        IP addr=Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),slot*IP.Size);
        return Marshal.GetDelegateForFunctionPointer(addr,typeof(T)) as T;
    }
    delegate int NewQuery(IP device,uint* desc,out IP query);
    delegate void Mark(IP ctx,IP query);
    delegate int Read(IP ctx,IP query,void* ptr,uint bytes,uint flags);
    delegate void Flush(IP ctx);
    struct Disjoint {public ulong hz; public int bad; public int pad;}
    static IP Query(NewQuery make, IP device, uint kind){
        uint* desc=stackalloc uint[2]; desc[0]=kind;desc[1]=0;IP q;
        Marshal.ThrowExceptionForHR(make(device,desc,out q));
        return q;
    }
    static void ReadBack(Read read, IP ctx, IP q, void* ptr, uint size) {
        long deadline=Stopwatch.GetTimestamp()+5*Stopwatch.Frequency;
        for(;;) {
            int hr=read(ctx,q,ptr,size,1);
            if(hr==0)return;
            Marshal.ThrowExceptionForHR(hr);
            if(Stopwatch.GetTimestamp()>deadline)throw new TimeoutException();
            Thread.Sleep(1);
        }
    }
    static void Wait(IP timer,long deadline) {
        for(;;) {
            long left=deadline-Stopwatch.GetTimestamp();
            if(left<=0)return;
            long us=1000000L*left/Stopwatch.Frequency;
            if(us>200 && timer!=IP.Zero){
                long due=-(us-125)*10;
                if(SetWaitableTimer(timer,ref due,0,IP.Zero,IP.Zero,false))WaitForSingleObject(timer,20);
            }else Thread.SpinWait(25);
        }
    }
    static void Report(string name, double[] x, double threshold) {
        double sum=0; int late=0;
        foreach(double v in x){sum+=v;if(v>threshold)late++;}
        Array.Sort(x);
        Console.WriteLine("{0} n={1} mean={2:F3} p50={3:F3} p95={4:F3} p99={5:F3} max={6:F3} over{7:F3}={8}",
            name,x.Length,sum/x.Length,x[x.Length/2],x[x.Length*95/100],x[x.Length*99/100],x[x.Length-1],threshold,late);
    }
    [STAThread] static int Main(string[] args) {
        if(args.Length<1){Console.Error.WriteLine("Pacing30.exe <Mizube.exe> [start second=380] [seconds=24] [--efficient] [--bc7] [--screen width height fps]");return 2;}
        var a=Assembly.LoadFrom(args[0]);var r=a.GetType("Renderer");
        if(Array.IndexOf(args,"--efficient")>=0)r.GetField("EfficientGraphics").SetValue(null,true);
        if(Array.IndexOf(args,"--bc7")>=0)r.GetField("UseBc7").SetValue(null,true);
        var start=args.Length>1?double.Parse(args[1],System.Globalization.CultureInfo.InvariantCulture):380;
        int blockCount=args.Length>2?int.Parse(args[2]):24;
        if(blockCount<1 || blockCount>90)throw new ArgumentOutOfRangeException("seconds");
        int width=7680,height=2160,rate=120;
        int index=Array.IndexOf(args,"--screen");
        if(index>=0){
            width=int.Parse(args[index+1]);height=int.Parse(args[index+2]);rate=int.Parse(args[index+3]);
            if(width<1||width>16384||height<1||height>16384||rate<2||rate>360)
                throw new ArgumentOutOfRangeException("screen");
        }
        int n=rate*blockCount;
        using(var instance=(IDisposable)Activator.CreateInstance(r,IP.Zero,width,height)) {
            bool sw=(bool)r.GetProperty("Software").GetValue(instance,null);
            Console.WriteLine("Mizube {0}, {4}x{5}, {6}Hz offscreen, hardware={1}, t=[{2},{3})",a.GetName().Version,!sw,start,start+blockCount,width,height,rate);
            if(sw)return 3;
            var binding=BindingFlags.Instance|BindingFlags.NonPublic;
            var context=(IP)r.GetField("context",binding).GetValue(instance);
            var device=(IP)r.GetField("device",binding).GetValue(instance);
            var draw=(Action<double,bool>)Delegate.CreateDelegate(typeof(Action<double,bool>),instance,"Draw");
            var make=Call<NewQuery>(device,24);
            var begin=Call<Mark>(context,27);var end=Call<Mark>(context,28);
            var read=Call<Read>(context,29);var flush=Call<Flush>(context,111);
            var timer=CreateWaitableTimerEx(IP.Zero,null,2,0x1f0003);
            var q=new IP[2*n+blockCount];
            try{
                for(int i=0;i<q.Length;++i)q[i]=Query(make,device,i<2*n?2u:3u);
                for(int i=0;i<50;++i)draw(start+i*.37,false);
                flush(context);
                Thread.Sleep(220);
                var timing0=new DwmTiming{size=292};var timing1=timing0;
                var cpu=new double[n];var wall=new double[n-1];var gpu=new double[n];var gaps=new double[n-1];
                int hr0=DwmGetCompositionTimingInfo(IP.Zero,ref timing0);
                long init=Stopwatch.GetTimestamp(),prev=init;
                for(int i=0;i<n;++i) {
                    Wait(timer,init+i*Stopwatch.Frequency/rate);
                    long t=Stopwatch.GetTimestamp();
                    if(i>0)wall[i-1]=(t-prev)*1000.0/Stopwatch.Frequency;
                    prev=t;
                    if(i%rate==0)begin(context,q[2*n+i/rate]);
                    end(context,q[2*i]);
                    draw(start+i/(double)rate,false);
                    end(context,q[2*i+1]);
                    if(i%rate==rate-1)end(context,q[2*n+i/rate]);
                    flush(context);
                    cpu[i]=(Stopwatch.GetTimestamp()-t)*1000.0/Stopwatch.Frequency;
                }
                int hr1=DwmGetCompositionTimingInfo(IP.Zero,ref timing1);
                double ms=(Stopwatch.GetTimestamp()-init)*1000.0/Stopwatch.Frequency;
                Console.WriteLine("Wall time {0:F3} ms, submitted {1:F3} fps",ms,(n-1)*1000.0/ms);
                if((hr0|hr1)==0)
                    Console.WriteLine("DWM global only: nominal={0}/{1}Hz, refreshDelta={2}, frameDelta={3}, vblankDelta={4:F3}ms",
                        timing1.numerator,timing1.denominator,timing1.refresh-timing0.refresh,timing1.frame-timing0.frame,(timing1.vblank-timing0.vblank)*1000.0/Stopwatch.Frequency);
                else Console.WriteLine("DWM timing unavailable: {0:X8} {1:X8}",hr0,hr1);
                Report("CPU draw+flush ms",cpu,1000.0/rate);
                Report("CPU draw interval ms",wall,1500.0/rate);
                ulong last=0;ulong hz=0;
                for(int j=0;j<blockCount;j++) {
                    Disjoint freq=new Disjoint();
                    ReadBack(read,context,q[2*n+j],&freq,16);
                    if(freq.hz==0 || freq.bad!=0 || (hz!=0 && hz!=freq.hz)) {
                        Console.Error.WriteLine("GPU timestamp clock disjoint at block "+j);return 4;
                    }
                    hz=freq.hz;
                    for(int i=j*rate;i<(j+1)*rate;i++) {
                        ulong a0=0,a1=0;
                        ReadBack(read,context,q[2*i],&a0,8);
                        ReadBack(read,context,q[2*i+1],&a1,8);
                        if(a1<=a0||a0<last)throw new InvalidOperationException("Bad timestamp");
                        gpu[i]=(a1-a0)*1000.0/hz;
                        if(i>0)gaps[i-1]=(a1-last)*1000.0/hz;
                        last=a1;
                    }
                }
                Report("GPU draw ms",gpu,1000.0/rate);
                Report("GPU completion interval ms",gaps,1500.0/rate);
                return 0;
            }finally{
                foreach(var h in q) if(h!=IP.Zero)Marshal.Release(h);
                if(timer!=IP.Zero)CloseHandle(timer);
            }
        }
    }
}
