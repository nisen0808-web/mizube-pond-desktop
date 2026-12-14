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
            Call(queue,"TryFrame",warp,t,view.Handle,512,144,2d,2d);
            Check((double)Get(queue,"due")==45 && !(bool)Get(queue,"working") && Get(queue,"ready")==null,
                  "no early or postponed retry");
        }
        Call(queue,"TryFrame",warp,45d,view.Handle,512,144,2d,2d);
        Check((double)Get(queue,"due")==90,"started on original deadline");
        WaitForWorker(queue);
        var ready=(Renderer)Get(queue,"ready");
        Check(ready!=null && !ready.Software,"hardware candidate prepared");
        Call(run,"Suspend",true);
        Check(Get(queue,"ready")==null && (double)Get(queue,"due")==90,"discard ready candidate without postponement");
        Call(run,"Suspend",false);
        Renderer.EfficientGraphics=true;
        Call(run,"RefreshGraphics");
        Call(queue,"TryFrame",warp,51d,view.Handle,512,144,2d,2d);
        Call(run,"Toggle");
        WaitForWorker(queue);
        Check(Get(queue,"ready")==null && (double)Get(queue,"due")<=51,"cancelled quality change can restart promptly");
        Renderer.EfficientGraphics=false;
        // Surface is still valid, but the underlying device is gone.
        warp.Dispose();
        bool detected=false;
        try{Call(run,"Survey");}
        catch(TargetInvocationException e){detected=e.InnerException is InvalidOperationException;}
        Check(detected && (bool)Get(run,"paused"),"survey detects a lost device while manually paused");
        Call(run,"Recover",new InvalidOperationException("simulated loss"));
        Check((bool)Get(run,"paused") && Get(run,"renderer")==null,"recover preserves pause");
    }
    [STAThread] static int Main(){
        using(var run=(IDisposable)Nested("Runner",true,null,null)){
            ExercisePower(run);ExerciseRecovery(run);
        }
        Console.WriteLine("PASS ResumeTest: {0} checks, standby clocks, session gates, WARP deadlines, paused device",checks);
        return 0;
    }
}
