// Synthetic power messages and a private hidden window. Do not suspend the
// machine, reset the driver, attach to Explorer, or write desktop preferences.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class ResumeTest {
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value,string name){
        if(!value)throw new Exception(name);
        checks++;
    }
    static object Call(object o,string method,params object[] args){
        return o.GetType().GetMethod(method,Any).Invoke(o,args);
    }
    static object Get(object o,string field){return o.GetType().GetField(field,Any).GetValue(o);}
    static void Set(object o,string field,object value){o.GetType().GetField(field,Any).SetValue(o,value);}
    static object Nested(string type,params object[] args){
        return Activator.CreateInstance(typeof(Host).GetNestedType(type,Any),Any,null,args,null);
    }
    static bool Hidden(object o){return (bool)o.GetType().GetProperty("Hidden",Any).GetValue(o,null);}
    static void Power(NativeWindow o,int code){
        Call(o,"WndProc",Message.Create(o.Handle,0x0218,new IntPtr(code),IntPtr.Zero));
    }
    static void ExercisePower(object run){
        var events=(NativeWindow)Activator.CreateInstance(typeof(Host).Assembly.GetType("DesktopPower"));
        Set(run,"power",events);
        Call(events,"Session",1);Call(events,"Session",8);Call(events,"Display",1);
        Check(!Hidden(events),"awake fixture");
        int freezes=0;
        Set(events,"OnSuspend",new Action(delegate{++freezes;Call(run,"Suspend",true);}));
        foreach(int resume in new[]{0x12,7,6}){
            int before=freezes;
            Power(events,4);Power(events,4);
            Check(freezes==before+1 && Hidden(events) && (bool)Get(run,"suspended"),"freeze before idle");
            double t=(double)Get(run,"position"),sky=(double)Get(run,"skyPosition");
            // Simulate two minutes between messages in a single dispatch batch.
            Set(run,"baseTime",(double)Get(run,"baseTime")-120);
            Power(events,resume);
            Check(!Hidden(events) && (bool)Get(run,"suspended"),"wait for host before resuming");
            Call(run,"Suspend",false);
            Check(t==(double)Get(run,"position") && sky==(double)Get(run,"skyPosition"),"sleep did not advance either clock");
        }
        Call(events,"Session",7);Call(events,"Session",4);Call(events,"Session",8);
        Check(Hidden(events),"unlock cannot reconnect");
        Call(events,"Session",7);Call(events,"Session",3);
        Check(Hidden(events),"reconnect cannot unlock");
        Power(events,4);Call(events,"Session",8);
        Check(Hidden(events),"unlock cannot wake from standby");
        Call(events,"Display",0);Power(events,0x12);Power(events,7);
        Check(Hidden(events),"resume cannot light the display");
        Call(events,"Display",1);Call(run,"Suspend",false);
        Check(!Hidden(events),"all blockers cleared");
        Call(run,"Toggle");
        Power(events,4);Power(events,0x12);Call(run,"Suspend",false);
        Check((bool)Get(run,"paused"),"manual pause survives power transition");
        Call(run,"Toggle");
    }
    static void WaitForWorker(object queue){
        var sw=Stopwatch.StartNew();
        while(sw.Elapsed.TotalSeconds<90){
            lock(Get(queue,"gate"))if(!(bool)Get(queue,"working"))return;
            Thread.Sleep(10);
        }
        throw new TimeoutException("device preparation");
    }
    static Renderer Frame(object queue,Renderer active,double t,Panel view){
        return (Renderer)Call(queue,"TryFrame",active,t,view.Handle,512,144,2d,2d);
    }
    static void InterruptedRetries(object run,object queue,Renderer warp,Panel view){
        // Pausing with a ready device must release it, but not cost 45 seconds.
        Frame(queue,warp,45,view);
        Check((double)Get(queue,"due")==90,"started on original deadline");
        WaitForWorker(queue);
        var ready=(Renderer)Get(queue,"ready");
        Check(ready!=null && !ready.Software,"hardware candidate prepared");
        Call(run,"Suspend",true);
        Check(Get(queue,"ready")==null && (IntPtr)Get(ready,"device")==IntPtr.Zero &&
              (double)Get(queue,"due")==47,"discard ready candidate, short retry");
        Call(run,"Suspend",false);
        for(int i=1;i<20;i++){
            Call(run,"Toggle");Call(run,"Toggle");
            Frame(queue,warp,45+.1*i,view);
            Check((double)Get(queue,"due")==47 && !(bool)Get(queue,"working") && Get(queue,"ready")==null,
                  "resume churn neither reloads textures nor slides deadline");
        }

        // Hold the worker at the queue boundary until the pause arrives.
        lock(Get(queue,"gate")){
            Frame(queue,warp,47,view);
            Check((bool)Get(queue,"working"),"queued retry");
            Call(run,"Toggle");
        }
        WaitForWorker(queue);
        Check(Get(queue,"ready")==null && (double)Get(queue,"due")==49,"cancel before construction");
        Call(run,"Toggle");

        // Replay a real offscreen device at the completion boundary to force
        // a pause during construction without depending on driver speed.
        Frame(queue,warp,49,view);
        WaitForWorker(queue);
        var late=(Renderer)Get(queue,"ready");
        Check(late!=null && !late.Software,"offscreen retry");
        int ticket=(int)Get(queue,"generation");
        Set(queue,"ready",null);Set(queue,"working",true);
        Call(run,"Suspend",true);
        Call(queue,"Complete",ticket,late);
        Check(!(bool)Get(queue,"working") && Get(queue,"ready")==null && (IntPtr)Get(late,"device")==IntPtr.Zero &&
              (double)Get(queue,"due")==51,"release interrupted load before retrying");
        Call(run,"Suspend",false);

        // Simulate a failed hardware-only construction overlapping a pause.
        // The failure must retain the full backoff even after further pauses.
        Set(queue,"working",true);Set(queue,"due",96d);
        Call(run,"Suspend",true);
        Call(queue,"Complete",ticket,null);
        Call(run,"Suspend",false);
        Call(run,"Toggle");Call(run,"Toggle");
        Frame(queue,warp,95.99,view);
        Check(!(bool)Get(queue,"working") && Get(queue,"ready")==null && (double)Get(queue,"due")==96,
              "failed hardware retains 45 second backoff");

        lock(Get(queue,"gate")){
            Frame(queue,warp,96,view);
            Check((bool)Get(queue,"working"),"queued before invalidation");
            Call(run,"Suspend",true);
            Call(queue,"Invalidate",97d,true);
        }
        WaitForWorker(queue);
        Call(run,"Suspend",false);
        Check(Get(queue,"ready")==null && (double)Get(queue,"due")==142,"stale retry cannot change new deadline");
        Frame(queue,warp,142,view);
        WaitForWorker(queue);
#if INACTIVE_DESKTOP
        InactiveDesktop.SimulateVisible();
#endif
        var replacement=Frame(queue,warp,144,view);
        Check(replacement!=null && !replacement.Software,"hardware took over after cancellations");
        Set(run,"renderer",replacement);
        warp.Dispose();
    }
    static void InterruptedQuality(object run,object queue,Renderer active,Panel view){
        Renderer.EfficientGraphics=true;
        Call(run,"RefreshGraphics");
        double now=(double)Get(queue,"due");
        foreach(int delay in new[]{2,4,8,16,32,45,45}){
            // Interrupt at the queue boundary so retries cost no real decodes.
            lock(Get(queue,"gate")){
                Frame(queue,active,now,view);
                Check((bool)Get(queue,"working"),"quality retry starts on schedule");
                Call(run,"Suspend",true);
            }
            WaitForWorker(queue);
            Call(run,"Suspend",false);
            now+=delay;
            for(int i=3;i>0;i--){
                Call(run,"Suspend",true);Call(run,"Suspend",false);
                Frame(queue,active,now-i*.25,view);
                Check((double)Get(queue,"due")==now && !(bool)Get(queue,"working") && Get(queue,"ready")==null,
                      "visibility churn neither reloads textures nor slides quality retry");
            }
        }
        // A new selection bypasses the old deadline and resets the backoff.
        Call(queue,"Invalidate",now-1,false);
        Frame(queue,active,now-1,view);
        WaitForWorker(queue);
        var candidate=(Renderer)Get(queue,"ready");
        Check(candidate!=null && (bool)Get(candidate,"efficient"),"quality candidate prepared immediately");
        Call(run,"Toggle");
        Check(Get(queue,"ready")==null && (IntPtr)Get(candidate,"device")==IntPtr.Zero &&
              (double)Get(queue,"due")==now+1,"manual pause releases quality candidate with short retry");
        Renderer.EfficientGraphics=false;
    }
    static void ExerciseRecovery(object run){
        var win=(Form)Nested("Player",run);
        Set(run,"win",win);
        var view=(Panel)Get(win,"surface");
        view.Dock=DockStyle.None;view.Size=new Size(512,144);
        Renderer.ForceSoftware=true;
        try{Call(run,"Load",view.Handle,512,144);}finally{Renderer.ForceSoftware=false;}
        var warp=(Renderer)Get(run,"renderer");
        var queue=Get(run,"replacement");
        Check(warp.Software,"WARP loaded");
        Call(queue,"Invalidate",0d,true);
        foreach(double t in new[]{20d,40d,44.99}){
            Call(run,"Suspend",true);Call(run,"Suspend",false);
            Call(run,"Toggle");Call(run,"Toggle");
            Frame(queue,warp,t,view);
            Check((double)Get(queue,"due")==45 && !(bool)Get(queue,"working") && Get(queue,"ready")==null,
                  "no early or postponed retry");
        }
        InterruptedRetries(run,queue,warp,view);
        var active=(Renderer)Get(run,"renderer");
        InterruptedQuality(run,queue,active,view);
        // Surface is still valid, but the underlying device is gone.
        active.Dispose();
        bool detected=false;
        try{Call(run,"Survey");}
        catch(TargetInvocationException e){detected=e.InnerException is InvalidOperationException;}
        Check(detected && (bool)Get(run,"paused"),"survey detects a lost device while manually paused");
        Call(run,"Recover",new InvalidOperationException("simulated loss"));
        Check((bool)Get(run,"paused") && Get(run,"renderer")==null,"recover preserves pause");
        double frozen=(double)Get(run,"position"),sky=(double)Get(run,"skyPosition");
        Set(run,"retry",0d);
        Call(run,"Step");
        var rebuilt=(Renderer)Get(run,"renderer");
        Check(rebuilt!=null && rebuilt!=active && (IntPtr)Get(rebuilt,"device")!=IntPtr.Zero &&
              !(bool)Get(run,"dirty"),"paused surface automatically rebuilt and redrawn");
        Check((bool)Get(run,"paused") && frozen==(double)Get(run,"position") && sky==(double)Get(run,"skyPosition"),
              "paused redraw advances neither clock");
    }
    [STAThread] static int Main(){
        try{return Run();}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static int Run(){
        using(var run=(IDisposable)Nested("Runner",true,null,null)){
            ExercisePower(run);ExerciseRecovery(run);
        }
        Console.WriteLine("PASS ResumeTest: {0} checks, standby clocks, session gates, WARP deadlines, paused device",checks);
        return 0;
    }
}
