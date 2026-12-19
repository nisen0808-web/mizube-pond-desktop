using System;
using System.IO;
using System.IO.Compression;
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
    static extern int D3D11CreateDevice(IP adapter,int driver,IP software,int flags,int* levels,int count,int sdk,IP* device,int* selected,IP* immediate);
    [DllImport("d3dcompiler_47.dll",CallingConvention=CallingConvention.StdCall,CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] source,IP size,string file,IP defines,IP include,string entry,string profile,int f1,int f2,out IP code,out IP error);

    static T Method<T>(IP obj,int slot) where T:class {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IP.Size),typeof(T)) as T;
    }
    delegate IP Pointer(IP self);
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
    delegate int Parent(IP obj,ref Guid iid,out IP parent);
    delegate int GetAdapter(IP dxgiDevice,out IP adapter);
    delegate int AdapterDesc(IP adapter,byte* desc);
    delegate int MakeChain(IP factory,IP device,Swap* desc,out IP chain);
    IP device,context,swap,screen,rt,readback,vs,ps,sampler,blend,raster,constant;
    int width,height;
    static readonly IP Nil=IP.Zero;
    Dictionary<string,IP> textures=new Dictionary<string,IP>(StringComparer.Ordinal);
    Bind bind; Update update; Issue issue; Present submit;
    internal int SyncInterval=1;
    [DllImport("dwmapi.dll",ExactSpelling=true)]
    static extern int DwmFlush();
    int present(IP chain,int vsync,int flags) {
        // The desktop is a composited child window. Blocking on the legacy
        // blit chain's vblank may pace it at 30Hz even on a 120Hz display.
        // Give the frame to DWM immediately, then wait on the compositor's
        // clock. The host already has an absolute timer for the requested cap.
        int rc=submit(chain,0,flags);
        if(vsync!=0 && rc==0) {
            for(int i=0;i<SyncInterval;i++) if(DwmFlush()!=0)break;
        }
        return rc;
    }
    IP last;
    // Largest first, so the long decodes start early.
    static long Weight(Assembly a,string file) {
        using(Stream s=a.GetManifestResourceStream(file))return s==null?0:s.Length;
    }
    public bool Software {get;private set;}
    public static bool ForceSoftware;
    // Carries the HRESULT so the host can tell a lost device from a lost window.
    public sealed class Failure : InvalidOperationException {
        public readonly int Code;
        public Failure(string message,int code):base(message,Marshal.GetExceptionForHR(code)){Code=code;}
    }
    static void Check(int hr,string operation) {
        if(hr<0)throw new Failure(operation+" (0x"+hr.ToString("X8")+")",hr);
    }
    // DXGI_ERROR_DEVICE_REMOVED, _HUNG, _RESET, _DRIVER_INTERNAL_ERROR and E_OUTOFMEMORY.
    public static bool DeviceLost(Exception e) {
        for(;e!=null;e=e.InnerException) {
            var f=e as Failure;
            if(f!=null) {
                uint c=unchecked((uint)f.Code);
                if(c==0x887A0005||c==0x887A0006||c==0x887A0007||c==0x887A0020||c==0x8007000E)return true;
            }
        }
        return false;
    }
    public string Adapter {get;private set;}
    public long TextureBytes {get;private set;}
    static void Drop(ref IP handle) { if(handle!=Nil){ Marshal.Release(handle); handle=Nil; } }
    public Renderer(IP hwnd,int w,int h) {
        try {
            IP d=Nil,c=Nil;
            int* levels=stackalloc int[3]; levels[0]=0xb000;levels[1]=0xa100;levels[2]=0xa000;
            int result=-1,selected=0;
            var assembly=Assembly.GetExecutingAssembly();
            bool compressed=false;
            foreach(string file in assembly.GetManifestResourceNames())compressed|=file.EndsWith(".dds.gz",StringComparison.Ordinal);
            for(int i=ForceSoftware?1:0;i<2;++i){
                Software=i==1;
                result=D3D11CreateDevice(Nil,Software?5:1,Nil,0x20,levels,3,7,&d,&selected,&c);
                // BC7 textures need feature level 11_0. Older adapters use WARP.
                if(result>=0 && compressed && selected<0xb000 && !Software){
                    Marshal.Release(c);Marshal.Release(d);c=d=Nil;result=-1;continue;
                }
                if(result>=0)break;
            }
            Check(result,"Direct3D 11");
            device=d; context=c;
            Adapter=Describe();
            bind=Method<Bind>(c,8); update=Method<Update>(c,48); issue=Method<Issue>(c,13);
            vs=Shader("Vertex","vs_4_0",12); ps=Shader("Pixel","ps_4_0",15);
            int* cb=stackalloc int[6]; for(int i=0;i<6;i++)cb[i]=0;
            cb[0]=144;cb[2]=4;
            Check(Method<Create>(d,3)(d,cb,null,out constant),"Frame parameters");
            int* sd=stackalloc int[13]; for(int i=0;i<13;i++)sd[i]=0;
            sd[0]=0x15;sd[1]=sd[2]=sd[3]=3;sd[5]=1;sd[6]=1;((float*)sd)[12]=float.MaxValue;
            Check(Method<State>(d,23)(d,sd,out sampler),"Sampler");
            int* bd=stackalloc int[66];for(int i=0;i<66;i++)bd[i]=0;
            for(int i=0;i<8;i++){
                int* b=bd+2+8*i;b[0]=1;b[1]=2;b[2]=6;b[3]=1;b[4]=2;b[5]=6;b[6]=1;b[7]=15;
            }
            Check(Method<State>(d,20)(d,bd,out blend),"Premultiplied alpha");
            int* rd=stackalloc int[10];for(int i=0;i<10;i++)rd[i]=0;rd[0]=3;rd[1]=1;rd[6]=1;
            Check(Method<State>(d,22)(d,rd,out raster),"Rasterizer");
            // Decoding (gzip, PNG) runs on worker threads, largest first. Every
            // Direct3D call stays on this thread, in one sequence as before:
            // creating resources from several threads made the driver keep
            // about twice the video memory resident.
            var files=new List<string>();
            foreach(string file in assembly.GetManifestResourceNames())
                if(file.EndsWith(".dds.gz",StringComparison.Ordinal)||file.EndsWith(".png",StringComparison.Ordinal))files.Add(file);
            files.Sort((a,b)=>Weight(assembly,b).CompareTo(Weight(assembly,a)));
            using(var queue=new System.Collections.Concurrent.BlockingCollection<Decoded>(4))
            using(var cancel=new System.Threading.CancellationTokenSource()) {
                var producer=System.Threading.Tasks.Task.Factory.StartNew(()=>{
                    try {
                        System.Threading.Tasks.Parallel.ForEach(files,
                            new System.Threading.Tasks.ParallelOptions{CancellationToken=cancel.Token,
                                MaxDegreeOfParallelism=Math.Max(1,Math.Min(4,Environment.ProcessorCount))},
                            file=>{
                                var item=Decoded.From(assembly,file);
                                try{queue.Add(item,cancel.Token);}catch{item.Dispose();throw;}
                            });
                    } finally {queue.CompleteAdding();}
                },System.Threading.Tasks.TaskCreationOptions.LongRunning);
                try {
                    foreach(var item in queue.GetConsumingEnumerable()) {
                        using(item) textures.Add(item.name,item.dds!=null?CompressedTexture(item.dds,item.name):ImageTexture(item.data));
                    }
                } catch {
                    cancel.Cancel();
                    try{producer.Wait();}catch{}
                    Decoded rest; while(queue.TryTake(out rest))rest.Dispose();
                    throw;
                }
                try{producer.Wait();}
                catch(AggregateException e){throw e.Flatten().InnerExceptions[0];}
            }
            Method<BindProgram>(c,11)(c,vs,Nil,0);
            Method<BindProgram>(c,9)(c,ps,Nil,0);
            IP p=constant;
            Method<Bind>(c,7)(c,0,1,&p);Method<Bind>(c,16)(c,0,1,&p);
            p=sampler;Method<Bind>(c,10)(c,0,1,&p);
            p=textures["matte"];bind(c,1,1,&p);
            p=textures["skyline"];bind(c,2,1,&p);
            p=textures["fuji"];bind(c,3,1,&p);
            p=textures["atmos"];bind(c,4,1,&p);
            p=textures["horizon"];bind(c,5,1,&p);
            p=textures["banks"];bind(c,6,1,&p);
            p=textures["scuds"];bind(c,7,1,&p);
            Method<SetBlend>(c,35)(c,blend,null,0xffffffffu);
            Method<Use>(c,43)(c,raster);
            Method<Topology>(c,24)(c,5);
            if(hwnd!=Nil)Attach(hwnd,w,h);
            else Resize(w,h);
        } catch { Dispose();throw; }
    }
    string Describe() {
        IP dxgi=Nil,adapter=Nil;
        try {
            Guid iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            if(Marshal.QueryInterface(device,ref iid,out dxgi)<0)return "?";
            if(Method<GetAdapter>(dxgi,7)(dxgi,out adapter)<0)return "?";
            byte* desc=stackalloc byte[304];
            if(Method<AdapterDesc>(adapter,8)(adapter,desc)<0)return "?";
            long memory=*(long*)(desc+272);
            return new string((char*)desc)+String.Format(" ({0} MB)",memory>>20);
        } catch { return "?"; }
        finally { Drop(ref adapter);Drop(ref dxgi); }
    }
    // The device and its textures outlive the desktop window. When Explorer
    // rebuilds the wallpaper layer only the swap chain is created again.
    public void Attach(IP hwnd,int w,int h) {
        Detach();
        IP dxgi=Nil,adapter=Nil,factory=Nil;
        try {
            Guid iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Check(Marshal.QueryInterface(device,ref iid,out dxgi),"DXGI device");
            Check(Method<GetAdapter>(dxgi,7)(dxgi,out adapter),"DXGI adapter");
            Guid fid=new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
            Check(Method<Parent>(adapter,6)(adapter,ref fid,out factory),"DXGI factory");
            Swap desc=new Swap{w=w,h=h,den=1,fmt=87,samples=1,usage=32,buffers=2,window=hwnd,windowed=1,effect=0};
            IP chain;
            Check(Method<MakeChain>(factory,10)(factory,device,&desc,out chain),"Swap chain");
            swap=chain;
            submit=Method<Present>(swap,8);
        } finally { Drop(ref factory);Drop(ref adapter);Drop(ref dxgi); }
        Resize(w,h);
    }
    public void Detach() {
        if(context!=Nil)Method<SetTargets>(context,33)(context,0,null,Nil);
        Drop(ref rt);Drop(ref screen);Drop(ref readback);Drop(ref swap);
        submit=null;width=height=0;
    }
    public bool Attached {get{return swap!=Nil;}}
    // A gzip-compressed DDS (DX10 header, BC7_UNORM, premultiplied) from compress.py.
    // A texture decoded off the render thread: BC7 bytes, or a locked PArgb bitmap.
    sealed class Decoded : IDisposable {
        public string name; public byte[] dds; public Bitmap image; public BitmapData data; Stream source;
        public static Decoded From(Assembly assembly,string file) {
            var d=new Decoded();
            if(file.EndsWith(".dds.gz",StringComparison.Ordinal)) {
                d.name=file.Substring(0,file.Length-7);
                using(Stream stream=assembly.GetManifestResourceStream(file))
                using(var gz=new GZipStream(stream,CompressionMode.Decompress))
                using(var buffer=new MemoryStream()){gz.CopyTo(buffer);d.dds=buffer.ToArray();}
                return d;
            }
            // GDI+ needs the stream for as long as the bitmap lives.
            d.name=file.Substring(0,file.Length-4);
            try {
                d.source=assembly.GetManifestResourceStream(file);
                d.image=new Bitmap(d.source,false);
                d.data=d.image.LockBits(new Rectangle(0,0,d.image.Width,d.image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            } catch {d.Dispose();throw;}
            return d;
        }
        public void Dispose() {
            if(image!=null){if(data!=null)image.UnlockBits(data);image.Dispose();image=null;data=null;}
            if(source!=null){source.Dispose();source=null;}
            dds=null;
        }
    }
    IP CompressedTexture(byte[] file,string name) {
        if(file.Length<148 || BitConverter.ToUInt32(file,0)!=0x20534444 || BitConverter.ToUInt32(file,84)!=0x30315844 ||
           BitConverter.ToUInt32(file,128)!=98)
            throw new InvalidDataException("Texture "+name);
        int h=BitConverter.ToInt32(file,12),w=BitConverter.ToInt32(file,16),levels=Math.Max(1,BitConverter.ToInt32(file,28));
        Sub* init=stackalloc Sub[levels];
        IP image=Nil,view=Nil;
        fixed(byte* bytes=file) {
            long offset=148;
            for(int i=0;i<levels;i++) {
                int bw=Math.Max(1,((w>>i)+3)/4),bh=Math.Max(1,((h>>i)+3)/4);
                init[i].data=(IP)(bytes+offset);init[i].pitch=bw*16;init[i].slice=bw*16*bh;
                offset+=(long)bw*16*bh;
            }
            if(offset!=file.Length)throw new InvalidDataException("Texture size "+name);
            Tex t=new Tex{w=w,h=h,levels=levels,array=1,fmt=98,samples=1,usage=1,bind=8};
            try {
                Check(Method<Create>(device,5)(device,&t,init,out image),"Texture "+w+"×"+h);
                Check(Method<NewView>(device,7)(device,image,Nil,out view),"Texture resource");
                TextureBytes+=file.Length-148;
                return view;
            } finally{Drop(ref image);}
        }
    }
    IP Shader(string entry,string profile,int slot) {
        byte[] source;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Scene.hlsl"))
        using(var buffer=new MemoryStream()){s.CopyTo(buffer);source=buffer.ToArray();}
        IP code=Nil,errors=Nil,shader;
        try{
            int hr=D3DCompile(source,(IP)source.Length,"scene",Nil,Nil,entry,profile,1<<15,0,out code,out errors);
            if(hr<0 && errors!=Nil)throw new InvalidOperationException(Marshal.PtrToStringAnsi(Method<Pointer>(errors,3)(errors)));
            Check(hr,"Shader compiler");
            Check(Method<MakeShader>(device,slot)(device,Method<Pointer>(code,3)(code),Method<Pointer>(code,4)(code),Nil,out shader),entry);
            return shader;
        } finally{Drop(ref code);Drop(ref errors);}
    }
    IP ImageTexture(BitmapData data){
        Tex t=new Tex{w=data.Width,h=data.Height,levels=0,array=1,fmt=87,samples=1,bind=40,misc=1};
        IP image=Nil,view=Nil;
        try {
            Check(Method<Create>(device,5)(device,&t,null,out image),"Texture "+t.w+"×"+t.h);
            update(context,image,0,Nil,(void*)data.Scan0,(uint)data.Stride,0);
            Check(Method<NewView>(device,7)(device,image,Nil,out view),"Texture resource");
            Method<Use>(context,54)(context,view);
            TextureBytes+=(long)t.w*t.h*16/3;
            return view;
        } finally{Drop(ref image);}
    }
    public void Resize(int w,int h) {
        if(w<=0||h<=0||(w==width && h==height && rt!=Nil))return;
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
    public void Dispose(){
        if(context!=Nil)Method<Reset>(context,110)(context);
        foreach(var pair in textures)Marshal.Release(pair.Value);textures.Clear();
        Drop(ref readback);Drop(ref rt);Drop(ref screen);Drop(ref swap);
        Drop(ref constant);Drop(ref blend);Drop(ref raster);Drop(ref sampler);Drop(ref ps);Drop(ref vs);Drop(ref context);Drop(ref device);
    }
}
