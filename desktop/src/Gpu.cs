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
    long lastWaitTick;
    // The first DwmFlush is always needed. On divided cadence a slow draw
    // may already have consumed one or more of the planned refresh periods.
    internal void PlanWait(double remaining,double refresh){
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
        int rc=submit(chain,0,flags);
#if TEST
        if(TestPresentResult!=null)rc=TestPresentResult(rc);
#endif
        Occluded=rc==StatusOccluded;
        if(vsync!=0 && rc==0 && !WaitForOutput(SyncInterval)) {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            int waited=0;
            do{
                if(DwmFlush()!=0)break;
                waited++;
                if(waited>=SyncInterval || (lastWaitTick!=0 && System.Diagnostics.Stopwatch.GetTimestamp()>=lastWaitTick)){
                    CompositorSynced=true;
                    break;
                }
            }while(true);
            CompositorWait=(System.Diagnostics.Stopwatch.GetTimestamp()-start)/(double)System.Diagnostics.Stopwatch.Frequency;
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
            if(Marshal.QueryInterface(device,ref id,out dxgi)==0 && dxgi!=Nil)
                BackgroundGpu=Method<Priority>(dxgi,10)(dxgi,-2)==0;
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
        if(NeedsFullChains(w,h))RestoreFullChains();
        ResizeSurface(w,h);
    }
    void ResizeSurface(int w,int h){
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
        if(tiles!=null){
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
        ReleasePasses();
        foreach(var pair in textures)Marshal.Release(pair.Value);textures.Clear();
        if(tiles!=null){tiles.Dispose();tiles=null;}
        Drop(ref readback);
        Drop(ref constant);Drop(ref blend);Drop(ref raster);Drop(ref cloudWrap);Drop(ref sampler);Drop(ref ps);Drop(ref vs);
    }
    public void Dispose(){
        ReleaseScene();
        Drop(ref rt);Drop(ref screen);Drop(ref swap);
        Drop(ref context);Drop(ref device);
    }
}
