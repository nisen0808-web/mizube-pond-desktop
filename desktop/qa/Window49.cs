// Compiled only by Window49.cmd, never linked into Mizube.exe or Mizube.scr.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

public sealed unsafe partial class Renderer {
    static void Require37(bool ok,string message){
        if(!ok)throw new Exception(message);
    }
    static void Traces37(){
        FlushGuard35 g=new FlushGuard35();
        int calls=0;
        for(int frame=0;frame<72000;frame++){
            double now=frame/120.0;
            if(g.Cooling(now))continue;
            calls++;g.Record(now,0,1/120.0,false);
        }
        Require37(calls>=300 && calls<=305,"Unexpected retry cadence");
        Require37(g.Record(606,.008,1/120.0,true) && !g.Cooling(606),"Cooldown stuck");
        g.Record(607,.06,1/120.0,true);g.Record(608,.06,1/120.0,true);
        Require37(!g.Cooling(608.1),"Single spike triggered a cooldown");
        g.Record(609,.06,1/120.0,true);
        Require37(g.Cooling(609.1) && !g.Cooling(609.26),"Three slow waits");
        g.Record(610,.08,.04,true);
        Require37(!g.Cooling(610),"Long interval must allow normal waits");
        var m=new Budget36();
        long unit=1024L*1024;
        m.Observe(30,true,100*unit,30*unit);
        m.Observe(60,true,300*unit,86*unit);
        m.Observe(90,true,300*unit,86*unit);
        Require37(!m.Raised(90),"Short-lived memory pressure");
        m.Observe(120,true,300*unit,86*unit);
        Require37(m.Raised(120) && !m.Raised(195),"Missing or unbounded pressure");
        m.Observe(150,true,300*unit,85*unit);
        Require37(!m.Raised(150),"Pressure did not clear");
        for(int i=180;i<=240;i+=30)m.Observe(i,true,356*unit,30*unit);
        Require37(m.Raised(240),"Second pressure interval");
        m.Observe(270,false,0,0);
        Require37(!m.Raised(270),"Bad counter retained");
        m.Observe(300,true,long.MaxValue,1);
        m.Observe(330,true,0,0);m.Observe(360,true,500*unit,0);m.Observe(390,true,500*unit,0);
        m.Observe(480,true,500*unit,0);
        Require37(!m.Raised(480),"Stale samples accepted");
        Console.WriteLine("PASS RC37 simulated continuous flush failure 600s 120Hz 72000 frames, attempts={0}; spike/reset and memory traces",calls);
    }
    void Faults37(IntPtr hwnd){
        var real=submit;
        try{
            int calls=0;
            submit=delegate{return 0;};
            ResetTiming35();
            InjectFlush35=delegate{calls++;return -1;};
            long skipped=Skipped35;
            present(swap,1,0);present(swap,1,0);
            Require37(calls==1 && Skipped35==skipped+1 && !CompositorSynced && Cooling35,"Failed wait did not back off");
            ResetTiming35();calls=0;
            InjectFlush35=delegate{calls++;return 0;};
            using(var prior=new Renderer(IntPtr.Zero,160,90,false,null,false)){
                prior.SyncInterval=4;prior.PlanWait(-1,120);
                InheritPlan35(prior);
                Require37(SyncInterval==4 && lastWaitTick!=0 && lastWaitTick==prior.lastWaitTick && expected35==prior.expected35,"Lost device handoff plan");
            }
            present(swap,1,0);
            Require37(calls==1 && lastWaitTick==0 && CompositorSynced,"Expired deadline over-waited");
            submit=delegate{return StatusOccluded;};
            present(swap,1,0);
            Require37(Occluded && calls==1,"Occluded frame waited");
            submit=delegate{return unchecked((int)0x887A0005);};
            bool thrown=false;
            try{Draw(1,1,true);}
            catch(InvalidOperationException e){thrown=e.Message.Contains("887A0005");}
            Require37(thrown && calls==1,"Lost-device result did not propagate");
            submit=delegate{return 0;};
            present(swap,0,0);
            Require37(calls==1,"Unsynced draw waited");
            SetOutput("MIZUBE-NO-SUCH-OUTPUT-37");
            SyncInterval=2;PlanWait(.02,120);
            present(swap,1,0);
            var old=outputClock;
            Require37(old!=null && !OutputSynced && calls==1 && lastWaitTick==0,"Secondary fell through to primary");
            PlanWait(.02,120);
            DetachWindow();
            Require37(SelectedOutput==null && outputClock==null && lastWaitTick==0 && !Cooling35,"Stale output");
            Require37(SpinWait.SpinUntil(delegate{return old.Finished37;},5000),"Timing worker leaked");
            AttachWindow(hwnd,640,180);
            real=submit;
            Console.WriteLine("PASS RC37 injected failure, skipped retry, handoff, occlusion, lost-device propagation, missing secondary, worker exit and reattach");
        }finally{
            InjectFlush35=null;
            if(swap!=Nil)submit=real;
            SyncInterval=1;
        }
    }
    void Smoke37(Panel panel){
        Require37(Software,"Expected WARP");
        var texture=textures["fuji"];
        for(int i=0;i<8;i++){
            int w=i%2==0?608:640;
            Resize(w,180);
            PlanWait(1/60.0,60);
            Draw(i*.125,i*.125,true);
            Application.DoEvents();
            DetachWindow();
            AttachWindow(panel.Handle,w,180);
            Require37(DeviceHealthy && textures["fuji"]==texture && watch36==null,"Window reconnect");
        }
        PlanWait(1/60.0,60);Draw(1,1,true);
        Console.WriteLine("PASS RC37 real WARP HWND 9 frames, 8 reattachments, DwmFlush attempts={0}, failures={1}, skips={2}, occluded={3}",Attempts35,Failures35,Skipped35,Occluded);
        Faults37(panel.Handle);
        Draw(2,2,false);
        Require37(DeviceHealthy && textures["fuji"]==texture,"Post-fault rendering");
        Console.WriteLine("PASS RC37 post-fault native swap submission on same device");
    }
    // A test-only heartbeat. Wall time by itself is never a pass.
    // No WinForms, renderer or COM call may run under this lock.
    sealed class Gate41 {
        readonly object gate=new object();
        double last,hiddenAt=-1,excluded,maxGap;
        long frames;
        bool missed;
        void Inspect(double now){
            if(hiddenAt>=0)return;
            double gap=now-last;
            maxGap=Math.Max(maxGap,gap);
            if(gap>=5)missed=true;
        }
        internal bool Late(double now){lock(gate){Inspect(now);return missed;}}
        internal void Hidden(double now){
            lock(gate){if(hiddenAt<0){Inspect(now);hiddenAt=now;}}
        }
        internal void Visible(double now){
            lock(gate){if(hiddenAt>=0){excluded+=now-hiddenAt;hiddenAt=-1;last=now;}}
        }
        internal void Presented(double now){
            lock(gate){
                if(hiddenAt>=0)return;
                Inspect(now);last=now;frames++;
            }
        }
        internal bool Complete(double now,double target){
            lock(gate){
                Inspect(now);
                double unavailable=excluded+(hiddenAt<0?0:now-hiddenAt);
                return now>=target && now-unavailable>=.95*target && frames>0 && !missed;
            }
        }
        internal long Frames{get{lock(gate)return frames;}}
        internal double MaxGap{get{lock(gate)return maxGap;}}
    }
    // This thread exists only in Window49.exe hardware mode. Exit the test
    // process if the STA cannot return from a hung driver. Never kill Mizube.
    sealed class Guard41 : IDisposable {
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly Thread worker;
        internal Guard41(Gate41 gate,Stopwatch clock,double duration){
            worker=new Thread(new ThreadStart(delegate{
                while(!stop.WaitOne(200)){
                    if(gate.Late(clock.Elapsed.TotalSeconds) || clock.Elapsed.TotalSeconds>duration+60){
                        Console.Error.WriteLine("FAIL RC49 visible frame gap >= 5 seconds or overrun > 60 seconds");
                        Environment.Exit(41);
                    }
                }
            })){IsBackground=true,Name="RC41 long-test heartbeat"};
            worker.Start();
        }
        public void Dispose(){stop.Set();worker.Join();stop.Dispose();}
    }
    sealed class Samples41 {
        readonly int[] buckets=new int[1002];
        int count;
        double prior=-1;
        internal void Pause(){prior=-1;}
        internal void Frame(double now){
            if(prior>=0){
                count++;
                int ms=(int)Math.Min(1001,Math.Ceiling(1000*(now-prior)));
                buckets[Math.Max(0,ms)]++;
            }
            prior=now;
        }
        internal string P99(){
            if(count==0)return "NA";
            int remaining=(int)Math.Ceiling(.99*count);
            for(int i=0;i<buckets.Length;i++){
                remaining-=buckets[i];
                if(remaining<=0)return i==1001?">1000":i.ToString(CultureInfo.InvariantCulture);
            }
            return "NA";
        }
        internal void Clear(){Array.Clear(buckets,0,buckets.Length);count=0;}
    }
    void Long41(Form form,int hours){
        Require37(!Software && width==7680 && height==2160,"Requires hardware and native surface");
        double hz57=DisplayTiming.PathRate(Screen.PrimaryScreen.DeviceName,120);
        Require37(Is120Hz57(hz57),"Requires verified 120 Hz primary display");
        Console.WriteLine("Verified display Hz={0:F3}",hz57);
        var gate=new Gate41();
        var samples=new Samples41();var stats=new Cadence42();
        double duration=hours*3600.0;
        double next=0,report=0,maxSubmit=0,maxWait=0;
        long occluded=0;
        string name="Window49-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv";
        using(var output=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read)))
        using(var process=Process.GetCurrentProcess()){
            output.AutoFlush=true;
            output.WriteLine("seconds,successfulPresents,occludedProbes,flushCalls,flushFailures,flushSkips,maxSubmitMs,maxWaitMs,privateBytes,handles,pressure,deviceHealthy,gpuDedicatedBytes,gpuSharedBytes,threads,p99FrameMs,worstVisibleGapMs,stallCount,submittedFPS,gaps100ms,missedSlots,longestBurst,ratio,badWindows,pressureStage2,cpuMsTotal,gpuSampleAvailable");
            var clock=Stopwatch.StartNew();
            using(var guard=new Guard41(gate,clock,duration)){
                for(;;){
                    Application.DoEvents();
                    Require37(!form.IsDisposed && form.Visible,"Stopped early");
                    double now=clock.Elapsed.TotalSeconds;
                    bool final=now>=duration;
                    if(now>=report || final){
                        process.Refresh();
                Require37(Screen.PrimaryScreen.Bounds.Size==form.ClientSize &&
                    Is120Hz57(DisplayTiming.PathRate(Screen.PrimaryScreen.DeviceName,120)),"Display changed");
                        long d,s;
                        bool hasVideo65=GpuMemorySample.ForLog59(process.Id,out d,out s);
                        bool healthy=DeviceHealthy;
                        output.WriteLine(String.Format(CultureInfo.InvariantCulture,"{0:F3},{1},{2},{3},{4},{5},{6:F3},{7:F3},{8},{9},{10},{11},{12},{13},{14},{15},{16:F3},{17},{18:F2},{19},{20},{21},{22:F4},{23},{24},{25:F1},{26}",now,gate.Frames,occluded,Attempts35,Failures35,Skipped35,1000*maxSubmit,1000*maxWait,process.PrivateMemorySize64,process.HandleCount,Pressure36,healthy,d,s,process.Threads.Count,samples.P99(),gate.MaxGap*1000,watch38.Count,stats.FPS,stats.Gaps,stats.Missed,stats.Longest,stats.Ratio,stats.BadWindows,Severe45,process.TotalProcessorTime.TotalMilliseconds,hasVideo65));
                        Require37(healthy && watch38.Count==0 && !gate.Late(now),"Driver error or frame stall");
                        if(final)break;
                        samples.Clear();maxSubmit=maxWait=0;report=now+30;
                    }
                    if(now<next){Thread.Sleep(1);continue;}
                    if(form.WindowState==FormWindowState.Minimized || !ProbeVisibility()){
                        occluded++;gate.Hidden(clock.Elapsed.TotalSeconds);samples.Pause();stats.Break();next=now+.25;continue;
                    }
                    gate.Visible(clock.Elapsed.TotalSeconds);
                    double period=Cooling35 || Severe45?2/hz57:1/hz57;
                    next+=period;if(next<now)next=now+period;
                    SyncInterval=1;PlanWait(next-now,hz57);
                    long before=Presented38;
                    Draw(now%MeadowPeriod,now%SkyPeriod,true);
                    double end=clock.Elapsed.TotalSeconds;
                    if(Occluded){gate.Hidden(end);samples.Pause();stats.Break();occluded++;next=end+.25;}
                    else if(Presented38!=before){gate.Presented(end);samples.Frame(end);stats.Frame(end,period);}
                    maxSubmit=Math.Max(maxSubmit,PresentSeconds35);
                    maxWait=Math.Max(maxWait,CompositorWait);
                }
                Require37(stats.Pass(duration),"Unsustained cadence, see FPS, gaps and bad windows");
                Require37(gate.Complete(clock.Elapsed.TotalSeconds,duration) && watch38.Count==0,"Incomplete or stalled hardware run");
            }
            Console.WriteLine("PASS RC49 hardware duration={0:F1}s successful={1} CSV={2}",clock.Elapsed.TotalSeconds,gate.Frames,name);
        }
    }
    static void GateTests41(){
        var g=new Gate41();
        Require37(!g.Late(4.999) && g.Late(5),"5s boundary");
        g.Presented(6);
        Require37(!g.Complete(6,6),"Recovered stall was forgotten");
        g=new Gate41();g.Presented(1);
        Require37(!g.Complete(86400,86400),"One-frame 24h false pass");
        g=new Gate41();g.Hidden(0);g.Presented(5);
        Require37(!g.Late(3600) && g.Frames==0 && !g.Complete(3600,3600),"Occlusion should not count");
        g=new Gate41();g.Presented(.1);g.Hidden(.2);g.Visible(90);g.Presented(91);
        Require37(!g.Late(92) && !g.Complete(92,92),"Insufficient visible coverage");
        g=new Gate41();g.Presented(1);g.Hidden(2);g.Visible(3);
        for(int i=4;i<=100;i++)g.Presented(i);
        Require37(g.Complete(100,100) && !g.Complete(100,101) && !g.Complete(105,105),"Tail gap, time or resume");
        var gaps=new Samples41();
        gaps.Frame(0);gaps.Pause();gaps.Frame(1234);Require37(gaps.P99()=="NA","Hidden gap counted");
        gaps.Frame(1234.0085);Require37(gaps.P99()=="9","Frame histogram");
        foreach(int hours in new int[]{8,24}){
            g=new Gate41();
            for(int f=1;f<=hours*3600*120;f++)g.Presented(f/120.0);
            Require37(g.Complete(hours*3600,hours*3600),"Continuous simulated run");
            Console.WriteLine("PASS RC41 simulated {0}h 120Hz frames={1} and tail checks",hours,g.Frames);
        }
        Console.WriteLine("PASS RC41 one-frame 24h, recovered stall, hidden-only and short-run false passes rejected");
    }
    static void SharedQueries41(){
        long d,s;
        int calls=0;
        GpuMemorySample.Fake39=delegate(int pid,out long dedicated,out long shared){
            Interlocked.Increment(ref calls);
            dedicated=42;shared=21;return pid!=3;
        };
        try{
            for(int i=0;i<100;i++)Require37(GpuMemorySample.TryRead(1,out d,out s) && d==42 && s==21,"Shared result");
            Require37(calls==1 && GpuMemorySample.TryRead(2,out d,out s) && calls==2,"PID key");
            Require37(!GpuMemorySample.TryRead(3,out d,out s) && !GpuMemorySample.TryRead(3,out d,out s) &&
                      d==0 && s==0 && calls==3 && !GpuMemorySample.Snapshot39(3,out d,out s),"Failed counter stale");
            using(var started=new ManualResetEvent(false))
            using(var release=new ManualResetEvent(false)){
                GpuMemorySample.Fake39=delegate(int pid,out long dedicated,out long shared){
                    Interlocked.Increment(ref calls);started.Set();release.WaitOne(3000);dedicated=77;shared=88;return true;
                };
                var worker=new Thread(new ThreadStart(delegate{long a,b;GpuMemorySample.TryRead(4,out a,out b);}));
                worker.Start();
                try{
                    Require37(started.WaitOne(2500),"Sampler start");
                    Require37(!GpuMemorySample.TryRead(4,out d,out s) && calls==4,"Overlapping native reads");
                }finally{release.Set();worker.Join();}
                Require37(GpuMemorySample.Snapshot39(4,out d,out s) && d==77 && s==88,"Snapshot");
            }
        }finally{GpuMemorySample.Fake39=null;}
        Console.WriteLine("PASS RC39 injected 100 same-PID reads -> 1 query; PID changes, failed sample and bounded concurrent query");
    }
    static void SaverTests41(){
        var retry=new Host.SaverRetry40();
        Require37(retry.Allowed(0),"First start");
        retry.Failed(0);Require37(!retry.Allowed(1.999) && retry.Allowed(2),"2 second retry");
        retry.Failed(2);Require37(!retry.Allowed(11.999) && retry.Allowed(12),"10 second retry");
        retry.Failed(12);Require37(!retry.Allowed(71.999) && retry.Allowed(72),"60 second retry");
        retry.Presented(73);retry.Break();retry.Presented(174);retry.Failed(175);
        Require37(!retry.Allowed(474.99) && retry.Allowed(475),"Bounded fallback probe");
        retry=new Host.SaverRetry40();retry.Failed(0);
        for(int i=2;i<=62;i++)retry.Presented(i);
        retry.Failed(63);Require37(retry.Allowed(65),"Stable rearm");
        Require37(Host.SaverRetry40.Period(0,false)==1.0/30 &&
                  Host.SaverRetry40.Period(0,true)==1.0/15 &&
                  Host.SaverRetry40.Period(1,false)==1.0/15,"Saver cap");
        string key="MizubeRC41-"+Guid.NewGuid().ToString("N");
        using(var wall=new SaverLease(key)){
            for(int i=0;i<100;i++){
                Require37(wall.TryDrawing(),"Acquire wallpaper");
                using(var saver=new SaverLease(key)){
                    Require37(saver.TrySaver() && saver.DrawingPresent(),"Saver arrival");
                    wall.LeaveDrawing();
                    Require37(!saver.DrawingPresent() && !wall.TryDrawing(),"Exclusive saver retry");
                }
                Require37(wall.TryDrawing(),"Resume after saver");
                wall.LeaveDrawing();
            }
        }
        Console.WriteLine("PASS RC40 2/10/60s bounded retry, interrupted recovery, 15/30 cap and 100 real lease handoffs");
    }
    static void CacheTests41(){
        bool old=EfficientGraphics,fit=Panorama;
        try{
            EfficientGraphics=true;Panorama=false;
            using(var r=new Renderer(IntPtr.Zero,640,180,false,null,false)){
                r.Software=false; // Force shader path only on this WARP test renderer.
                try{
                    r.Draw(7,0,false);
                    Require37(r.skyView!=Nil && r.SkyDraws39==2,"Cache missing");
                    byte[] first=r.Capture();
                    for(int n=1;n<10;n++)r.Draw(7,n*.005,false);
                    Require37(r.ViewChanges39==1 && r.SkyDraws39==2,"Redundant recompute");
                    r.Draw(7,1.0/15,false);r.Draw(7,0,false);
                    Require37(r.SkyDraws39==4 && Same41(first,r.Capture()),"Backstep mismatch");
                    r.Draw(7,SkyPeriod-1.0/15,false);r.Draw(7,0,false);
                    Require37(r.SkyDraws39==6 && Same41(first,r.Capture()),"Wrap mismatch");
                    Panorama=true;r.Draw(7,0,false);
                    r.Resize(520,180);r.Draw(7,0,false);
                    Require37(r.ViewChanges39==3,"View invalidation");
                }finally{r.Software=true;}
            }
        }finally{EfficientGraphics=old;Panorama=fit;}
        Console.WriteLine("PASS RC39 WARP cached view x10, reverse and wrap reuse pixel equality, panorama and resize invalidation");
    }
    static bool Same41(byte[] a,byte[] b){
        if(a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }
    void StallTest41(){
        long start=Presented38;
        int prior=watch38.Count;
        var saved=submit;
        try{
            submit=delegate{return StatusOccluded;};
            Draw(3,3,true);Require37(Presented38==start,"Occlusion marked successful");
            submit=delegate{return 0;};
            ResetTiming35();
            bool observed=false;
            InjectFlush35=delegate{
                Thread.Sleep(6000);
                observed=SpinWait.SpinUntil(delegate{return watch38.Count>prior;},2500);
                return 0;
            };
            Draw(4,4,true);
            Require37(observed && watch38.Count==prior+1 && Stall38.Contains("-dwm-") && Presented38==start+1,"No independent DWM incident");
        }finally{InjectFlush35=null;submit=saved;}
        Draw(5,5,false);
        Require37(DeviceHealthy && watch38.Count==prior+1,"Stall recovery or duplicate");
        Console.WriteLine("PASS RC38 real timer observed one injected 6 second DWM stall before it returned; post-stall drawing OK");
    }
    static void Policies49(){
        foreach(int hz in new int[]{15,30,60,120}){
            var c=new Cadence42();
            for(int i=0;i<=hz*90;i++)c.Frame(i/(double)hz,1.0/hz);
            Require37(c.Pass(90) && c.Gaps==0 && c.Missed==0,"Healthy cadence "+hz);
        }
        foreach(double dt in new double[]{.025,.10,1,4}){
            var c=new Cadence42();
            for(double now=0;now<=28800;now+=dt)c.Frame(now,1/120.0);
            Require37(!c.Pass(28800) && c.BadWindows>0 && c.Missed>0,"Slow trace passed "+dt);
            if(dt>=.10)Require37(c.Gaps>0,"Missed 100 ms stall");
        }
        var mixed=new Cadence42();
        mixed.Frame(0,.01);mixed.Frame(.1,.01);mixed.Frame(.2,.01);mixed.Break();
        mixed.Frame(1000,.01);mixed.Frame(1000.01,.01);
        Require37(mixed.Gaps==2 && mixed.Missed==18 && mixed.Longest==18,"Pause or burst counters");
        Console.WriteLine("PASS RC42 normal 15/30/60/120Hz; simulated 8h 25ms, 100ms, 1s, 4s spacing at 120Hz rejected; pause excluded");
        var retry=new Host.SaverRetry40();
        retry.Failed(0);retry.Failed(2);retry.Failed(12);retry.Failed(72);
        retry.Visibility44(88,true);
        Require37(!retry.Allowed(900),"Retry while hidden");
        retry.Visibility44(100,false);
        Require37(!retry.Allowed(101) && retry.Allowed(102),"Resume signal");
        retry.Failed(102);retry.Visibility44(110,false);
        Require37(!retry.Allowed(401) && retry.Allowed(402),"Unbounded probes");
        retry.Presented(402);retry.Presented(470);retry.Failed(471);
        Require37(!retry.Allowed(474),"Long gap falsely rearms");
        Console.WriteLine("PASS RC44 exhausted saver resumes on wake; bounded 300s probes; no hidden restart or false stable interval");
        for(int metric=0;metric<4;metric++){
            var trend=new Growth45();
            for(int i=0;i<=6;i++){
                double now=1+30*i;
                trend.Add(now,metric==0?i*(90L<<20):0,metric==1?i*(90L<<20):0,metric==2?50*i:0,metric==3?3*i:0);
                Require37(trend.Level(now)==(i<3?0:i<6?1:2),"Escalation "+metric);
            }
            Require37(trend.Level(256)==0,"Expired signal");
            trend.Add(271,1L<<30,1L<<30,2000,200);
            Require37(trend.Level(271)==0,"Stale baseline");
            for(int i=1;i<=9;i++)trend.Add(271+30*i,1L<<30,1L<<30,2000,200);
            Require37(trend.Level(541)==0,"High plateau");
        }
        Console.WriteLine("PASS RC45 four synthetic trends, two pressure levels, missing samples, expiry and plateau");
    }
    static void Events49(Form form){
        using(var events=new WindowEvents43()){
            Require37(WindowEvents43.Interval(true,false)==.25 && WindowEvents43.Interval(true,true)==.8,"Polling fallback");
            Require37(events.Start(),"WinEvent registration unavailable");
            events.Take(0);
            var start=form.Location;
            form.Location=new Point(start.X+2,start.Y+3);
            var clock=Stopwatch.StartNew();bool signal=false;
            while(clock.ElapsedMilliseconds<2500){
                Application.DoEvents();
                if(events.Take(1+clock.Elapsed.TotalSeconds)){signal=true;break;}
                Thread.Sleep(10);
            }
            Require37(signal,"No native invalidation");
            form.Location=start;
            int scans=0;
            for(int i=0;i<10000;i++){
                events.Invalidate();
                if(events.Take(10+i*.0001))scans++;
            }
            Require37(scans>=30 && scans<=32,"Drag coalescing");
            Console.WriteLine("PASS RC43 Windows event on moved form; 10000 synthetic invalidations in 1s -> {0} surveys",scans);
        }
    }
    static void Output49(){
        using(var release=new ManualResetEvent(false))
        using(var entered=new ManualResetEvent(false)){
            OutputClock a=null,b=null;
            try{
                int calls=0;
                OutputClock.TestBlank46=delegate{if(Interlocked.Increment(ref calls)==1){entered.Set();release.WaitOne(4000);}return 0;};
                a=OutputClock.Acquire("qa-late");
                Require37(a!=null && !a.Wait(1,0) && entered.WaitOne(1000),"Expected finite timeout");
                release.Set();
                Require37(SpinWait.SpinUntil(delegate{return a.Wait(1,0);},2200),"Late success kept full penalty");
                a.Stop();Require37(SpinWait.SpinUntil(delegate{return a.Finished37;},2000),"Retire late worker");
                release.Reset();entered.Reset();
                OutputClock.TestBlank46=delegate{entered.Set();release.WaitOne(5000);return 0;};
                a=OutputClock.Acquire("qa-blocked1");
                Require37(a!=null && !a.Wait(1,0) && entered.WaitOne(1000),"Blocked 1");a.Stop();
                entered.Reset();b=OutputClock.Acquire("qa-blocked2");
                Require37(b!=null && !b.Wait(1,0) && entered.WaitOne(1000),"Blocked 2");b.Stop();
                for(int i=0;i<100;i++)Require37(OutputClock.Acquire("qa-deny")==null,"Worker creation unbounded");
                Require37(OutputClock.Active46==2,"Worker cap");
                release.Set();Require37(SpinWait.SpinUntil(delegate{return OutputClock.Active46==0;},3000),"Worker count not recovered");
                OutputClock.TestBlank46=delegate{return -1;};
                a=OutputClock.Acquire("qa-failure");
                Require37(a!=null && !a.Wait(1,0),"Failure misreported");
            }finally{
                release.Set();if(a!=null)a.Stop();if(b!=null)b.Stop();
                OutputClock.TestBlank46=null;
            }
            Require37(SpinWait.SpinUntil(delegate{return OutputClock.Active46==0;},3000),"Outstanding output worker");
        }
        Console.WriteLine("PASS RC46 late vs failed waits; two blocked workers, 100 reconnect attempts capped, final active=0");
    }
    [STAThread] public static int Main(string[] args){
        if(args.Length!=1 || (args[0]!="smoke" && args[0]!="8" && args[0]!="24"))return 2;
        try{
            bool smoke=args[0]=="smoke";
            ForceSoftware=smoke;
            if(smoke){TestTrend57();TestSaver57();TestStress57();TestCycle57();Traces37();GateTests41();SharedQueries41();SaverTests41();CacheTests41();Policies49();Output49();TestResource65();TestIdle65();TestLayers65();TestSoak66();}
            using(var f=new Form())
            using(var panel=new Panel()){
                f.StartPosition=FormStartPosition.Manual;
                f.FormBorderStyle=FormBorderStyle.None;
                f.ShowInTaskbar=!smoke;
                f.Location=smoke?new Point(10,10):Screen.PrimaryScreen.Bounds.Location;
                f.ClientSize=smoke?new Size(640,180):new Size(7680,2160);
                f.KeyPreview=true;
                f.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)f.Close();};
                panel.Dock=DockStyle.Fill;f.Controls.Add(panel);
                f.Show();Application.DoEvents();
                if(!smoke)Require37(Screen.PrimaryScreen.Bounds.Size==f.ClientSize && panel.ClientSize==new Size(7680,2160),"Primary screen must be 7680x2160");
                using(var r=new Renderer(panel.Handle,panel.Width,panel.Height,!smoke,null,!smoke)){
                    if(smoke){Events49(f);r.Smoke37(panel);r.StallTest41();}else r.Long41(f,int.Parse(args[0]));
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
