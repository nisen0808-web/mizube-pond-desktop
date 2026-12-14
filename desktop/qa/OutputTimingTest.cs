// Build with /platform:x64 /r:Mizube.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll.
// OutputTimingTest.exe [seconds per screen] [\\.\DISPLAY2] [--draw] [--present]
// This tests the real target-output clock, including when forced on a primary.
// Optional drawing is offscreen. No desktop changes or physical scan-out claims.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class OutputTimingTest {
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    delegate void Flush(IntPtr context);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}

    // Substitute a delayed driver return on a private QA instance. A late
    // completion must never signal the next output or block a mode change.
    static int Stall(IntPtr unused){System.Threading.Thread.Sleep(800);return 0;}
    static int blanks;
    static int CountBlank(IntPtr unused){blanks++;return 0;}
    static int FailedBlank(IntPtr unused){blanks++;return -1;}
    static void ReplaceWait(Renderer r,string method){
        var clock=typeof(Renderer).GetField("outputClock",Instance).GetValue(r);
        var callback=clock.GetType().GetField("blank",Instance);
        callback.SetValue(clock,Delegate.CreateDelegate(callback.FieldType,
            typeof(OutputTimingTest).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Static)));
    }
    static void Probe(Renderer r,Screen display,int seconds,bool draw){
        var type=typeof(Renderer);
        var select=(Action<string>)Delegate.CreateDelegate(typeof(Action<string>),r,type.GetMethod("SetOutput",Instance));
        var wait=(Func<int,bool>)Delegate.CreateDelegate(typeof(Func<int,bool>),r,type.GetMethod("WaitForOutput",Instance));
        var synced=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),r,type.GetProperty("OutputSynced",Instance).GetGetMethod(true));
        var release=(Action)Delegate.CreateDelegate(typeof(Action),r,type.GetMethod("ReleaseOutput",Instance));
        var rate=typeof(Host).GetMethod("RefreshRate",BindingFlags.NonPublic|BindingFlags.Static);
        double hz=(double)rate.Invoke(null,new object[]{display});
        var ctx=(IntPtr)type.GetField("context",Instance).GetValue(r);
        var flush=(Flush)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(ctx),111*IntPtr.Size),typeof(Flush));
        try{
            select(null);Check(!wait(1) && !synced(),"primary fallback");
            select(@"\\.\DISPLAY99999999");
            Check(wait(1) && !synced(),"missing output fallback");
            var retry=Stopwatch.StartNew();
            for(int i=0;i<20;i++)Check(wait(1) && !synced(),"backoff");
            Check(retry.ElapsedMilliseconds<100,"missing output caused a rescan");
            select(display.DeviceName.ToLowerInvariant());
            Check(wait(0) && !synced(),"disabled interval");
            // Warm up and exercise the multi-refresh path.
            for(int i=0;i<5;i++)Check(wait(1) && synced(),"output unavailable "+display.DeviceName);
            var twice=Stopwatch.StartNew();
            for(int i=0;i<6;i++)Check(wait(2) && synced(),"multi-refresh wait");
            twice.Stop();
            Check(twice.Elapsed.TotalSeconds*hz>8,"multi-refresh returned early");
            select(display.DeviceName);
            Console.WriteLine("{0} primary={1} Hz={2:F6} sync=2 x6 elapsed={3:F2}ms draw={4}",
                display.DeviceName,display.Primary,hz,twice.Elapsed.TotalMilliseconds,draw);
            // Exclude driver shader initialization and the first texture uploads.
            if(draw){
                for(int i=0;i<12;i++){
                    r.Draw(i/hz,false);flush(ctx);
                    Check(wait(1) && synced(),"draw warmup");
                }
            }
            int misses=0;
            var deltas=new List<double>();
            var watch=Stopwatch.StartNew();
            long last=watch.ElapsedTicks;
            while(watch.Elapsed.TotalSeconds<seconds){
                if(draw){r.Draw(watch.Elapsed.TotalSeconds,false);flush(ctx);}
                Check(wait(1) && synced(),"lost synchronization");
                long now=watch.ElapsedTicks;
                double elapsed=(now-last)*1000.0/Stopwatch.Frequency;
                if(elapsed>1500/hz)misses++;
                deltas.Add(elapsed);last=now;
            }
            deltas.Sort();
            int n=deltas.Count;
            Console.WriteLine("n={0} waits/s={1:F3} interval ms min={2:F3} p50={3:F3} p95={4:F3} p99={5:F3} max={6:F3} over1.5x={7}",
                n,n*Stopwatch.Frequency/(double)last,deltas[0],deltas[n/2],deltas[n*95/100],deltas[n*99/100],deltas[n-1],misses);
            Check(deltas[n/2]*hz>500 && deltas[n/2]*hz<1600,"unexpected vblank period");
            select(null);Check(!wait(1) && !synced(),"stale secondary");
            select(display.DeviceName);
            Check(wait(1) && synced(),"rebind");
            // Count actual worker calls independently of jitter and panel rate.
            var plan=(Action<double,double>)Delegate.CreateDelegate(typeof(Action<double,double>),r,type.GetMethod("PlanWait",Instance));
            var interval=type.GetField("SyncInterval",Instance);
            interval.SetValue(r,4);
            ReplaceWait(r,"CountBlank");
            blanks=0;plan(-1,hz);
            Check(wait(4) && synced() && blanks==1,"expired plan must wait exactly once");
            blanks=0;
            Check(wait(4) && synced() && blanks==4,"stale deadline leaked into next frame");
            blanks=0;plan(1,hz);
            Check(wait(4) && synced() && blanks==4,"unexpired plan skipped a wait");
            ReplaceWait(r,"FailedBlank");
            blanks=0;plan(-1,hz);
            Check(wait(4) && !synced() && blanks==1,"failed vblank counted as success");
            interval.SetValue(r,1);
            Console.WriteLine("PASS expired, unplanned, future and failed target-output waits");
            select(null);select(display.DeviceName);
            Check(wait(1) && synced(),"recover after failed wait");
            ReplaceWait(r,"Stall");
            var hung=Stopwatch.StartNew();
            Check(wait(1) && !synced(),"driver timeout");
            Check(wait(1) && !synced(),"pending wait fallback");
            select(null);
            Check(!wait(1) && !synced() && hung.ElapsedMilliseconds<600,"release blocked on driver");
            Console.WriteLine("PASS simulated stall, fallback and deselect in {0} ms",hung.ElapsedMilliseconds);
        }finally{release();}
        Check(!wait(1) && !synced(),"post-release");
    }
    // Exercise the production submit path on a private hidden swap chain.
    // Some drivers report OCCLUDED for hidden HWNDs; never treat that as a wait.
    static void PresentProbe(Screen screen){
        var type=typeof(Renderer);
        using(var panel=new Panel()){
            panel.Size=screen.Bounds.Size;
            using(var renderer=new Renderer(panel.Handle,panel.Width,panel.Height)){
                type.GetMethod("SetOutput",Instance).Invoke(renderer,new object[]{screen.DeviceName});
                var synced=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),renderer,type.GetProperty("OutputSynced",Instance).GetGetMethod(true));
                var hidden=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),renderer,type.GetProperty("Occluded",Instance).GetGetMethod(true));
                double hz=(double)typeof(Host).GetMethod("RefreshRate",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{screen});
                foreach(int divisor in new[]{1,2}){
                    type.GetField("SyncInterval",Instance).SetValue(renderer,divisor);
                    int n=(int)Math.Ceiling(2*hz/divisor);
                    var watch=new Stopwatch();
                    for(int i=-10;i<n;i++){
                        if(i==0)watch.Start();
                        renderer.Draw(380+(i+10)*divisor/hz,true);
                        if(hidden()){Console.WriteLine("SKIP hidden swap chain reports OCCLUDED");return;}
                        Check(synced(),"present did not wait on selected output");
                    }
                    double fps=n/watch.Elapsed.TotalSeconds;
                    Console.WriteLine("Present(0) + output divisor {0} on {1}, frames={2} rate={3:F3} target={4:F3}",divisor,screen.DeviceName,n,fps,hz/divisor);
                    Check(fps>hz*.75/divisor && fps<hz*1.25/divisor,"unexpected submission rate");
                }
            }
        }
    }
    [STAThread] static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try{
            // Match Host.Run before reading Screen.Bounds. Unaware processes
            // would render only 5120x1440 on a 7680x2160 panel at 150% scale.
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            int seconds=args.Length==0?2:int.Parse(args[0]);
            if(seconds<1||seconds>7200)throw new ArgumentOutOfRangeException("seconds");
            string name=args.Length>=2 && !args[1].StartsWith("--")?args[1]:null;
            bool draw=Array.IndexOf(args,"--draw")>=0;
            int targets=0;
            foreach(var d in Screen.AllScreens){
                if(name!=null && !String.Equals(name,d.DeviceName,StringComparison.OrdinalIgnoreCase))continue;
                Console.WriteLine("Monitor {0}, bounds {1}x{2}",d.DeviceName,d.Bounds.Width,d.Bounds.Height);
                using(var r=new Renderer(IntPtr.Zero,draw?d.Bounds.Width:4,draw?d.Bounds.Height:4))
                    Probe(r,d,seconds,draw);
                if(Array.IndexOf(args,"--present")>=0)PresentProbe(d);
                targets++;
            }
            Check(targets>0,"no matching display");
            Console.WriteLine("PASS output timing: {0} target(s)",targets);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
