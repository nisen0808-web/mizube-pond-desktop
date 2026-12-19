// Isolated synthetic desktop and real D3D resources. Only the timeout and
// window flags are injected. Never touches Explorer, startup or user settings.
using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class ParkTest {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static object New(string name,params object[] args){
        return Activator.CreateInstance(typeof(Host).GetNestedType(name,All),All,null,args,null);
    }
    static object Get(object o,string n){return o.GetType().GetField(n,All).GetValue(o);}
    static void Set(object o,string n,object v){o.GetType().GetField(n,All).SetValue(o,v);}
    static object Call(object o,string n,params object[] a){return o.GetType().GetMethod(n,All).Invoke(o,a);}
    static void Require(bool ok,string what){
        if(!ok)throw new Exception(what);
        Console.WriteLine("PASS "+what);
    }
    static bool Parked(Renderer r){return (bool)typeof(Renderer).GetProperty("Parked",All).GetValue(r,null);}
    static int Count(Renderer r){return ((IDictionary)Get(r,"textures")).Count;}
    static void Step(object runner){
        Set(runner,"poll",double.MaxValue);Set(runner,"windowPoll",double.MaxValue);
        Call(runner,"Step");
    }
    static void Expire(object run){
        Set(run,"parkAt",-1.0);
        Step(run);
    }
    static void Wait(object queue){
        var clock=Stopwatch.StartNew();
        for(;;){
            lock(Get(queue,"gate"))if(!(bool)Get(queue,"working"))return;
            if(clock.Elapsed.TotalSeconds>90)throw new TimeoutException();
            Thread.Sleep(10);
        }
    }
    static void SaverDuringWake(bool shortVisit){
        var key=@"Local\Mizube.Test."+Guid.NewGuid().ToString("N");
        var lease=typeof(Host).Assembly.GetType("SaverLease",true);
        using(var run=(IDisposable)New("Runner",false,null,null))
        using(var desktop=(IDisposable)Activator.CreateInstance(lease,All,null,new object[]{key},null))
        using(var saver=(IDisposable)Activator.CreateInstance(lease,All,null,new object[]{key},null)){
            Set(run,"desktopLease",desktop);
            var queue=Get(run,"replacement");
            Require((bool)Call(desktop,"TryDrawing"),"drawing lease acquired");
            // Keep the real worker queued until the saver has arrived.
            lock(Get(queue,"gate")){
                Set(run,"waking",true);Set(run,"suspended",true);
                Call(queue,"TryWake",IntPtr.Zero,640,180,null,0d,0d);
                Require((bool)Get(queue,"working") && (bool)Call(saver,"TrySaver"),"saver during pending wake");
                Require((bool)Call(run,"YieldToSaver",1d) && (bool)Call(saver,"DrawingPresent"),"hold lease until cancellation drains");
                if(shortVisit)saver.Dispose();
            }
            Wait(queue);
            if(!shortVisit){
                Require((bool)Call(run,"YieldToSaver",2d) && (bool)Call(run,"YieldToSaver",3d) &&
                    !(bool)Call(saver,"DrawingPresent"),"lease released without duplicate ownership");
                saver.Dispose();
            }
            Require(!(bool)Call(run,"YieldToSaver",4d) && (bool)Call(desktop,"DrawingPresent") &&
                Get(queue,"ready")==null && !(bool)Get(run,"waking"),"drawing resumes after saver, short="+shortVisit);
        }
    }
    static double Now(object run){
        var clock=Get(run,"clock");
        return (double)clock.GetType().GetProperty("Now").GetValue(clock,null);
    }
    static void WindowDelay(object run,IntPtr hwnd){
        Call(run,"Load",hwnd,640,180);
        var first=(Renderer)Get(run,"renderer");
        if(!(bool)typeof(Renderer).GetProperty("Pooled",All).GetValue(first,null)){
            Console.WriteLine("SKIP automatic early release on non-pooled hardware");
            return;
        }
        Step(run);
        Set(run,"needsStill",false);
        Set(run,"windowPaused",true);
        double before=Now(run);
        Step(run);
        double at=(double)Get(run,"parkAt");
        Require(at>=before+12 && at<=Now(run)+12 && !Parked(first),"first ordinary window arms 12 second delay");
        Step(run);
        Require((double)Get(run,"parkAt")==at,"a second survey does not move the deadline");
        Call(run,"Toggle");Step(run);
        Require(Math.Abs((double)Get(run,"parkAt")-at-18)<1e-6,"manual pause extends from the original start");
        Call(run,"Toggle");Step(run);
        Require(Math.Abs((double)Get(run,"parkAt")-at-18)<1e-6,"return to window pause cannot shorten the deadline");
        Set(run,"windowPaused",false);Step(run);
        Require((double)Get(run,"parkAt")==0 && !Parked(first),"a brief window never unloads the pool");
        Set(run,"windowPaused",true);Step(run);
        double scene=(double)Get(run,"position"),sky=(double)Get(run,"skyPosition");
        Expire(run);
        Require(Parked(first),"automatic window delay expires");
        Set(run,"windowPaused",false);
        var wake=Stopwatch.StartNew();
        do{
            if(wake.Elapsed.TotalSeconds>60)throw new TimeoutException("refill did not finish");
            Step(run);
        }while((bool)Get(run,"waking"));
        Require(first==Get(run,"renderer") && !Parked(first) && (double)Get(run,"position")==scene &&
                (double)Get(run,"skyPosition")==sky,"automatic refill preserves both clocks and device");
        double until=(double)Get(run,"preferWarmUntil");
        Require(until>Now(run)+117 && until<=Now(run)+120,"successful refill protects subsequent switches");
        Set(run,"windowPaused",true);before=Now(run);Step(run);
        at=(double)Get(run,"parkAt");
        Require(at>=before+30 && at<=Now(run)+30,"rapid switch keeps the 30 second delay");
        Require((double)Call(run,"ParkAfter",until-.001)==30 && (double)Call(run,"ParkAfter",until)==12,
                "two minute boundary");
        Set(run,"preferWarmUntil",0d);Step(run);
        Require((double)Get(run,"parkAt")==at,"cooldown expiry does not shorten an existing pause");
        Call(run,"Toggle");
        Require((double)Call(run,"ParkAfter",until)==30,"manual pause keeps the ordinary delay");
        Call(run,"Toggle");
        Set(run,"windowPaused",false);
        Require((double)Call(run,"ParkAfter",until)==30,"non-window pause keeps the ordinary delay");
    }
    static bool Prepared(Renderer r){
        return (bool)typeof(Renderer).GetProperty("WindowDecodePending",All).GetValue(r,null);
    }
    static void WindowConfirmation(object run,object desk,Rectangle small){
        var box=new Rectangle(small.X,small.Y,7680,2160);
        Require((bool)typeof(Host).GetMethod("SetWindowPos",All).Invoke(null,
            new object[]{Get(desk,"parent"),IntPtr.Zero,0,0,7800,2280,0x16u}),"resize isolated parent without activation");
        var view=(NativeWindow)New("Surface",desk,box);
        Set(run,"layer",view);Set(run,"workArea",box);
        Call(run,"Load",view.Handle,box.Width,box.Height);
        var r=(Renderer)Get(run,"renderer");
        if(!(bool)typeof(Renderer).GetProperty("Pooled",All).GetValue(r,null)){
            Console.WriteLine("SKIP window predecode needs hardware tiles");return;
        }
        Set(run,"needsStill",false);Set(run,"windowPaused",true);
        Call(run,"Suspend",true);
        Call(r,"Park");
        var bank=Get(r,"tiles");
        var power=Activator.CreateInstance(typeof(Host).Assembly.GetType("DesktopPower",true));
        Set(run,"power",power);
        foreach(string key in new[]{"locked","disconnected","off","sleeping"})Set(power,key,false);
        var limit=power.GetType().GetProperty("Limit",All);
        limit.SetValue(power,0,null);
        double observed=Now(run);
        Call(run,"SurveyWindows",observed-1.0,true);
        double clear=(double)Get(run,"resumeAfter");
        Require((bool)Get(run,"windowPaused") && (double)Get(run,"windowPoll")==clear &&
            clear>=observed+.18 && clear<=Now(run)+.18,
            "a delayed survey still waits 180 ms from the first clear observation");
        double now=clear-.18;
        Set(run,"powerPoll",clear+1);
        double beforeDelay=Now(run);
        double delay=(double)Call(run,"CoveredDelay60",clear);
        double afterDelay=Now(run);
        Require(delay>=Math.Max(0,clear-afterDelay) && delay<=Math.Max(0,clear-beforeDelay),
            "window wait uses the remaining time to the deadline");
        foreach(string key in new[]{"paused","covered","keepWarm","needsStill","waking"}){
            Set(run,key,true);Call(run,"PrepareWindowResume",now);Set(run,key,false);
            Require(!Prepared(r),"no window predecode while "+key);
        }
        foreach(int cap in new[]{30,60}){
            limit.SetValue(power,cap,null);Call(run,"PrepareWindowResume",now);
            Require(!Prepared(r),"no speculative work on battery cap "+cap);
        }
        limit.SetValue(power,0,null);
        Set(power,"locked",true);Call(run,"PrepareWindowResume",now);Set(power,"locked",false);
        Require(!Prepared(r),"locked session skips predecode");
        Call(run,"PrepareWindowResume",now);
        Require(Prepared(r) && Parked(r) && (IntPtr)Get(bank,"storage")==IntPtr.Zero,
            "first clear scan starts only CPU work");
        Call(run,"SurveyWindows",now+.10,true);
        Require((bool)Get(run,"windowPaused") && (double)Get(run,"windowPoll")==clear,
            "early notification leaves the confirmation deadline intact");
        Set(run,"windowPaused",Call(run,"HoldForWindows",now+.12,true,false));
        Call(run,"PrepareWindowResume",now+.12);
        Require(!Prepared(r) && (long)Get(bank,"reserved")==0 && (IntPtr)Get(bank,"storage")==IntPtr.Zero,
            "application returned, pending decode detached without mapping");
        var drain=(System.Threading.Tasks.Task)Get(bank,"draining");
        if(drain!=null && !drain.Wait(30000))throw new TimeoutException("predecode cleanup");
        Call(run,"SurveyWindows",now+.25,true);Call(run,"PrepareWindowResume",now+.25);
        Require(!Prepared(r),"a second transient gap cannot restart work immediately");
        double second=(double)Get(run,"resumeAfter");
        Require(second>now+.25 && second==(double)Get(run,"windowPoll"),
            "a new gap gets a fresh confirmation deadline");
        Call(run,"SurveyWindows",second-.001,false);
        Require((bool)Get(run,"windowPaused") && (double)Get(run,"windowPoll")==second,
            "normal poll one millisecond before the deadline stays paused");
        Call(run,"SurveyWindows",second,false);
        Require(!(bool)Get(run,"windowPaused"),"cooldown never delays a confirmed resume");
        Set(run,"windowPaused",Call(run,"HoldForWindows",now+6,true,false));
        Call(run,"SurveyWindows",now+6.1,true);Call(run,"PrepareWindowResume",now+6.1);
        Require(Prepared(r),"successful drain permits the next stable transition");
        Set(run,"windowPaused",Call(run,"HoldForWindows",now+6.15,false,true));
        Call(run,"PrepareWindowResume",now+6.15);
        Require((bool)Get(run,"windowPaused") && (double)Get(run,"resumeAfter")==0 &&
            !Prepared(r) && (IntPtr)Get(bank,"storage")==IntPtr.Zero,
            "open menu resets confirmation and discards the pending decode");
        drain=(System.Threading.Tasks.Task)Get(bank,"draining");
        if(drain!=null && !drain.Wait(30000))throw new TimeoutException("menu cleanup");
        var size=view.GetType().GetProperty("bounds",All);
        size.SetValue(view,new Rectangle(box.X,box.Y,1920,540),null);
        Require(Math.Abs((double)Get(run,"primeAfter")-now-16.15)<.00001,"second cancellation backs off for ten seconds");
        Call(run,"SurveyWindows",now+18,true);Call(run,"PrepareWindowResume",now+18);
        Require(!Prepared(r) && (long)Get(bank,"reserved")==0,
            "smaller desktop skips the native predecode");
        size.SetValue(view,box,null);
        Call(run,"PrepareWindowResume",now+18.01);
        Require(Prepared(r),"restored native size eligible for the next clear scan");
        Call(run,"Toggle");
        Require(!Prepared(r) && Parked(r) && (IntPtr)Get(bank,"storage")==IntPtr.Zero,
            "manual pause cancels provisional work");
    }
    static void EventSleep65(){
        var key=@"Local\Mizube.IdleQA."+Guid.NewGuid().ToString("N");
        var type=typeof(Host).Assembly;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var run=(IDisposable)New("Runner",false,stop,menu)){
            var lease=type.GetType("SaverLease",true);
            var desk=Activator.CreateInstance(lease,All,null,new object[]{key},null);
            Set(run,"desktopLease",desk);
            var power=Activator.CreateInstance(type.GetType("DesktopPower",true));
            Set(run,"power",power);
            var idle=Activator.CreateInstance(type.GetType("IdleSignals60",true),All,null,new object[]{key,stop,menu},null);
            Set(run,"idle60",idle);
            Call(power,"Survey");
            foreach(string prop in new[]{"locked","disconnected","off","sleeping"})Set(power,prop,false);
            bool signals=(bool)power.GetType().GetProperty("SaverSignalsReady26",All).GetValue(power,null);
            Require((bool)Call(desk,"TryDrawing"),"first draw");
            using(var saver=(IDisposable)Activator.CreateInstance(lease,All,null,new object[]{key},null)){
                Require((bool)Call(saver,"TrySaver") && (bool)Call(idle,"Changed"),"enter signal");
                Require((bool)Call(run,"YieldToSaver",10d) && !(bool)Call(saver,"DrawingPresent"),"handoff");
                Require((double)Get(run,"leasePoll")==10+(signals?2:.25),"saver fallback seconds "+(signals?2:.25));
            }
            for(int i=0;i<10 && (double)Get(run,"leasePoll")!=0;i++){
                Call(run,"Rest60",.1);Application.DoEvents();
            }
            Require((double)Get(run,"leasePoll")==0 && !(bool)Call(run,"YieldToSaver",10.02) &&
                (bool)Call(desk,"DrawingPresent"),"exit notice preempts deadline");
            double now=Now(run);
            Set(run,"powerPoll",now+1);
            double wait=(double)Call(run,"CoveredDelay60",now+1);
            Require(wait>.25 && wait<=.8,"covered deadline 800 ms");
            Set(run,"releaseAt",now+.05);
            Require((double)Call(run,"CoveredDelay60",now+1)<=.051,"release not delayed by idle wait");
        }
    }
    static void Run(){
        EventSleep65();
        SaverDuringWake(false);SaverDuringWake(true);
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var activate=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var root=(IDisposable)New("MockWindow",IntPtr.Zero,false))
        using(var backing=(IDisposable)New("MockWindow",((NativeWindow)root).Handle,false))
        using(var icons=(IDisposable)New("MockWindow",((NativeWindow)root).Handle,true))
        using(var run=(IDisposable)New("Runner",false,stop,activate)){
            var desk=New("Desk");
            IntPtr parent=((NativeWindow)root).Handle;
            Set(desk,"prog",parent);Set(desk,"parent",parent);Set(desk,"iconRoot",parent);
            Set(desk,"icons",((NativeWindow)icons).Handle);Set(desk,"backing",((NativeWindow)backing).Handle);
            object[] coords={parent,null};
            Require((bool)typeof(Host).GetMethod("GetWindowRect",All).Invoke(null,coords),"mock bounds");
            var box=new Rectangle((int)Get(coords[1],"l")+20,(int)Get(coords[1],"t")+20,640,180);
            using(var sample=(IDisposable)New("Runner",false,stop,activate))WindowConfirmation(sample,desk,box);
            using(var sample=(IDisposable)New("Runner",false,stop,activate)){
                var hidden=(NativeWindow)New("Surface",desk,box);
                Set(sample,"layer",hidden);
                WindowDelay(sample,hidden.Handle);
            }
            var view=(NativeWindow)New("Surface",desk,box);
            Set(run,"layer",view);
            // Exercise the ordinary fallback and handoff even on a tiled GPU.
            var disable=typeof(Renderer).GetField("disableTiles",BindingFlags.Static|BindingFlags.NonPublic);
            disable.SetValue(null,true);
            try{Call(run,"Load",view.Handle,640,180);}finally{disable.SetValue(null,false);}
            Call(run,"Seek",383.0);
            var queue=Get(run,"replacement");
            var first=(Renderer)Get(run,"renderer");
            var swap=Get(first,"swap");
            // Do not require a visible desktop. Draw still calls the real DXGI
            // Present. A hidden test surface may return STATUS_OCCLUDED.
            Step(run);
            Set(run,"needsStill",false);
            Set(run,"windowPaused",true);Step(run);
            double now=(double)Get(run,"clock").GetType().GetProperty("Now").GetValue(Get(run,"clock"),null);
            Require((double)Get(run,"parkAt")>now+25 && !Parked(first) && Count(first)==60,"short pause retains only scene textures");
            Set(run,"windowPaused",false);Step(run);
            Require((double)Get(run,"parkAt")==0 && first==Get(run,"renderer"),"brief interruption reuses device");
            Set(run,"covered",true);Step(run);
            double scene=(double)Get(run,"position"),sky=(double)Get(run,"skyPosition");
            Expire(run);
            Require(Parked(first) && Count(first)==0 && swap.Equals(Get(first,"swap")) &&
                    (IntPtr)Get(first,"rt")!=IntPtr.Zero,"unload while preserving swap and target");
            Call(first,"Park");
            Require((IntPtr)Get(first,"skyView")==IntPtr.Zero && (IntPtr)Get(first,"ps")==IntPtr.Zero,"idempotent release");
            Call(run,"Toggle");Set(run,"covered",false);Step(run);
            Require(!(bool)Get(run,"waking") && (bool)Get(run,"paused"),"manual pause prevents reload");
            Call(run,"Toggle");
            Step(run);
            Require((bool)Get(run,"waking"),"async reload queued");
            Set(run,"windowPaused",true);Step(run);Wait(queue);
            Require(Get(queue,"ready")==null && !(bool)Get(run,"waking") && Parked(first),"new window cancels in-flight reload");
            Set(run,"windowPaused",false);Step(run);Wait(queue);
            var stale=(Renderer)Get(queue,"ready");
            Require(stale!=null,"ready candidate");
            // A window returns after a full decode but before the main thread
            // can take the result. No second park is reached in this case.
            Set(run,"firstParkHandles",-720);
            Set(run,"windowPaused",true);Step(run);
            Require((bool)Get(run,"keepWarm") && !(bool)Get(run,"waking") &&
                    Get(queue,"ready")==stale && Get(run,"renderer")==first &&
                    scene==(double)Get(run,"position") && sky==(double)Get(run,"skyPosition"),
                    "interrupted wake guarded without a new park or a frame");
            Call(run,"Toggle");Step(run);Call(run,"Toggle");Step(run);
            Require(Get(queue,"ready")==stale,"manual pause preserves the protected candidate");
            Set(run,"windowPaused",false);
            Set(run,"firstParkHandles",0);Set(run,"keepWarm",false);
            Set(queue,"PreferTiles",false);
            Renderer.EfficientGraphics=true;Call(run,"RefreshGraphics");
            Require((IntPtr)Get(stale,"device")==IntPtr.Zero,"changed quality retires old candidate");
            Step(run);Wait(queue);Step(run);
            var next=(Renderer)Get(run,"renderer");
            Require(next!=first && !Parked(next) && Count(next)==60 && (bool)Get(next,"efficient") &&
                    (IntPtr)Get(first,"device")==IntPtr.Zero,"wake with latest settings and retire old device");
            Require(scene==(double)Get(run,"position") && sky==(double)Get(run,"skyPosition"),"both clocks held through handoff");
            Step(run);
            Require(!(bool)Get(run,"suspended"),"resume playback");
            Call(run,"Toggle");Step(run);Expire(run);
            Require(Parked(next) && (IntPtr)Get(next,"skyView")==IntPtr.Zero,"manual pause releases sky cache");
            Call(run,"Seek",76.0);Step(run);Wait(queue);Step(run);
            Require((bool)Get(run,"paused") && !Parked((Renderer)Get(run,"renderer")) &&
                    (double)Get(run,"position")%300==76,"seek supplies a still without unpausing");
            Set(run,"covered",true);
            Set(run,"firstParkHandles",-720);Expire(run);
            Require((bool)Get(run,"keepWarm") && !Parked((Renderer)Get(run,"renderer")) &&
                (bool)Get(run,"suspended"),"handle guard stops further reloads but still pauses");
            Set(run,"keepWarm",false);Set(run,"firstParkHandles",0);Expire(run);
            Call(run,"Recover",new InvalidOperationException("Synthetic shell loss"));
            Require(Get(run,"renderer")==null && Get(run,"layer")==null,"do not reattach a parked device");
        }
    }
    [STAThread] static int Main(){
        try{Run();return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
