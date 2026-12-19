// Compiled only by Window41.cmd, never linked into Mizube.exe or Mizube.scr.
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
    // This thread exists only in Window41.exe hardware mode. Exit the test
    // process if the STA cannot return from a hung driver. Never kill Mizube.
    sealed class Guard41 : IDisposable {
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly Thread worker;
        internal Guard41(Gate41 gate,Stopwatch clock){
            worker=new Thread(new ThreadStart(delegate{
                while(!stop.WaitOne(200)){
                    if(gate.Late(clock.Elapsed.TotalSeconds)){
                        Console.Error.WriteLine("FAIL RC41 visible frame gap >= 5 seconds");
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
        var gate=new Gate41();
        var samples=new Samples41();
        double duration=hours*3600.0;
        double next=0,report=0,maxSubmit=0,maxWait=0;
        long occluded=0;
        string name="Window41-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv";
        using(var output=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read)))
        using(var process=Process.GetCurrentProcess()){
            output.AutoFlush=true;
            output.WriteLine("seconds,successfulPresents,occludedProbes,flushCalls,flushFailures,flushSkips,maxSubmitMs,maxWaitMs,privateBytes,handles,pressure,deviceHealthy,gpuDedicatedBytes,gpuSharedBytes,threads,p99FrameMs,worstVisibleGapMs,stallCount");
            var clock=Stopwatch.StartNew();
            using(var guard=new Guard41(gate,clock)){
                for(;;){
                    Application.DoEvents();
                    Require37(!form.IsDisposed && form.Visible,"Stopped early");
                    double now=clock.Elapsed.TotalSeconds;
                    bool final=now>=duration;
                    if(now>=report || final){
                        process.Refresh();
                        long d,s;
                        GpuMemorySample.Snapshot39(process.Id,out d,out s);
                        bool healthy=DeviceHealthy;
                        output.WriteLine(String.Format(CultureInfo.InvariantCulture,"{0:F3},{1},{2},{3},{4},{5},{6:F3},{7:F3},{8},{9},{10},{11},{12},{13},{14},{15},{16:F3},{17}",now,gate.Frames,occluded,Attempts35,Failures35,Skipped35,1000*maxSubmit,1000*maxWait,process.PrivateMemorySize64,process.HandleCount,Pressure36,healthy,d,s,process.Threads.Count,samples.P99(),gate.MaxGap*1000,watch38.Count));
                        Require37(healthy && watch38.Count==0 && !gate.Late(now),"Driver error or frame stall");
                        if(final)break;
                        samples.Clear();maxSubmit=maxWait=0;report=now+30;
                    }
                    if(now<next){Thread.Sleep(1);continue;}
                    if(form.WindowState==FormWindowState.Minimized || !ProbeVisibility()){
                        occluded++;gate.Hidden(clock.Elapsed.TotalSeconds);samples.Pause();next=now+.25;continue;
                    }
                    gate.Visible(clock.Elapsed.TotalSeconds);
                    double period=Cooling35?1/60.0:1/120.0;
                    next+=period;if(next<now)next=now+period;
                    SyncInterval=1;PlanWait(next-now,120);
                    long before=Presented38;
                    Draw(now%MeadowPeriod,now%SkyPeriod,true);
                    double end=clock.Elapsed.TotalSeconds;
                    if(Occluded){gate.Hidden(end);samples.Pause();occluded++;next=end+.25;}
                    else if(Presented38!=before){gate.Presented(end);samples.Frame(end);}
                    maxSubmit=Math.Max(maxSubmit,PresentSeconds35);
                    maxWait=Math.Max(maxWait,CompositorWait);
                }
                Require37(gate.Complete(clock.Elapsed.TotalSeconds,duration) && watch38.Count==0,"Incomplete or stalled hardware run");
            }
            Console.WriteLine("PASS RC41 hardware duration={0:F1}s successful={1} CSV={2}",clock.Elapsed.TotalSeconds,gate.Frames,name);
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
        Require37(!retry.Allowed(20000),"Unbounded saver attempts");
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
    [STAThread] public static int Main(string[] args){
        if(args.Length!=1 || (args[0]!="smoke" && args[0]!="8" && args[0]!="24"))return 2;
        try{
            bool smoke=args[0]=="smoke";
            ForceSoftware=smoke;
            if(smoke){Traces37();GateTests41();SharedQueries41();SaverTests41();CacheTests41();}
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
                    if(smoke){r.Smoke37(panel);r.StallTest41();}else r.Long41(f,int.Parse(args[0]));
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
