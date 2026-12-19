// Framework64 csc /nologo /platform:x64 /define:PROBE41,PROBE67 qa\Gpu67.cs src\GpuMemorySample.cs
// Optional /native creates a windowless D3D11 hardware device and queries its own allocation.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Reflection;

class Gpu67 {
    [DllImport("d3d11.dll",ExactSpelling=true)]
    static extern int D3D11CreateDevice(IntPtr adapter,uint driver,IntPtr software,uint flags,
        IntPtr levels,uint count,uint version,out IntPtr device,out int selected,out IntPtr context);
    [StructLayout(LayoutKind.Sequential)]
    struct Tex {
        public int width,height,mips,arraySize,format,samples,quality,usage,bind,cpu,misc;
    }
    delegate int CreateTexture(IntPtr dev,ref Tex desc,IntPtr data,out IntPtr texture);
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);}
    static bool Missing(int pid,out long a,out long b){a=b=0;return false;}
    static int pid;
    static void Read(){
        long d,s;
        Check(!GpuMemorySample.TryRead(pid,out d,out s),"DXGI must not be reported as PDH");
    }
    static void Simulate(){
        int calls=0;
        long a,b;
        var adapter=new GpuMemorySample.Adapter67(42);
        GpuMemorySample.Fake39=Missing;
        GpuMemorySample.Fake67=delegate(long luid,out long l,out long n){
            ++calls;l=1024;n=512;return luid==42;
        };
        GpuMemorySample.Select67(adapter);
        Check(!GpuMemorySample.TryRead(int.MaxValue,out a,out b) && calls==0,"foreign PID");
        for(int i=0;i<100;i++)Read();
        Check(calls==1 && GpuMemorySample.Snapshot67(pid,out a,out b) && a==1024 && b==512,
              "100 requests coalesce and remain separate");
        Check(!GpuMemorySample.Snapshot67(int.MaxValue,out a,out b) && a==-1 && b==-1,"wrong PID");
        GpuMemorySample.Forget67(adapter);
        Check(!GpuMemorySample.Snapshot67(pid,out a,out b),"retired adapter");
        GpuMemorySample.Select67(new GpuMemorySample.Adapter67(43));
        Read();
        Check(!GpuMemorySample.Snapshot67(pid,out a,out b) && a==-1 && b==-1,"failed fallback");
        GpuMemorySample.Fake67=delegate(long luid,out long l,out long n){l=long.MaxValue;n=1;return true;};
        GpuMemorySample.Select67(adapter);
        Read();
        Check(!GpuMemorySample.Snapshot67(pid,out a,out b),"bad combined usage");
        using(var entered=new ManualResetEvent(false))
        using(var resume=new ManualResetEvent(false)){
            GpuMemorySample.Fake67=delegate(long luid,out long l,out long n){
                entered.Set();resume.WaitOne(5000);l=2048;n=0;return true;
            };
            GpuMemorySample.Select67(new GpuMemorySample.Adapter67(42));
            var worker=new Thread(Read);worker.Start();
            try{
                Check(entered.WaitOne(3000),"worker start");
                GpuMemorySample.Select67(adapter);
                Check(!GpuMemorySample.Snapshot67(pid,out a,out b),"adapter change during read");
            }finally{resume.Set();Check(worker.Join(3000),"worker drained");}
            Check(!GpuMemorySample.Snapshot67(pid,out a,out b),"retired result ignored");
        }
        GpuMemorySample.Fake39=delegate(int p,out long d,out long s){d=8;s=9;return true;};
        GpuMemorySample.Fake67=delegate(long luid,out long l,out long n){calls++;l=0;n=0;return true;};
        int previous=calls;
        GpuMemorySample.Select67(new GpuMemorySample.Adapter67(43));
        Check(GpuMemorySample.TryRead(pid,out a,out b) && a==8 && b==9 && previous==calls &&
            !GpuMemorySample.Snapshot67(pid,out a,out b),"primary remains authoritative");
        GpuMemorySample.Select67(null);
        GpuMemorySample.Fake39=null;GpuMemorySample.Fake67=null;
        Console.WriteLine("PASS RC67 PID isolation, source separation, coalescing, unavailable/overflow, adapter swap and primary recovery");
    }
    static void Native(){
        IntPtr device=IntPtr.Zero,context=IntPtr.Zero,dxgi=IntPtr.Zero,tex=IntPtr.Zero;
        GpuMemorySample.Adapter67 id=null;
        try{
            int level;
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,
                out device,out level,out context));
            var guid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref guid,out dxgi));
            id=GpuMemorySample.Identify67(dxgi);
            Check(id!=null,"renderer adapter");
            GpuMemorySample.Select67(id);
            var t=new Tex{width=4096,height=4096,mips=1,arraySize=1,format=87,samples=1,bind=32};
            var create=(CreateTexture)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(Marshal.ReadIntPtr(device),5*IntPtr.Size),typeof(CreateTexture));
            Marshal.ThrowExceptionForHR(create(device,ref t,IntPtr.Zero,out tex));
            long a,b;
            GpuMemorySample.Fake39=Missing;
            // A foreign PID forces a fresh attempt after the synthetic primary result.
            GpuMemorySample.TryRead(int.MaxValue,out a,out b);
            var timer=Stopwatch.StartNew();
            Read();timer.Stop();
            Check(GpuMemorySample.Recent67(pid,out a,out b) && a>=0 && b>=0 && a+b>0,"DXGI memory");
            Console.WriteLine("PASS RC67 D3D11 hardware with forced PDH miss, DXGI node 0 local={0} nonlocal={1} bytes, queryMs={2}",
                a,b,timer.ElapsedMilliseconds);
            GpuMemorySample.Fake39=null;
            GpuMemorySample.TryRead(int.MaxValue,out a,out b);
            bool pdh=GpuMemorySample.TryRead(pid,out a,out b);
            bool fallback=GpuMemorySample.Snapshot67(pid,out a,out b);
            Check(pdh!=fallback,"native selection");
            Console.WriteLine("PASS RC67 actual selected source "+(pdh?"PDH":"DXGI"));
        }finally{
            GpuMemorySample.Forget67(id);GpuMemorySample.Fake39=null;
            foreach(var handle in new[]{tex,dxgi,context,device})if(handle!=IntPtr.Zero)Marshal.Release(handle);
        }
    }
    // Optional /budget <Mizube.exe> inspects production code without launching a desktop.
    static void Budget(string path){
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var t=Assembly.LoadFrom(path).GetType("Renderer+Budget36",true);
        var watch=Activator.CreateInstance(t,true);
        var observe=t.GetMethod("ObserveVideo67",flags);
        var raised=t.GetMethod("Raised",flags);
        var trend=t.GetField("trend",flags).GetValue(watch);
        var level=trend.GetType().GetMethod("Level",flags);
        for(int i=0;i<10;i++){
            double now=30*(i+1);
            bool fallback=i>=3 && i<9;
            long megabytes=i==0?8:i<3?300:i<6?950:i<9?1350:2400;
            observe.Invoke(watch,new object[]{now,true,fallback,megabytes<<20,0L});
            bool pressure=(bool)raised.Invoke(watch,new object[]{now});
            int detected=(int)level.Invoke(trend,new object[]{now});
            Check(pressure==(i==8) && detected==0,"source changes reset both growth baselines, sample "+i);
        }
        Console.WriteLine("PASS RC67 PDH and DXGI baselines are separate, sustained DXGI pressure still triggers");
    }
    static void Main(string[] args){
        using(var p=Process.GetCurrentProcess())pid=p.Id;
        Simulate();
        if(Array.IndexOf(args,"/native")>=0)Native();
        int i=Array.IndexOf(args,"/budget");
        if(i>=0)Budget(args[i+1]);
    }
}
