using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class SaverTest {
    const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic;
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly Type lease=typeof(Host).Assembly.GetType("SaverLease",true);
    static void Require(bool ok,string name){if(!ok)throw new Exception(name);}
    static void Command(char want,long handle,params string[] argv){
        object[] a={argv,IntPtr.Zero};
        char actual=(char)typeof(Host).GetMethod("SaverCommand",Static).Invoke(null,a);
        Require(actual==want && ((IntPtr)a[1]).ToInt64()==handle,"command "+String.Join(" ",argv));
    }
    static IDisposable Lease(string name){
        return (IDisposable)Activator.CreateInstance(lease,Instance,null,new object[]{name},null);
    }
    static bool Call(object instance,string name){
        object value=lease.GetMethod(name,Instance).Invoke(instance,null);
        return value!=null && (bool)value;
    }
    static void Logic(){
        Command('c',0);Command('c',0,"/C");Command('c',342,"/C:342");Command('s',0,"/s");Command('s',0,"-S");
        Command('p',4294967297,"/p","4294967297");Command('p',123,"/p:123");
        Command('?',0,"/p");Command('?',0,"/p:0");Command('?',0,"/s","42");Command('?',0,"--enable-startup");
        Command('?',0,"/p","-1");Command('?',0,"/p:123","33");Command('?',0,"/p","not-a-handle");
        var filter=(Func<int,Point,Point,bool>)Delegate.CreateDelegate(typeof(Func<int,Point,Point,bool>),typeof(Host).GetMethod("ExitInput",Static));
        Require(!filter(512,Point.Empty,new Point(1,1)) && filter(512,Point.Empty,new Point(0,-3)),"movement jitter");
        foreach(int msg in new[]{256,260,513,516,519,522,523,526,576,582})Require(filter(msg,Point.Empty,Point.Empty),"input "+msg);
        string id=@"Local\Mizube.Test."+Guid.NewGuid().ToString("N");
        using(var wall=Lease(id))using(var preview=Lease(id)){
            for(int n=0;n<30;n++){
                Require(Call(wall,"TryDrawing") && Call(preview,"TryDrawing"),"shared drawing");
                using(var full=Lease(id))using(var duplicate=Lease(id)){
                    Require(Call(full,"TrySaver") && !Call(duplicate,"TrySaver"),"one saver");
                    Require(Call(wall,"SaverPresent") && Call(full,"DrawingPresent"),"pending release");
                    Call(wall,"LeaveDrawing");
                    Require(Call(full,"DrawingPresent"),"second viewer still active");
                    Call(preview,"LeaveDrawing");
                    Require(!Call(full,"DrawingPresent") && !Call(wall,"TryDrawing"),"exclusive rendering");
                }
                Require(!Call(wall,"SaverPresent"),"no stale pause");
            }
        }
        Console.WriteLine("PASS .scr parser, input filters and 30 lease cycles");
    }

    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr window,int flag);
    [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rectangle bounds);
    [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(int tid);
    [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("kernel32.dll")]static extern int GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr h,int index,System.Text.StringBuilder name,int size,out int needed);
    static Process Start(string arg){
        return Process.Start(new ProcessStartInfo(Path.GetFullPath("Mizube.scr"),arg){UseShellExecute=false});
    }
    static bool Until(Func<bool> test,int max){
        var sw=Stopwatch.StartNew();
        do{Application.DoEvents();if(test())return true;Thread.Sleep(20);}while(sw.ElapsedMilliseconds<max);
        return false;
    }
    static void Preview(){
        using(var parent=new Panel{Size=new Size(240,100)})
        using(var proc=Start("/p "+parent.Handle.ToInt64())){
            try{
                IntPtr h=IntPtr.Zero;
                Require(Until(delegate{h=GetWindow(parent.Handle,5);return h!=IntPtr.Zero;},7000),"preview child absent");
                int pid;GetWindowThreadProcessId(h,out pid);
                Require(pid==proc.Id,"child process");
                parent.Size=new Size(270,108);
                Require(Until(delegate{Rectangle r;return GetClientRect(h,out r) && r.Width==270 && r.Height==108;},3000),"parent resize");
                parent.Dispose();
                Require(Until(()=>proc.HasExited,4000) && proc.ExitCode==0,"preview did not exit cleanly");
                Console.WriteLine("PASS .scr real /p child, resize and exit on parent loss");
            }finally{if(!proc.HasExited)proc.Kill();}
        }
    }
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc cb,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr w,System.Text.StringBuilder b,int n);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    static IntPtr FindSaver(int pid){
        IntPtr found=IntPtr.Zero;
        EnumWindows(delegate(IntPtr h,IntPtr l){
            int owner;GetWindowThreadProcessId(h,out owner);
            if(owner!=pid || !IsWindowVisible(h))return true;
            var b=new System.Text.StringBuilder(128);GetWindowText(h,b,b.Capacity);
            if(b.ToString()!="水边的电车")return true;
            found=h;return false;
        },IntPtr.Zero);
        return found;
    }
    static void Full(){
        // Never activate a screen saver on the operator's desktop during QA.
        var name=new System.Text.StringBuilder(256);int length;
        Require(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out length) &&
                name.ToString().StartsWith("CodexSandboxDesktop-",StringComparison.Ordinal),"isolated test desktop required");
        foreach(int delay in new[]{40,3500}){
            using(var p=Start("/s")){
                try{
                    IntPtr h=IntPtr.Zero;int owner;
                    Require(Until(delegate{h=FindSaver(p.Id);return h!=IntPtr.Zero;},6500),"missing saver window");
                    Rectangle client;
                    Require(GetClientRect(h,out client) && client.Width>0 && client.Height>0,"saver client");
                    Console.WriteLine("Isolated .scr surface {0} x {1}",client.Width,client.Height);
                    Require(client.Size==Screen.FromHandle(h).Bounds.Size,"physical monitor coverage");
                    Thread.Sleep(delay);
                    GetWindowThreadProcessId(h,out owner);
                    Require(owner==p.Id,"window owner changed");
                    var elapsed=Stopwatch.StartNew();
                    Require(PostMessage(h,0x100,new IntPtr(27),IntPtr.Zero),"test key");
                    bool finished=p.WaitForExit(4000);
                    Require(finished && p.ExitCode==0,"screen saver exit @"+delay+"ms: "+(finished?p.ExitCode.ToString():"timeout"));
                    Console.WriteLine("PASS /s isolated, input at {0} ms, exit in {1} ms",delay,elapsed.ElapsedMilliseconds);
                }finally{if(!p.HasExited)p.Kill();}
            }
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            Logic();
            if(Array.IndexOf(args,"--surface")>=0)Preview();
            if(Array.IndexOf(args,"--isolated-full")>=0)Full();
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
