// Cloud integration only. Both windows belong to this test process; the
// actual scanner runs in a second process to exercise the foreign-PID rule.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

static class NativeWindow29 {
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
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int n);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int Change(IntPtr h,int n,int style);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    static void Region(IntPtr app,int width){
        var r=width<0?IntPtr.Zero:CreateRectRgn(0,0,width,96);
        Check(width<0 || r!=IntPtr.Zero,"region");
        // SetWindowRgn transfers ownership to Windows only on success.
        if(SetWindowRgn(app,r,false)==0){
            if(r!=IntPtr.Zero)DeleteObject(r);
            throw new Exception("SetWindowRgn");
        }
        Thread.Sleep(45);
    }
    static void Opacity(IntPtr app,byte alpha){
        int style=Style(app,-20);
        if((style&0x80000)==0)Change(app,-20,style|0x80000);
        Check(SetLayeredWindowAttributes(app,0,alpha,2),"opacity");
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
    // Use a named, per-run event for synchronization. This avoids differences
    // between the console code pages of the runner and its hidden child.
    static readonly string[] Steps={"initial","edge","touch","away","back","clip-touch","clip-pixel","clip-empty","restored","zero-alpha","nonzero-alpha","hidden"};
    static void Worker(IntPtr anchor,IntPtr app,string eventName){
        Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true});
        var host=Assembly.LoadFrom("Mizube.exe").GetType("Host",true);
        var scan=(Scan)Delegate.CreateDelegate(typeof(Scan),host.GetMethod("ScanWindows",BindingFlags.Static|BindingFlags.NonPublic));
        Rectangle work=Rectangle.Empty;
        using(var step=EventWaitHandle.OpenExisting(eventName))
        foreach(string op in Steps){
            Check(step.WaitOne(12000),"probe request timeout "+op);
            Check(op=="initial" || !work.IsEmpty,"test area not initialized");
            Box outer,extended;int hidden=0;
            Check(GetWindowRect(app,out outer),"rect");
            bool visible=IsWindowVisible(app);
            Rectangle f=outer.Rect;
            if(visible && Bounds(app,9,out extended,16)==0)f=Rectangle.Intersect(f,extended.Rect);
            if(op=="initial")work=Rectangle.Inflate(f,70,70);
            Rectangle area=work;
            if(op=="edge")area=new Rectangle(f.Right-1,f.Top,200,f.Height);
            if(op=="touch")area=new Rectangle(f.Right,f.Top,200,f.Height);
            if(op.StartsWith("clip-",StringComparison.Ordinal))
                area=new Rectangle(outer.l+64,outer.t,200,96);
            bool mostly,any;
            bool full=scan(anchor,area,true,true,out mostly,out any);
            int hr=visible?Cloak(app,14,out hidden,4):0;
            if(visible && (hr!=0 || hidden!=0)){
                Console.WriteLine("NO_DWM "+hr+"/"+hidden);
                continue;
            }
            bool expected=op=="initial" || op=="edge" || op=="back" || op=="clip-pixel" ||
                          op=="restored" || op=="nonzero-alpha";
            Check(visible==(op!="hidden"),"visibility "+op);
            if(!op.StartsWith("clip-",StringComparison.Ordinal) && op!="zero-alpha")
                Check((visible && area.IntersectsWith(f))==expected,"geometry "+op);
            Check(!full && !mostly && any==expected,"scan "+op+" full="+full+" mostly="+mostly+" app="+any);
            Console.WriteLine("OK "+op+" app="+any);
        }
    }
    static bool RunStep(Process child,EventWaitHandle step,string op){
        Check(step.Set(),"notify "+op);
        var read=child.StandardOutput.ReadLineAsync();
        Check(read.Wait(12000),"probe timeout "+op);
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
        string eventName="MizubeVerify29_"+Guid.NewGuid().ToString("N");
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
                    if(op=="away")Place(app,anchor,Left+900);
                    if(op=="back")Place(app,anchor,Left);
                    if(op=="clip-touch")Region(app,64);
                    if(op=="clip-pixel")Region(app,65);
                    if(op=="clip-empty")Region(app,0);
                    if(op=="restored")Region(app,-1);
                    if(op=="zero-alpha")Opacity(app,0);
                    if(op=="nonzero-alpha")Opacity(app,1);
                    if(op=="hidden")ShowWindow(app,0);
                    ok&=RunStep(child,step,op);
                }
                Check(child.WaitForExit(12000) && child.ExitCode==0,"probe process");
                Check(ok,"missing native evidence from DWM");
                Console.WriteLine("PASS RC29 native cross-process scanner: "+Steps.Length+" transitions including clips and opacity");
            }
        }finally{DestroyWindow(app);DestroyWindow(anchor);}
    }
}
