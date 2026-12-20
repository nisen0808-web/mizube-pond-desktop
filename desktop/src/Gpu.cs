using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using IP = System.IntPtr;

// Only Windows DLLs. All device objects live on the rendering thread.
public sealed unsafe partial class Renderer : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Swap {
        public int w,h,num,den,fmt,scan,stretch,samples,quality,usage,buffers;
        public IP window;
        public int windowed,effect,flags;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Tex {
        public int w,h,levels,array,fmt,samples,quality,usage,bind,cpu,misc;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Sub {public IP data; public int pitch,slice;}
    [StructLayout(LayoutKind.Sequential)]
    struct Mapped {public IP data;public uint row,depth;}
    [DllImport("d3d11.dll",CallingConvention=CallingConvention.StdCall)]
    static extern int D3D11CreateDeviceAndSwapChain(IP adapter,int driver,IP software,int flags,int* levels,int count,int sdk,Swap* desc,IP* swap,IP* device,int* selected,IP* immediate);
    static T Method<T>(IP obj,int slot) where T:class {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IP.Size),typeof(T)) as T;
    }
    delegate int Create(IP dev,void* desc,Sub* init,out IP result);
    delegate int NewView(IP dev,IP src,IP desc,out IP view);
    delegate int MakeShader(IP dev,IP data,IP len,IP classes,out IP shader);
    delegate int State(IP dev,void* desc,out IP state);
    delegate void Bind(IP ctx,int slot,int count,IP* view);
    delegate void BindProgram(IP ctx,IP shader,IP classes,int count);
    delegate void Use(IP ctx,IP obj);
    delegate void SetTargets(IP ctx,int n,IP* targets,IP depth);
    delegate void SetBlend(IP ctx,IP obj,float* factor,uint mask);
    delegate void Viewport(IP ctx,int count,float* data);
    delegate void Topology(IP ctx,int mode);
    delegate void Update(IP ctx,IP dst,int level,IP bounds,void* data,uint pitch,uint depth);
    delegate void Issue(IP ctx,int count,int start);
    delegate int Present(IP swap,int interval,int flags);
    delegate int Back(IP swap,int index,ref Guid iid,out IP texture);
    delegate int Reshape(IP swap,int n,int w,int h,int fmt,int options);
    delegate void Copy(IP ctx,IP dst,IP src);
    delegate int Map(IP ctx,IP src,int sub,int mode,int flags,out Mapped memory);
    delegate void Unmap(IP ctx,IP src,int sub);
    delegate void Reset(IP ctx);
    IP device,context,swap,screen,rt,readback,vs,ps,sampler,cloudWrap,blend,raster,constant;
    int width,height;
    static readonly IP Nil=IP.Zero;
    Dictionary<string,IP> textures=new Dictionary<string,IP>(StringComparer.Ordinal);
    Bind bind; Update update; Issue issue; Present submit; SetBlend setBlend;
    internal int SyncInterval=1;
    // A lazy timer observes an in-flight window draw, even when the rendering
    // thread cannot return from a driver call. No device or HWND references.
    internal sealed class FrameWatch38 : IDisposable {
        readonly object gate=new object();
        System.Threading.Timer timer;
        bool armed,inside,noticed,closed;
        int stage,incidents,reason;
        double since,peak,phaseStart,longest;
        int slowest;
        internal int Count {get{lock(gate)return incidents;}}
        internal string Detail {
            get{
                lock(gate){
                    if(incidents==0)return "";
                    string where=reason==1?"draw":reason==2?"submit":reason==3?"output":
                        reason==4?"dwm":reason==5?"visibility":reason==6?"resize":
                        reason==7?"attach":reason==8?"refill":"load";
                    return "-stall"+incidents+"-"+where+"-"+(long)(peak*1000)+"ms";
                }
            }
        }
        void Check(double now){
            if(!inside || now-since<5)return;
            if(!noticed){incidents++;noticed=true;}
            if(now-since>peak){peak=now-since;reason=now-phaseStart>=longest?stage:slowest;}
        }
        void Inspect(object ignored){
            lock(gate){
                if(closed)return;
                if(!inside){armed=false;return;}
                double now=Now35();
                Check(now);
                int due=noticed?1000:Math.Max(1,(int)Math.Ceiling((since+5-now)*1000));
                timer.Change(due,-1);
            }
        }
        #if PROBE49
        internal void SimulateDelay51(double seconds){lock(gate){Check(since+seconds);}}
#endif
        internal void Begin(int phase=1){
            lock(gate){
                if(closed)return;
                since=phaseStart=Now35();longest=0;inside=true;noticed=false;slowest=stage=phase;
                if(armed)return;
                if(timer==null)timer=new System.Threading.Timer(Inspect,null,5000,-1);
                else timer.Change(5000,-1);
                armed=true;
            }
        }
        internal void Stage(int value){
            lock(gate){
                if(!inside)return;
                double now=Now35();Check(now);
                if(now-phaseStart>longest){longest=now-phaseStart;slowest=stage;}
                phaseStart=now;stage=value;
            }
        }
        internal void End(){
            lock(gate){Check(Now35());inside=false;}
        }
        public void Dispose(){
            lock(gate){
                closed=true;inside=false;
                if(timer!=null){timer.Dispose();timer=null;}
            }
        }
    }
    readonly FrameWatch38 watch38=new FrameWatch38();
    internal string Stall38 {get{return watch38.Detail;}}
    internal long Presented38 {get;private set;}
    long lastWaitTick;
    // Absolute deadlines still pace the host when a failing primary
    // compositor temporarily stops providing a useful timing signal.
    internal struct FlushGuard35 {
        int strikes,level;
        double due;
        internal bool Cooling(double now){return now<due;}
        internal bool Record(double now,double elapsed,double period,bool ok){
            if(ok && elapsed<=Math.Max(.050,3*period)){
                this=new FlushGuard35();
                return true;
            }
            if(ok && ++strikes<3)return false;
            strikes=0;
            due=now+.25*(1<<level);
            level=Math.Min(3,level+1);
            return false;
        }
    }
    FlushGuard35 guard35;
    double expected35;
    static double Now35(){return (double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;}
    internal bool Cooling35 {get{return SelectedOutput==null && guard35.Cooling(Now35());}}
    internal double PresentSeconds35 {get;private set;}
    internal long Attempts35,Failures35,Skipped35;
    internal void InheritPlan35(Renderer prior){
        SyncInterval=prior.SyncInterval;
        lastWaitTick=prior.lastWaitTick;
        expected35=prior.expected35;
    }
    void ResetTiming35(){
        guard35=new FlushGuard35();expected35=0;lastWaitTick=0;
        CompositorSynced=false;CompositorWait=0;PresentSeconds35=0;
    }
#if PROBE37
    internal static Func<int> InjectFlush35;
#endif
    void PrimaryWait35(){
        double start=Now35();
        if(guard35.Cooling(start)){Skipped35++;return;}
        int waited=0;
        bool ok=true;
        double end;
        do{
            Attempts35++;
#if PROBE37
            int result=InjectFlush35==null?DwmFlush():InjectFlush35();
#else
            int result=DwmFlush();
#endif
            end=Now35();
            if(result!=0){Failures35++;ok=false;break;}
            waited++;
            if(waited>=SyncInterval || (lastWaitTick!=0 && System.Diagnostics.Stopwatch.GetTimestamp()>=lastWaitTick))break;
            // Never compound a stall by issuing several extra waits.
            if(end-start>Math.Max(.050,3*expected35))break;
        }while(true);
        CompositorWait=end-start;
        CompositorSynced=guard35.Record(end,CompositorWait,expected35,ok);
    }
    // Off-thread, one outstanding worker per channel across all surfaces.
    // A monitor owns no device reference. Discard on reattach or parking.
    internal sealed class Budget36 {
        const long Growth=256L*1024*1024;
        static int busy,videoBusy59;
        internal readonly Growth45 trend=new Growth45();
        long baseline=-1;
        int streak;
        double next,previous,started,videoStart59;
#if PROBE49
        internal int samples59;
        internal void ForcePoll59(){next=-1;Poll(Now35());}
        internal static bool ProcessDone59 {get{return System.Threading.Volatile.Read(ref busy)==0;}}
        internal static bool VideoDone59 {get{return System.Threading.Volatile.Read(ref videoBusy59)==0;}}
#endif
        long expires;
        internal bool Raised(double now){
            return now<System.Threading.Interlocked.Read(ref expires)/1000.0;
        }
        internal void Observe(double now,bool ok,long dedicated,long shared){
            if(!ok || dedicated<0 || shared<0 || dedicated>long.MaxValue-shared ||
               (previous>0 && (now<=previous || now-previous>75))){
                baseline=-1;streak=0;previous=0;
                System.Threading.Interlocked.Exchange(ref expires,0);
                return;
            }
            previous=now;
            long total=dedicated+shared;
            if(baseline<0)baseline=total;
            if(total-baseline>=Growth){
                streak=Math.Min(3,streak+1);
                if(streak==3)System.Threading.Interlocked.Exchange(ref expires,(long)((now+75)*1000));
            }else{
                streak=0;
                System.Threading.Interlocked.Exchange(ref expires,0);
            }
        }
        internal void Poll(double now){
            if(next==0){next=now+30;return;}
            if(now<next)return;
            next=now+30;
            Queue59(ref busy,ref started,ReadProcess59,now);
            Queue59(ref videoBusy59,ref videoStart59,ReadVideo59,now);
        }
        static void Queue59(ref int active,ref double start,System.Threading.WaitCallback job,double now){
            if(System.Threading.Interlocked.CompareExchange(ref active,1,0)!=0)return;
            start=now;
            bool queued=false;
            try{queued=System.Threading.ThreadPool.QueueUserWorkItem(job);}
            catch(System.NotSupportedException){}
            finally{if(!queued)System.Threading.Interlocked.Exchange(ref active,0);}
        }
        void ReadProcess59(object ignored){
            long bytes=-1,handles=-1,threads=-1;
            try{
                using(var process=System.Diagnostics.Process.GetCurrentProcess()){
                    bytes=process.PrivateMemorySize64;handles=process.HandleCount;
                    threads=process.Threads.Count;
                }
            }catch(Exception){/* Keep any process readings already collected. */}
            finally{
                double end=Now35();
                try{
                    bool recent=end-started<15;
                    trend.AddProcess59(end,recent?bytes:-1,recent?handles:-1,recent?threads:-1);
#if PROBE49
                    if(recent && bytes>0)System.Threading.Interlocked.Increment(ref samples59);
#endif
                }finally{System.Threading.Interlocked.Exchange(ref busy,0);}
            }
        }
        bool usedDxgi67;
        internal void ObserveVideo67(double end,bool ok,bool dxgi,long first,long second){
            if(usedDxgi67!=dxgi){
                // Do not compare a PDH baseline with a DXGI segment sample.
                Observe(end,false,-1,-1);
                trend.AddVideo59(end,-1);
                usedDxgi67=dxgi;
            }
            Observe(end,ok,first,second);
            trend.AddVideo59(end,ok?first+second:-1);
        }
        void ReadVideo59(object ignored){
            long first=0,second=0;
            bool ok=false,dxgi=false;
            try{
                int pid;
                using(var process=System.Diagnostics.Process.GetCurrentProcess())pid=process.Id;
                ok=GpuMemorySample.TryRead(pid,out first,out second);
                if(!ok)ok=dxgi=GpuMemorySample.Recent67(pid,out first,out second);
            }catch(Exception){ok=false;}
            finally{
                double end=Now35();
                try{
                    ok=ok && end-videoStart59<15;
                    ObserveVideo67(end,ok,dxgi,first,second);
                }finally{System.Threading.Interlocked.Exchange(ref videoBusy59,0);}
            }
        }
    }
    GpuMemorySample.Adapter67 adapter67;
    Budget36 watch36;
    internal bool Pressure36 {get{return watch36!=null && (watch36.Raised(Now35()) || watch36.trend.Level(Now35())>=1);}}
    internal bool Severe45 {get{return watch36!=null && watch36.trend.Level(Now35())>=2;}}
    internal void Monitor36(){
        if(Software || swap==Nil || Parked)return;
        if(watch36==null){
            GpuMemorySample.Select67(adapter67);
            watch36=new Budget36();
        }
        watch36.Poll(Now35());
    }
    // The first DwmFlush is always needed. On divided cadence a slow draw
    // may already have consumed one or more of the planned refresh periods.
    internal void PlanWait(double remaining,double refresh){
        Monitor36();
        expected35=refresh>0?Math.Max(1,SyncInterval)/refresh:0;
        lastWaitTick=SyncInterval>1 && refresh>0
            ? System.Diagnostics.Stopwatch.GetTimestamp()+
              (long)((remaining-.45/refresh)*System.Diagnostics.Stopwatch.Frequency):0;
    }
    [DllImport("dwmapi.dll",ExactSpelling=true)]
    static extern int DwmFlush();
    const int StatusOccluded=0x087A0001, PresentTest=1;
    internal bool Occluded {get; private set;}
#if TEST
    // Only Check.exe exposes the optional test transport for inactive desktops.
    public static Func<int,int> TestPresentResult;
#endif
    internal bool CompositorSynced {get; private set;}
    internal double CompositorWait {get; private set;}
    internal bool ProbeVisibility(){
        if(!Occluded || swap==Nil)return true;
        // A TEST present can only end an idle interval. It never starts one.
        int rc=submit(swap,0,PresentTest);
        Check(rc,"Present(TEST)");
        Occluded=rc==StatusOccluded;
        return !Occluded;
    }
    int present(IP chain,int vsync,int flags) {
        // The desktop is a composited child window. Blocking on the legacy
        // blit chain's vblank may pace it at 30Hz even on a 120Hz display.
        // Give the frame to DWM immediately, then wait on the compositor's
        // clock. The host already has an absolute timer for the requested cap.
        CompositorSynced=false;OutputSynced=false;CompositorWait=0;
        watch38.Stage(2);
        double submitStart35=Now35();
        int rc=submit(chain,0,flags);
        PresentSeconds35=Now35()-submitStart35;
#if TEST
        if(TestPresentResult!=null)rc=TestPresentResult(rc);
#endif
        Occluded=rc==StatusOccluded;
        if(rc==0){
            Presented38++;
            if(vsync!=0){
                watch38.Stage(3);
                if(!WaitForOutput(SyncInterval)){watch38.Stage(4);PrimaryWait35();}
            }
        }
        lastWaitTick=0;
        return rc;
    }
    // Hint only, scoped to Mizube's own D3D device. Leave the driver default
    // untouched on systems which do not accept a relative scheduling priority.
    delegate int Priority(IP device,int priority);
    internal bool BackgroundGpu {get;private set;}
    void YieldGpu(){
        Guid id=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); // IDXGIDevice
        IP dxgi=Nil;
        try{
            if(Marshal.QueryInterface(device,ref id,out dxgi)==0 && dxgi!=Nil){
                BackgroundGpu=Method<Priority>(dxgi,10)(dxgi,-2)==0;
                adapter67=GpuMemorySample.Identify67(dxgi);
            }
        }finally{Drop(ref dxgi);}
    }
    IP last;
    public bool Software {get;private set;}
    public static bool ForceSoftware;
    static void Check(int hr,string operation) {
        if(hr<0)throw new InvalidOperationException(operation+" (0x"+hr.ToString("X8")+")",Marshal.GetExceptionForHR(hr));
    }
    static void Drop(ref IP handle) { if(handle!=Nil){ Marshal.Release(handle); handle=Nil; } }
    public Renderer(IP hwnd,int w,int h) : this(hwnd,w,h,false) {}
    internal Renderer(IP hwnd,int w,int h,bool hardwareOnly) : this(hwnd,w,h,hardwareOnly,null) {}
    internal Renderer(IP hwnd,int w,int h,bool hardwareOnly,Func<bool> cancelled)
        :this(hwnd,w,h,hardwareOnly,cancelled,false){}
    internal Renderer(IP hwnd,int w,int h,bool hardwareOnly,Func<bool> cancelled,bool preferTiles)
        :this(hwnd,w,h,hardwareOnly,cancelled,preferTiles,w==7680 && h==2160){}
    internal Renderer(IP hwnd,int w,int h,bool hardwareOnly,Func<bool> cancelled,bool preferTiles,bool nativeTarget) {
        try {
            Swap desc=new Swap{w=w,h=h,den=1,fmt=87,samples=1,usage=32,buffers=2,window=hwnd,windowed=1,effect=0};
            IP d=Nil,c=Nil,s=Nil;
            int* levels=stackalloc int[3]; levels[0]=0xb000;levels[1]=0xa100;levels[2]=0xa000;
            int result=-1,selected=0;
            for(int i=ForceSoftware?1:0;i<(hardwareOnly?1:2);++i){
                Software=i==1;
                result=D3D11CreateDeviceAndSwapChain(Nil,Software?5:1,Nil,0x20,levels,3,7,hwnd==Nil?null:&desc,hwnd==Nil?null:&s,&d,&selected,&c);
                if(result>=0)break;
            }
            Check(result,"Direct3D 11");
            device=d; context=c; swap=s;
            if(!Software)YieldGpu();
            bind=Method<Bind>(c,8); update=Method<Update>(c,48); issue=Method<Issue>(c,13);
            if(s!=Nil)submit=Method<Present>(s,8);
            LoadShaders();
            int* cb=stackalloc int[6]; for(int i=0;i<6;i++)cb[i]=0;
            cb[0]=144;cb[2]=4;
            Check(Method<Create>(d,3)(d,cb,null,out constant),"Frame parameters");
            int* sd=stackalloc int[13]; for(int i=0;i<13;i++)sd[i]=0;
            sd[0]=0x15;sd[1]=sd[2]=sd[3]=3;sd[5]=1;sd[6]=1;((float*)sd)[12]=float.MaxValue;
            Check(Method<State>(d,23)(d,sd,out sampler),"Sampler");
            // Horizontal filtering must straddle the seam of a repeating cloud bank.
            sd[1]=1; // WRAP U only, CLAMP V/W
            Check(Method<State>(d,23)(d,sd,out cloudWrap),"Cloud sampler");
            int* bd=stackalloc int[66];for(int i=0;i<66;i++)bd[i]=0;
            for(int i=0;i<8;i++){
                int* b=bd+2+8*i;b[0]=1;b[1]=2;b[2]=6;b[3]=1;b[4]=2;b[5]=6;b[6]=1;b[7]=15;
            }
            Check(Method<State>(d,20)(d,bd,out blend),"Premultiplied alpha");
            int* rd=stackalloc int[10];for(int i=0;i<10;i++)rd[i]=0;rd[0]=3;rd[1]=1;rd[6]=1;
            Check(Method<State>(d,22)(d,rd,out raster),"Rasterizer");
            nativeTiles=preferTiles && nativeTarget;
            nativeOrdinary32=nativeTarget;
            LoadTextures(cancelled,preferTiles);
            Method<BindProgram>(c,11)(c,vs,Nil,0);
            SelectPixel(ps);
            IP p=constant;
            Method<Bind>(c,7)(c,0,1,&p);Method<Bind>(c,16)(c,0,1,&p);
            p=sampler;Method<Bind>(c,10)(c,0,1,&p);
            p=cloudWrap;Method<Bind>(c,10)(c,1,1,&p);
            BindScene();
            setBlend=Method<SetBlend>(c,35);
            setBlend(c,blend,null,0xffffffffu);
            Method<Use>(c,43)(c,raster);
            Method<Topology>(c,24)(c,5);
            // A background replacement starts with a 4x4 scratch surface.
            // Validate the actual size when it attaches to its desktop.
            ResizeSurface(w,h);
        } catch { Dispose();throw; }
    }
    void BindScene(){
        IP p=textures["matte"];bind(context,1,1,&p);
        p=textures["skyline"];bind(context,2,1,&p);
        p=textures["fuji"];bind(context,3,1,&p);
        p=textures["atmos"];bind(context,4,1,&p);
        p=textures["horizon"];bind(context,5,1,&p);
        p=textures["banks"];bind(context,6,1,&p);
        p=textures["scuds"];bind(context,7,1,&p);
    }
    public void Resize(int w,int h) {
        if(w<=0||h<=0||(w==width && h==height))return;
        EnsureScale32(w,h);
        if(NeedsFullChains(w,h))RestoreFullChains();
        ResizeSurface(w,h);
    }
    void ResizeSurface(int w,int h){
        watch36=null;ResetTiming35();
        if(rt!=Nil){
            Method<SetTargets>(context,33)(context,0,null,Nil);
            Drop(ref rt);Drop(ref screen);Drop(ref readback);
            if(swap!=Nil)Check(Method<Reshape>(swap,13)(swap,0,w,h,0,0),"ResizeBuffers");
        }
        width=w;height=h;
        Tex t=new Tex{w=w,h=h,levels=1,array=1,samples=1,fmt=87,bind=32};
        if(swap!=Nil){
            Guid iid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            Check(Method<Back>(swap,9)(swap,0,ref iid,out screen),"GetBuffer");
        }else Check(Method<Create>(device,5)(device,&t,null,out screen),"Frame target");
        Check(Method<NewView>(device,9)(device,screen,Nil,out rt),"Render target");
        IP view=rt;Method<SetTargets>(context,33)(context,1,&view,Nil);
        float* vp=stackalloc float[6];vp[0]=vp[1]=vp[4]=0;vp[2]=w;vp[3]=h;vp[5]=1;
        Method<Viewport>(context,44)(context,1,vp);
    }
    public byte[] Capture(byte[] reuse=null){
        if(readback==Nil){
            Tex t=new Tex{w=width,h=height,levels=1,array=1,samples=1,fmt=87,usage=3,cpu=0x20000};
            Check(Method<Create>(device,5)(device,&t,null,out readback),"Readback");
        }
        Method<Copy>(context,47)(context,readback,screen);
        Mapped map;
        Check(Method<Map>(context,14)(context,readback,0,1,0,out map),"Map frame");
        try{
            byte[] a=reuse??new byte[width*height*4];
            if(a.Length!=width*height*4)throw new ArgumentException("Capture target size");
            for(int i=0;i<height;i++)Marshal.Copy(map.data+(int)(i*map.row),a,i*width*4,width*4);
            return a;
        }finally{Method<Unmap>(context,15)(context,readback,0);}
    }
    // Keep the HWND and blit swap chain alive so DWM can keep showing the
    // last present. No readback, redraw or screenshot of the user's desktop.
    // Only a fully refilled tile pool can resume on this same device.
    internal bool Parked {get;private set;}
    internal void Park(){
        if(Parked || context==Nil)return;
        Parked=true;
        // A pooled efficient renderer survives parking. Retire its derived
        // sky endpoints and water surface along with the original tile bank.
        DropSky32();
        if(tiles!=null){
            ReleaseOutput();
            Drop(ref readback);
            DropPool();
            return;
        }
        ReleaseScene();
        Method<Reset>(context,111)(context); // Flush deferred D3D releases
    }
    void ReleaseScene(){
        if(context!=Nil)Method<Reset>(context,110)(context);
        ReleaseOutput();
        nativeOrdinary32=false;shortChains32.Clear();
        ReleasePasses();
        foreach(var pair in textures)Marshal.Release(pair.Value);textures.Clear();
        if(tiles!=null){tiles.Dispose();tiles=null;}
        Drop(ref readback);
        Drop(ref constant);Drop(ref blend);Drop(ref raster);Drop(ref cloudWrap);Drop(ref sampler);Drop(ref ps);Drop(ref vs);
    }
    public void Dispose(){
        GpuMemorySample.Forget67(adapter67);
        ReleaseScene();
        watch38.Dispose();
        Drop(ref rt);Drop(ref screen);Drop(ref swap);
        Drop(ref context);Drop(ref device);
    }
}
// Mizube RC41
