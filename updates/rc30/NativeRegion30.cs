// Cloud integration only. Both windows belong to this test process; the
// actual scanner runs in a second process to exercise the foreign-PID rule.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

static class NativeRegion30 {
    const int Left=-21900, Top=-18200;
    const uint Popup=0x80000000;
    const uint ShowNoActivate=0x50, NoMoveOrActivate=0x13;
    [StructLayout(LayoutKind.Sequential)]
    struct Box {public int l,t,r,b;public Rectangle Rect {get{return Rectangle.FromLTRB(l,t,r,b);}}}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr CreateWindowExW(int ex,string cls,string title,uint style,int x,int y,int w,int h,
                                          IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int how);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box box);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloak(IntPtr h,int attr,out int state,int bytes);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Bounds(IntPtr h,int attr,out Box value,int bytes);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h,IntPtr r,bool repaint);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr r);
    [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dst,IntPtr a,IntPtr b,int mode);
    [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr hwnd,out Box box);
    [DllImport("user32.dll",SetLastError=true)] static extern uint GetGuiResources(IntPtr process,uint flags);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    static void Cut(IntPtr app,int pixel){
        IntPtr ring=CreateRectRgn(0,0,160,96),hole=CreateRectRgn(40,20,120,76),dot=IntPtr.Zero;
        try{
            Check(ring!=IntPtr.Zero && hole!=IntPtr.Zero,"allocate ring");
            Check(CombineRgn(ring,ring,hole,4)==3,"hole"); // RGN_DIFF
            if(pixel!=0){
                dot=pixel==1?CreateRectRgn(40,20,41,21):CreateRectRgn(119,75,120,76);
                Check(dot!=IntPtr.Zero && CombineRgn(ring,ring,dot,2)==3,"dot"); // RGN_OR
            }
            Check(SetWindowRgn(app,ring,false)!=0,"apply shape");
            ring=IntPtr.Zero; // transfer to USER only on success
        }finally{
            if(ring!=IntPtr.Zero)DeleteObject(ring);
            if(hole!=IntPtr.Zero)DeleteObject(hole);
            if(dot!=IntPtr.Zero)DeleteObject(dot);
        }
        Thread.Sleep(45);
    }
    delegate bool Scan(IntPtr anchor,Rectangle area,bool apps,bool stop,out bool mostly,out bool any);
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static IntPtr Window(int style){
        IntPtr h=CreateWindowExW(style,"STATIC","",Popup,Left,Top,160,96,
            IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        Check(h!=IntPtr.Zero,"native test HWND");
        return h;
    }
    static void Place(IntPtr app,IntPtr anchor,int x){
        Check(SetWindowPos(app,IntPtr.Zero,x,Top,160,96,ShowNoActivate),"move test window");
        Check(SetWindowPos(anchor,app,0,0,0,0,NoMoveOrActivate),"anchor");
        Thread.Sleep(45);
    }
    static readonly string[] Steps={"initial","ring","top-pixel","clear","last-pixel","stress","restore"};
    static string Stress(Scan scan,IntPtr anchor,Rectangle area){
        // Keep one test region alive so a zero result cannot mask a failed API.
        var sentinel=CreateRectRgn(0,0,3,3);
        Check(sentinel!=IntPtr.Zero,"sentinel");
        try{
            using(var self=Process.GetCurrentProcess()){
                for(int i=0;i<64;i++)Gap(scan,anchor,area);
                GdiFlush();
                var handle=self.Handle;uint start=GetGuiResources(handle,0),peak=start,end=start;
                Check(start>0,"cannot read GDI count");
                for(int i=0;i<16;i++){
                    for(int j=0;j<256;j++)Gap(scan,anchor,area);
                    GdiFlush();
                    end=GetGuiResources(handle,0);Check(end>0,"GDI sample");
                    peak=Math.Max(peak,end);
                }
                Check(end<=start+1 && peak<=start+1,"region leak");
                return " checks=4096 gdiStart="+start+" gdiPeak="+peak+" gdiEnd="+end;
            }
        }finally{DeleteObject(sentinel);}
    }
    static void Gap(Scan scan,IntPtr anchor,Rectangle area){
        bool mostly,app;
        Check(!scan(anchor,area,true,true,out mostly,out app) && !mostly && !app,"hole changed");
    }
    static void Worker(IntPtr anchor,IntPtr app,string eventName){
        Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true});
        var host=Assembly.LoadFrom("Mizube.exe").GetType("Host",true);
        var scan=(Scan)Delegate.CreateDelegate(typeof(Scan),host.GetMethod("ScanWindows",BindingFlags.Static|BindingFlags.NonPublic));
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var rt=host.GetNestedType("Runner",BindingFlags.NonPublic);
        var runner=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(rt);
        GC.SuppressFinalize(runner);
        rt.GetField("pauseOnWindow",flags).SetValue(runner,true);
        var method=rt.GetMethod("HoldForWindows",flags);var state=rt.GetField("windowPaused",flags);
        Func<double,bool,bool,bool> hold=delegate(double time,bool active,bool menu){
            bool paused=(bool)method.Invoke(runner,new object[]{time,active,menu});
            state.SetValue(runner,paused);return paused;
        };
        using(var step=EventWaitHandle.OpenExisting(eventName))
        foreach(string op in Steps){
            Check(step.WaitOne(35000),"sync "+op);
            Box outer=new Box(),box;int hidden;
            Check(IsWindowVisible(app) && GetWindowRect(app,out outer),"window");
            Check(Cloak(app,14,out hidden,4)==0 && hidden==0,"cloaked");
            var area=new Rectangle(outer.l+40,outer.t+20,80,56);
            bool shaped=op!="initial" && op!="restore";
            if(shaped)Check(GetWindowRgnBox(app,out box)==3 && box.l==0 && box.t==0 && box.r==160 && box.b==96,"native region kind");
            bool expected=!shaped || op=="top-pixel" || op=="last-pixel";
            bool mostly,any;
            bool full=scan(anchor,area,true,true,out mostly,out any);
            // The uncut 160x96 control completely covers our 80x56 work
            // rectangle. Cutting the hole removes that coverage even when
            // one pixel still triggers the application rule.
            Check(full==(!shaped) && !mostly && any==expected,
                  "short scan "+op+" app="+any+" full="+full+" mostly="+mostly);
            if(shaped){
                bool deep;
                Check(!scan(anchor,area,true,false,out mostly,out deep) && !mostly && deep==expected,"full scan "+op);
                Check(!scan(anchor,area,false,false,out mostly,out deep) && !mostly && !deep,"shape used as solid");
            }
            string data="";
            if(op=="initial")Check(hold(1,any,false),"pause");
            if(op=="ring")Check(hold(2,any,false) && hold(2.179,any,false) && !hold(2+.18,any,false),"clear deadline");
            if(op=="top-pixel")Check(hold(3,any,false),"re-enter");
            if(op=="clear")Check(hold(4,any,false) && hold(4.3,any,true) && hold(5,any,false),"menu hold");
            if(op=="last-pixel")Check(hold(5.1,any,false),"cancel stale deadline");
            if(op=="stress"){
                Check(hold(6,any,false) && !hold(6.25,any,false),"second clear");
                data=Stress(scan,anchor,area);
            }
            Console.WriteLine("OK "+op+" app="+any+" full="+full+data);
        }
    }
    static bool RunStep(Process child,EventWaitHandle step,string op){
        Check(step.Set(),"notify "+op);
        var read=child.StandardOutput.ReadLineAsync();
        Check(read.Wait(35000),"probe timeout "+op);
        string line=read.Result;
        Check(line!=null,"probe exited "+op);
        Console.WriteLine("native-window "+line);
        if(line.StartsWith("NO_DWM "))return false;
        Check(line.StartsWith("OK "+op+" ",StringComparison.Ordinal),"reply");
        return true;
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==3){Worker(new IntPtr(long.Parse(args[0])),new IntPtr(long.Parse(args[1])),args[2]);return;}
        var anchor=Window(0x80);
        var app=Window(0);
        string eventName="MizubeRegion30_"+Guid.NewGuid().ToString("N");
        try{
            Place(app,anchor,Left);
            var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,anchor.ToInt64()+" "+app.ToInt64()+" "+eventName){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                RedirectStandardOutput=true,StandardOutputEncoding=System.Text.Encoding.UTF8
            };
            using(var step=new EventWaitHandle(false,EventResetMode.AutoReset,eventName))
            using(var child=Process.Start(info)){
                bool ok=true;
                foreach(string op in Steps){
                    if(op=="ring" || op=="clear" || op=="stress")Cut(app,0);
                    if(op=="top-pixel")Cut(app,1);
                    if(op=="last-pixel")Cut(app,2);
                    if(op=="restore")Check(SetWindowRgn(app,IntPtr.Zero,false)!=0,"restore");
                    ok&=RunStep(child,step,op);
                }
                Check(child.WaitForExit(12000) && child.ExitCode==0,"probe process");
                Check(ok,"missing native evidence from DWM");
                Console.WriteLine("PASS RC30 native region scanner: "+Steps.Length+" transitions; 179/180ms, menu and reopen verified");
            }
        }finally{DestroyWindow(app);DestroyWindow(anchor);}
    }
}
