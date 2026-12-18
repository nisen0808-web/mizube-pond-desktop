// Cloud integration only. Both windows belong to this test process; the
// actual scanner runs in a second process to exercise the foreign-PID rule.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

static class ProcessWindow28 {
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
    static void Worker(IntPtr anchor,IntPtr app){
        var host=Assembly.LoadFrom("Mizube.exe").GetType("Host",true);
        var scan=(Scan)Delegate.CreateDelegate(typeof(Scan),host.GetMethod("ScanWindows",BindingFlags.Static|BindingFlags.NonPublic));
        Rectangle work=Rectangle.Empty;
        string op;
        while((op=Console.ReadLine())!=null){
            op=op.TrimStart('\uFEFF');
            Check(op=="initial" || op=="edge" || op=="touch" || op=="away" || op=="back" || op=="hidden","unknown operation");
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
            bool mostly,any;
            bool full=scan(anchor,area,true,true,out mostly,out any);
            int hr=visible?Cloak(app,14,out hidden,4):0;
            if(visible && (hr!=0 || hidden!=0)){
                Console.WriteLine("NO_DWM "+hr+"/"+hidden);
                continue;
            }
            bool expected=op=="initial" || op=="edge" || op=="back";
            Check(visible==(op!="hidden"),"visibility "+op);
            Check((visible && area.IntersectsWith(f))==expected,"geometry "+op);
            Check(!full && !mostly && any==expected,"scan "+op+" full="+full+" mostly="+mostly+" app="+any);
            Console.WriteLine("OK "+op+" app="+any);
        }
    }
    static bool RunStep(Process child,string op){
        child.StandardInput.WriteLine(op);child.StandardInput.Flush();
        var read=child.StandardOutput.ReadLineAsync();
        Check(read.Wait(12000),"probe timeout "+op);
        string line=read.Result;
        Check(line!=null,"probe exited "+op);
        line=line.TrimStart('\uFEFF');
        Console.WriteLine("native-window "+line);
        if(line.StartsWith("NO_DWM "))return false;
        Check(line.StartsWith("OK "+op+" ",StringComparison.Ordinal),"reply");
        return true;
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==2){Worker(new IntPtr(long.Parse(args[0])),new IntPtr(long.Parse(args[1])));return;}
        var anchor=Window(0x80);
        var app=Window(0);
        try{
            Place(app,anchor,Left);
            var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,anchor.ToInt64()+" "+app.ToInt64()){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                RedirectStandardInput=true,RedirectStandardOutput=true
            };
            using(var child=Process.Start(info)){
                bool ok;
                try{
                    ok=RunStep(child,"initial");
                    ok&=RunStep(child,"edge");ok&=RunStep(child,"touch");
                    Place(app,anchor,Left+900);ok&=RunStep(child,"away");
                    Place(app,anchor,Left);ok&=RunStep(child,"back");
                    ShowWindow(app,0);ok&=RunStep(child,"hidden");
                }finally{child.StandardInput.Close();}
                Check(child.WaitForExit(12000) && child.ExitCode==0,"probe process");
                Console.WriteLine(ok?"PASS native cross-process scanner: 6 transitions, including one pixel and move-away":
                                      "SKIP visible native transitions: DWM did not expose an uncloaked frame");
            }
        }finally{DestroyWindow(app);DestroyWindow(anchor);}
    }
}
