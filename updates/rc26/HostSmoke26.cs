// Uses the real compiled Runner.Step and SaverLease with a private session name.
// Power state is injected. Never start the tray, Explorer surface or full saver.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Runtime.Serialization;
static class HostSmoke26 {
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
    const uint ProbeMessage=0x8026;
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
            Check(sent && (bool)Get(run,"yielding") && (bool)Get(run,"saverMayRest26"),"not an idle wait");
            Check(viaQueue ? PeekMessageW(msg,IntPtr.Zero,ProbeMessage,ProbeMessage,1) : stop.WaitOne(0),
                  "wake source consumed");
            long elapsed=watch.ElapsedMilliseconds;
            Check(elapsed>=70 && elapsed<900,"unexpected wait interval: "+elapsed);
            return elapsed;
        }finally{Marshal.FreeHGlobal(msg);}
    }
    [STAThread] static void Main(){
        asm=Assembly.LoadFrom("Mizube.exe");
        string key=@"Local\Mizube.Idle26."+Guid.NewGuid().ToString("N");
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var run=New("Host+Runner",false,stop,menu))
        using(var desk=New("SaverLease",key)){
            // The uninitialized test instance owns NO window or registrations.
            // No native call uses this placeholder token. Do not dispose it.
            object p=FormatterServices.GetUninitializedObject(asm.GetType("DesktopPower",true));
            GC.SuppressFinalize(p);
            Set(p,"registered",true);Set(p,"displayToken",new IntPtr(1));
            try{
                Set(run,"power",p);Set(run,"desktopLease",desk);
                Check((bool)Call(desk,"TryDrawing"),"drawing");
                Call(p,"Display",0);
                using(var saver=New("SaverLease",key)){
                    Check((bool)Call(saver,"TrySaver"),"saver");
                    var sw=Stopwatch.StartNew();
                    Call(run,"Step");
                    long elapsed=sw.ElapsedMilliseconds;
                    Check((bool)Get(run,"yielding") && (bool)Get(run,"saverMayRest26") &&
                          !(bool)Call(saver,"DrawingPresent"),"saver handoff");
                    Check(Get(run,"renderer")==null && Get(run,"layer")==null,"created scene");
                    Set(run,"leasePoll",Double.MaxValue);
                    Call(p,"Display",1);
                    Call(run,"Step");
                    Check((double)Get(run,"leasePoll")<Double.MaxValue,"wake did not recheck lease");
                    Check((bool)Get(run,"yielding"),"premature reattachment");
                    Console.WriteLine("PASS real Runner.Step: yielded, hidden wait ms="+elapsed+", wake without drawing");
                }
                Call(p,"Display",0);
                Call(run,"Step");
                Check(!(bool)Get(run,"yielding") && (bool)Call(desk,"DrawingPresent"),"return");
                Check(Get(run,"renderer")==null && Get(run,"layer")==null,"restored while dark");
                Console.WriteLine("PASS real lease return while dark, no render surface");
                using(var second=New("SaverLease",key)){
                    Check((bool)Call(second,"TrySaver"),"second saver");
                    Set(run,"leasePoll",0.0);
                    long messageMs=Interrupt(run,stop,true);
                    Check(!(bool)Call(second,"DrawingPresent"),"desktop still drawing");
                    // The previous wake was earlier than the default 250ms poll.
                    // Deliver another display notification to request an immediate recheck.
                    Call(p,"Display",0);
                    long stopMs=Interrupt(run,stop,false);
                    Call(run,"Step");
                    Check((bool)Get(run,"ending"),"Stop was not honored on the next iteration");
                    Check(Get(run,"renderer")==null && Get(run,"layer")==null,"allocated on exit");
                    Console.WriteLine("PASS real Runner.Step interrupted: Message="+messageMs+
                        "ms Stop="+stopMs+"ms, next Step exited, no surface");
                }
            }finally{
                Set(run,"power",null);
                Set(run,"desktopLease",null);
            }
        }
    }
}
