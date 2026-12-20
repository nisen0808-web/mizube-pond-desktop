// Build standalone x64 with /r:System.Windows.Forms.dll /r:System.Drawing.dll.
// SaverHandoff24.exe path-to-Mizube.exe [cycles]. Use one process per build.
// No Runner.Start/Step, Explorer calls, real saver, user settings or visible windows.
// A private lease pair drives the real Runner.YieldToSaver/Load path. A hidden
// window receives real DXGI presents. The saver itself does not render here.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

static class SaverHandoff24 {
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    const int W=7680,H=2160;
    static Assembly app;
    static bool modern;
    static MethodInfo draw,memory;
    static byte[] pixels;
    static string reference;
    static int baseline;
    static void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
    static object Get(object o,string name){return o.GetType().GetField(name,F).GetValue(o);}
    static void Set(object o,string name,object value){o.GetType().GetField(name,F).SetValue(o,value);}
    static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,F).Invoke(o,args);}
    static bool Flag(object o,string name){return (bool)o.GetType().GetProperty(name,F).GetValue(o,null);}
    static IntPtr Ptr(object o,string name){return (IntPtr)Get(o,name);}
    static IDisposable New(string type,params object[] args){
        return (IDisposable)Activator.CreateInstance(app.GetType(type,true),F & ~BindingFlags.Static,null,args,null);
    }
    sealed class Hidden : NativeWindow,IDisposable {
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr handle,out Rectangle size);
        internal Hidden(){
            CreateHandle(new CreateParams{Style=unchecked((int)0x88000000),ExStyle=0x08000080,
                X=-26000,Y=-26000,Width=W,Height=H});
            Verify();
        }
        internal void Verify(){
            Rectangle rect;
            Check(Handle!=IntPtr.Zero && !IsWindowVisible(Handle) &&
                GetClientRect(Handle,out rect) && rect.Size==new Size(W,H),"Expected hidden native-sized client");
        }
        public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
    }
    static long firstPrivate65,peakPrivate65,lastPrivate65;
    static TimeSpan firstCpu65;
    static int Sample(Process self,string label,int cycle){
        Thread.Sleep(250);
        object[] values={self.Id,0L,0L};
        bool measured=(bool)memory.Invoke(null,values);
        self.Refresh();
        int handles=self.HandleCount;
        long bytes=self.PrivateMemorySize64;
        if(label=="initial")firstCpu65=self.TotalProcessorTime;
        if(label=="resumed"){
            if(cycle==0)firstPrivate65=bytes;
            peakPrivate65=Math.Max(peakPrivate65,bytes);lastPrivate65=bytes;
        }
        Console.WriteLine("privateMiB={0:F2} totalCpuMsSinceInitial={1:F1}",bytes/1048576.0,
            (self.TotalProcessorTime-firstCpu65).TotalMilliseconds);
        if(label=="resumed" && cycle==0)baseline=handles;
        Console.WriteLine("{0}={1} handles={2} threads={3} dedicatedMiB={4} sharedMiB={5}",label,cycle,
            handles,self.Threads.Count,measured?((long)values[1]/1048576.0).ToString("F2"):"NA",
            measured?((long)values[2]/1048576.0).ToString("F2"):"NA");
        return handles;
    }
    static object Load(object runner,object desktop,Hidden window){
        Check((bool)Call(desktop,"DrawingPresent") && !(bool)Call(desktop,"SaverPresent"),"No exclusive drawing lease");
        var watch=Stopwatch.StartNew();
        object parked=Get(runner,"renderer");
        if(parked!=null){
            Check(modern && Flag(parked,"Parked"),"Unparked device before handoff");
            while(!(bool)Call(runner,"RestoreForSaver",W,H)){
                if(watch.Elapsed.TotalSeconds>60)throw new TimeoutException("Refill failed");
                Check(Get(runner,"renderer")==parked && Flag(parked,"Parked") && Flag(parked,"Pooled") &&
                    Ptr(parked,"swap")==IntPtr.Zero && Ptr(parked,"screen")==IntPtr.Zero,
                    "Partial publication before handoff");
                Thread.Sleep(2);
            }
            Check(Get(runner,"renderer")==parked && !Flag(parked,"Parked") && !(bool)Get(runner,"waking"),
                "Retained device failed to refill before Load");
        }
        Call(runner,"Load",window.Handle,W,H);
        object r=Get(runner,"renderer");
        Check(Flag(r,"Pooled") && (bool)Get(r,"nativeTiles") && Flag(r,"DeviceHealthy"),"Expected native hardware tiles");
        Check(Ptr(r,"swap")!=IntPtr.Zero && Ptr(r,"screen")!=IntPtr.Zero && Ptr(r,"rt")!=IntPtr.Zero,
            "Missing render target after attachment");
        object bank=Get(r,"tiles");
        Check(!Flag(r,"Parked") && Ptr(bank,"storage")!=IntPtr.Zero && (int)Get(bank,"loaded")==60,
            "Partial scene after handoff");
        draw.Invoke(r,new object[]{81.1,81.1,false});
        Check(Flag(r,"DeviceHealthy"),"Lost device during hidden Present");
        window.Verify();
        // A DISCARD swap chain need not retain pixels after Present. For a
        // second test draw only, skip Present without detaching the render target.
        IntPtr swap=Ptr(r,"swap");
        try{
            Set(r,"swap",IntPtr.Zero);
            draw.Invoke(r,new object[]{81.1,81.1,false});
            pixels=(byte[])Call(r,"Capture",(object)pixels);
        }finally{Set(r,"swap",swap);}
        Check(pixels.Length==W*H*4,"Unexpected capture dimensions");
        using(var hash=SHA256.Create()){
            string digest=Convert.ToBase64String(hash.ComputeHash(pixels));
            if(reference==null){reference=digest;Console.WriteLine("frame 81.1 "+digest);}
            Check(digest==reference,"Frame changed after reattachment: "+digest);
        }
        return r;
    }
    static void Test(int rounds){
        string key=@"Local\Mizube.HandoffQA."+Guid.NewGuid().ToString("N");
        using(var self=Process.GetCurrentProcess())
        using(var desk=New("SaverLease",key))
        using(var window=new Hidden())
        using(var run=New("Host+Runner",false,null,null)){
            Set(run,"desktopLease",desk);
            Check((bool)Call(desk,"TryDrawing"),"Private drawing lease not acquired");
            object r=Load(run,desk,window);
            Sample(self,"initial",-1);
            int last=0;
            for(int i=0;i<=rounds;i++){
                object old=r,bank=Get(old,"tiles");
                IntPtr device=Ptr(old,"device");
                double now=i*4+1;
                Call(run,"Suspend",false);
                using(var saver=New("SaverLease",key)){
                    Check((bool)Call(saver,"TrySaver") && (bool)Call(saver,"DrawingPresent"),"Missing handoff request");
                    Check((bool)Call(run,"YieldToSaver",now) && (bool)Call(run,"YieldToSaver",now+1),
                        "Desktop did not stay yielded");
                    Check(!(bool)Call(saver,"DrawingPresent") && (bool)Call(saver,"SaverPresent") &&
                        !(bool)Call(desk,"TryDrawing"),"Double ownership");
                    Check((bool)Get(run,"suspended") && !(bool)Get(run,"waking") &&
                        !Flag(Get(run,"replacement"),"Pending"),"Desktop still active");
                    foreach(string field in new[]{"screen","rt","swap","readback","skyView","skyTarget","nextSkyView","nextSkyTarget"})
                        Check(Ptr(old,field)==IntPtr.Zero,"Retained "+field);
                    Check(Ptr(bank,"storage")==IntPtr.Zero,"Retained full scene pool");
                    if(modern){
                        Check(Get(run,"renderer")==old && Flag(old,"Parked") && Flag(old,"Pooled") &&
                            Flag(old,"DeviceHealthy") && Ptr(old,"device")==device,"Expected parked device");
                    }else Check(Get(run,"renderer")==null && Ptr(old,"device")==IntPtr.Zero,"Expected RC23 full release");
                    window.Verify();
                    Sample(self,"yielded",i);
                }
                double scene=(double)Get(run,"position"),sky=(double)Get(run,"skyPosition");
                Check(!(bool)Call(run,"YieldToSaver",now+2),"No drawing lease after saver exit");
                r=Load(run,desk,window);
                Check(modern?(r==old && Ptr(r,"device")==device):r!=old,"Wrong device identity after resume");
                Check(scene==(double)Get(run,"position") && sky==(double)Get(run,"skyPosition"),"Clocks advanced");
                last=Sample(self,"resumed",i);
            }
            Console.WriteLine("resumed privateMiB first={0:F2} last={1:F2} max={2:F2}",
                firstPrivate65/1048576.0,lastPrivate65/1048576.0,peakPrivate65/1048576.0);
            if(modern && rounds>=6){
                Check(last-baseline<100,"Repeated handoffs retained >=100 handles");
                Check(lastPrivate65-firstPrivate65<256L*1048576,"Repeated handoffs retained >=256 MiB");
            }
            Console.WriteLine("PASS warmup=1 cycles={0} reused={1} handlesDelta={2} matchingFrames={3}",
                rounds,modern,last-baseline,rounds+2);
            if(modern)EdgeCases(run,desk,window,key,self);
        }
    }
    static void Visit(object run,string key,double time){
        using(var s=New("SaverLease",key)){
            Check((bool)Call(s,"TrySaver") && (bool)Call(run,"YieldToSaver",time) &&
                !(bool)Call(s,"DrawingPresent"),"Failed to yield");
        }
        Check(!(bool)Call(run,"YieldToSaver",time+1),"Failed to resume");
    }
    static void EdgeCases(object run,object desk,Hidden window,string key,Process self){
        object r=Get(run,"renderer");
        Visit(run,key,500);
        Check(!(bool)Call(run,"RestoreForSaver",W,H),"Unexpected instant refill");
        Visit(run,key,502);
        Check(!Flag(r,"PoolLoading") && Flag(r,"Parked"),"Decode not cancelled");
        var wait=Stopwatch.StartNew();
        while(Ptr(Get(r,"tiles"),"storage")==IntPtr.Zero){
            Check(!(bool)Call(run,"RestoreForSaver",W,H) && wait.Elapsed.TotalSeconds<30,"Cannot stage partial upload");
            Thread.Sleep(2);
        }
        Visit(run,key,504);
        Check(!Flag(r,"PoolLoading") && Flag(r,"Parked") && Ptr(Get(r,"tiles"),"storage")==IntPtr.Zero,
            "Second saver interrupted partial upload");
        Check(Load(run,desk,window)==r,"Cancelled refill did not recover");
        Console.WriteLine("PASS reentry before mapping and during upload, exact frame restored");
        Visit(run,key,506);
        Check((bool)Call(run,"RestoreForSaver",1920,540) && Get(run,"renderer")==null && Ptr(r,"device")==IntPtr.Zero,
            "Unsafe retained mip levels after resolution change");
        r=Load(run,desk,window);
        Visit(run,key,508);
        var efficient=r.GetType().GetField("EfficientGraphics",F);
        efficient.SetValue(null,true);
        try{Check((bool)Call(run,"RestoreForSaver",W,H) && Get(run,"renderer")==null && Ptr(r,"device")==IntPtr.Zero,
            "Quality switch retained old renderer");}
        finally{efficient.SetValue(null,false);}
        Console.WriteLine("PASS different output and changed quality take cold path");
        r=Load(run,desk,window);
        var power=New("DesktopPower");
        Set(run,"power",power);
        foreach(string field in new[]{"locked","disconnected","sleeping","off"})Set(power,field,false);
        using(var s=New("SaverLease",key)){
            Check((bool)Call(s,"TrySaver") && (bool)Call(run,"YieldToSaver",510d),"No sleep handoff");
            Set(power,"off",true);Call(run,"YieldToSaver",511d);
            Call(run,"YieldToSaver",540d);
            Check(Get(run,"renderer")==r,"Released before hidden deadline");
            Set(power,"off",false);Call(run,"YieldToSaver",540.5);
            Set(power,"locked",true);Call(run,"YieldToSaver",541d);
            Set(power,"disconnected",true);Set(power,"locked",false);
            Call(run,"YieldToSaver",570.5);
            Check(Get(run,"renderer")==r,"Interrupted sleep did not reset deadline");
            Call(run,"YieldToSaver",571d);
            Check(Get(run,"renderer")==null && Ptr(r,"device")==IntPtr.Zero &&
                  !(bool)Call(s,"DrawingPresent"),"Long continuous sleep did not release");
            Sample(self,"afterHidden",30);
            Set(power,"disconnected",false);
        }
        Check(!(bool)Call(run,"YieldToSaver",572d),"Long sleep lease held");
        Check(Load(run,desk,window)!=r,"Long sleep reused old device");
        Console.WriteLine("PASS 30s simulated hidden deadline, overlap, reset, release, cold recovery");
    }
    [STAThread] static int Main(string[] args){
        try{
            Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            int rounds=args.Length==2?Int32.Parse(args[1]):6;
            Check(args.Length>=1 && args.Length<=2 && rounds>=1 && rounds<=64,"Expected binary [1..64 cycles]");
            app=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            string version=FileVersionInfo.GetVersionInfo(app.Location).ProductVersion;
            modern=version=="3.1.0-rc.67" || version=="3.1.0-rc.68" || version=="3.1.0-rc.70";
            Check(modern || version=="3.1.0-rc.23","Expected RC23, RC67, RC68 or RC70");
            Console.WriteLine("version="+version+" hidden=7680x2160");
            draw=app.GetType("Renderer",true).GetMethod("Draw",new Type[]{typeof(double),typeof(double),typeof(bool)});
            memory=app.GetType("GpuMemorySample",true).GetMethod("TryRead",F);
            Test(rounds);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

