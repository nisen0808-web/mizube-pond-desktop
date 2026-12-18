// Uses the real compiled Runner.Step and SaverLease with a private session name.
// Power state is injected. Never start the tray, Explorer surface or full saver.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Runtime.Serialization;
static class HostSmoke27 {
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
    static int Handles(Process process){process.Refresh();return process.HandleCount;}
    static void RequireClosed(string name){
        EventWaitHandle leaked;
        if(!EventWaitHandle.TryOpenExisting(name,out leaked))return;
        leaked.Dispose();
        throw new Exception("stale named event "+name);
    }
    static void ExerciseLeaseCycles(){
        // Call the real state transitions directly with Stop pre-signalled
        // to avoid 5,000 seconds of sleeps. No Runner.Step or renderer in
        // this accelerated test. The separate timed test covers real Step.
        string key=@"Local\Mizube.DarkStress."+Guid.NewGuid().ToString("N");
        using(var self=Process.GetCurrentProcess())
        using(var stop=new EventWaitHandle(true,EventResetMode.ManualReset,key+".stop"))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset,key+".menu"))
        using(var run=New("Host+Runner",false,stop,menu))
        using(var desk=New("SaverLease",key)){
            object power=FormatterServices.GetUninitializedObject(asm.GetType("DesktopPower",true));
            GC.SuppressFinalize(power);
            Set(power,"registered",true);Set(power,"displayToken",new IntPtr(1));
            try{
                Set(run,"power",power);Set(run,"desktopLease",desk);
                Check((bool)Call(desk,"TryDrawing"),"no initial drawing");
                int baseline=0,peak=0;
                for(int i=0;i<1050;i++){
                    if(i==50){baseline=Handles(self);peak=baseline;}
                    double now=i+1;
                    Call(power,"Display",0);Call(power,"Survey");
                    Check((bool)Call(run,"HoldDark27",now),"idle entry");
                    RequireClosed(key+".drawing");
                    using(var saver=New("SaverLease",key)){
                        Check((bool)Call(saver,"TrySaver"),"saver refused");
                        if((i&1)==0){
                            Call(power,"Display",1);Call(power,"Survey");
                            Check(!(bool)Call(run,"HoldDark27",now+.01),"wake");
                            Check((bool)Call(run,"YieldToSaver",now+.01),"early reacquisition");
                            RequireClosed(key+".drawing");
                        }
                    }
                    RequireClosed(key+".saver");
                    if((i&1)==1){
                        Call(power,"Display",1);Call(power,"Survey");
                        Check(!(bool)Call(run,"HoldDark27",now+.32),"late wake");
                    }
                    Check(!(bool)Call(run,"YieldToSaver",now+.35) &&
                          (bool)Call(desk,"DrawingPresent"),"drawing not restored");
                    if(i>=50 && (i+1)%25==0)peak=Math.Max(peak,Handles(self));
                }
                int final=Handles(self);
                Check(final<=baseline+8 && peak<=baseline+8,"unexpected process handle growth");
                Console.WriteLine("PASS 1000 real lease cycles after 50 warmups: handles start={0} peak={1} end={2} delta={3}",
                    baseline,peak,final,final-baseline);
            }finally{Set(run,"power",null);Set(run,"desktopLease",null);}
        }
        foreach(string suffix in new[]{".stop",".menu",".drawing",".saver"})RequireClosed(key+suffix);
        Console.WriteLine("PASS all four private Windows event names closed");
    }
    [STAThread] static void Main(){
        asm=Assembly.LoadFrom("Mizube.exe");
        ExerciseLeaseCycles();
        string key=@"Local\Mizube.Idle27."+Guid.NewGuid().ToString("N");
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
                    Check((bool)Get(run,"yielding") && (bool)Get(run,"darkIdle27") &&
                          !(bool)Call(saver,"DrawingPresent"),"first handoff");
                    Check(Get(run,"renderer")==null && Get(run,"layer")==null,"created scene");
                    Check(elapsed>=4500 && elapsed<8500,"unexpected dark wait "+elapsed);
                    Console.WriteLine("PASS real Runner.Step: dark wait ms="+elapsed+", no renderer or drawing lease");
                }
                long messageMs=Interrupt(run,stop,true);
                Check(!(bool)Call(desk,"DrawingPresent"),"took lease back while dark");
                Set(run,"leasePoll",Double.MaxValue);
                using(var second=New("SaverLease",key)){
                    Check((bool)Call(second,"TrySaver") && !(bool)Call(second,"DrawingPresent"),"another saver");
                    Call(p,"Display",1);
                    Call(run,"Step");
                    Check((double)Get(run,"leasePoll")<Double.MaxValue,"wake missed fresh lease check");
                    Check(!(bool)Get(run,"darkIdle27") && (bool)Get(run,"yielding") &&
                        !(bool)Call(second,"DrawingPresent"),"drew over second saver");
                }
                // Reacquire via the real drawing gate, without entering BeginDesk.
                Check(!(bool)Call(run,"YieldToSaver",Double.MaxValue/2) &&
                      (bool)Call(desk,"DrawingPresent"),"drawing could not return");
                Console.WriteLine("PASS saver closed while dark, second saver acquired before wake, drawing restored exclusively");
                Call(p,"Display",0);
                long stopMs=Interrupt(run,stop,false);
                Call(run,"Step");
                Check((bool)Get(run,"ending") && !(bool)Call(desk,"DrawingPresent"),"Stop ignored");
                Check(Get(run,"renderer")==null && Get(run,"layer")==null,"allocated on exit");
                Console.WriteLine("PASS real Runner.Step interrupted: Message="+messageMs+
                    "ms Stop="+stopMs+"ms, next Step exited, no surface");
            }finally{
                Set(run,"power",null);
                Set(run,"desktopLease",null);
            }
        }
    }
}
