// Uses the real compiled Runner.Step and SaverLease with a private session name.
// Power state is injected. Never start the tray, Explorer surface or full saver.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Runtime.Serialization;
static class Native33 {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static Assembly asm;
    static IDisposable New(string name,params object[] args){
        return (IDisposable)Activator.CreateInstance(asm.GetType(name,true),F,null,args,null);
    }
    static object Get(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
    static void Set(object o,string n,object v){o.GetType().GetField(n,F).SetValue(o,v);}
    static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,F).Invoke(o,args);}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint tid,uint message,UIntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool PeekMessageW(IntPtr buffer,IntPtr window,uint min,uint max,uint remove);
    const uint ProbeMessage=0x8027;
    static long Interrupt(object run,EventWaitHandle stop,bool viaQueue){
        IntPtr msg=Marshal.AllocHGlobal(64);
        try{
            uint tid=GetCurrentThreadId();
            // Create this STA's message queue before the worker posts.
            Check(!PeekMessageW(msg,IntPtr.Zero,ProbeMessage,ProbeMessage,1),"stale test message");
            bool sent=false;
            var worker=new Thread(new ThreadStart(delegate{
                Thread.Sleep(100);
                sent=viaQueue ? PostThreadMessageW(tid,ProbeMessage,UIntPtr.Zero,IntPtr.Zero) : stop.Set();
            }));
            var watch=Stopwatch.StartNew();
            worker.Start();
            try{Call(run,"Step");watch.Stop();}finally{worker.Join();}
            Check(sent && (bool)Get(run,"yielding") && (bool)Get(run,"darkIdle27"),"not an idle wait");
            Check(viaQueue ? PeekMessageW(msg,IntPtr.Zero,ProbeMessage,ProbeMessage,1) : stop.WaitOne(0),
                  "wake source consumed");
            long elapsed=watch.ElapsedMilliseconds;
            Check(elapsed>=70 && elapsed<900,"unexpected wait interval: "+elapsed);
            return elapsed;
        }finally{Marshal.FreeHGlobal(msg);}
    }
    [STAThread] static void Main(){
        asm=Assembly.LoadFrom("Mizube.exe");
        string key=@"Local\Mizube.Idle33."+Guid.NewGuid().ToString("N");
        asm.GetType("Renderer",true).GetField("ForceSoftware").SetValue(null,true);
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var run=New("Host+Runner",false,stop,menu))
        using(var desk=New("SaverLease",key))
        using(var gpu=New("Renderer",IntPtr.Zero,640,180)){
            Call(gpu,"Park");
            object p=FormatterServices.GetUninitializedObject(asm.GetType("DesktopPower",true));
            // The sentinel is only checked for null. It never receives window
            // calls and is removed before either disposal or normal drawing.
            object surface=FormatterServices.GetUninitializedObject(asm.GetType("Host+Surface",true));
            GC.SuppressFinalize(surface);GC.SuppressFinalize(p);
            Set(p,"registered",true);Set(p,"displayToken",new IntPtr(1));
            try{
                Set(run,"power",p);Set(run,"desktopLease",desk);
                Set(run,"renderer",gpu);Set(run,"layer",surface);
                Check((bool)Call(desk,"TryDrawing"),"drawing");
                Call(p,"Display",0);
                var sw=Stopwatch.StartNew();Call(run,"Step");sw.Stop();
                Check(sw.ElapsedMilliseconds>=4500 && sw.ElapsedMilliseconds<8500,"timed wait");
                Check((bool)Get(run,"parkedHandoff33") && !(bool)Call(desk,"DrawingPresent"),"parked idle");
                long msg=Interrupt(run,stop,true);
                using(var saver=New("SaverLease",key)){
                    Check((bool)Call(saver,"TrySaver") && !(bool)Call(saver,"DrawingPresent"),"saver denied");
                }
                long signal=Interrupt(run,stop,false);
                Console.WriteLine("PASS RC33 real Runner.Step on parked WARP, injected surface and power: timeout={0}ms message={1}ms stop={2}ms",sw.ElapsedMilliseconds,msg,signal);
            }finally{
                Set(run,"layer",null);Set(run,"renderer",null);
                Set(run,"power",null);Set(run,"desktopLease",null);
            }
        }
    }
}
