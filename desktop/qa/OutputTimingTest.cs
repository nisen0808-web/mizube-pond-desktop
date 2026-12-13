// Build with /platform:x64 /r:Mizube.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll.
// OutputTimingTest.exe [seconds per screen] [\\.\DISPLAY2] [--draw]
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
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}

    // Substitute a delayed driver return on a private QA instance. A late
    // completion must never signal the next output or block a mode change.
    static int Stall(IntPtr unused){System.Threading.Thread.Sleep(800);return 0;}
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
            var clock=type.GetField("outputClock",Instance).GetValue(r);
            var callback=clock.GetType().GetField("blank",Instance);
            callback.SetValue(clock,Delegate.CreateDelegate(callback.FieldType,
                typeof(OutputTimingTest).GetMethod("Stall",BindingFlags.NonPublic|BindingFlags.Static)));
            var hung=Stopwatch.StartNew();
            Check(wait(1) && !synced(),"driver timeout");
            Check(wait(1) && !synced(),"pending wait fallback");
            select(null);
            Check(!wait(1) && !synced() && hung.ElapsedMilliseconds<600,"release blocked on driver");
            Console.WriteLine("PASS simulated stall, fallback and deselect in {0} ms",hung.ElapsedMilliseconds);
        }finally{release();}
        Check(!wait(1) && !synced(),"post-release");
    }
    [STAThread] static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try{
            int seconds=args.Length==0?2:int.Parse(args[0]);
            if(seconds<1||seconds>7200)throw new ArgumentOutOfRangeException("seconds");
            string name=args.Length>=2 && args[1]!="--draw"?args[1]:null;
            bool draw=Array.IndexOf(args,"--draw")>=0;
            int targets=0;
            foreach(var d in Screen.AllScreens){
                if(name!=null && !String.Equals(name,d.DeviceName,StringComparison.OrdinalIgnoreCase))continue;
                using(var r=new Renderer(IntPtr.Zero,draw?d.Bounds.Width:4,draw?d.Bounds.Height:4))
                    Probe(r,d,seconds,draw);
                targets++;
            }
            Check(targets>0,"no matching display");
            Console.WriteLine("PASS output timing: {0} target(s)",targets);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
