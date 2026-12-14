// LateWait.exe [--native]. Exercise both wait paths on one physical screen
// using a hidden swap chain. No changes to the desktop or saved preferences.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
class LateWait {
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [STAThread] static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
        var screen=Screen.PrimaryScreen;
        var size=Array.IndexOf(args,"--native")>=0?screen.Bounds.Size:new System.Drawing.Size(640,180);
        int failures=0;
        using(var panel=new Panel{Size=size})
        using(var r=new Renderer(panel.Handle,size.Width,size.Height)){
            var field=typeof(Renderer).GetField("SyncInterval",Any);
            var plan=(Action<double,double>)Delegate.CreateDelegate(typeof(Action<double,double>),r,typeof(Renderer).GetMethod("PlanWait",Any));
            var select=(Action<string>)Delegate.CreateDelegate(typeof(Action<string>),r,typeof(Renderer).GetMethod("SetOutput",Any));
            var sw=Stopwatch.StartNew();
            double hz=(double)typeof(Host).GetMethod("RefreshRate",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{screen});
            double refresh=1/hz;
            Console.WriteLine("{0} {1}x{2} hz={3:F4} hardware={4}",screen.DeviceName,size.Width,size.Height,hz,!r.Software);
            if(hz<49 || hz>241 || r.Software)return 2;
            for(int i=0;i<10;i++)r.Draw(7+i*refresh,true);
            foreach(bool output in new[]{false,true}){
              select(output?screen.DeviceName:null);
              var sync=typeof(Renderer).GetProperty(output?"OutputSynced":"CompositorSynced",Any);
              foreach(int divisor in new[]{2,4}){
                field.SetValue(r,divisor);
                foreach(bool planned in new[]{false,true}){
                    double[] samples=new double[90];int ok=0;
                    for(int i=-4;i<samples.Length;i++){
                        double t=sw.Elapsed.TotalSeconds;
                        if(planned)plan(divisor*refresh,hz);
                        // Busy-wait for this synthetic load only. Sleep(7) can
                        // overshoot by a whole refresh on coarse Windows timers.
                        while(sw.Elapsed.TotalSeconds<t+refresh*1.27)Thread.SpinWait(25);
                        r.Draw(7+i*divisor*refresh,true);
                        if(i>=0){
                            samples[i]=1000*(sw.Elapsed.TotalSeconds-t);
                            if((bool)sync.GetValue(r,null))ok++;
                        }
                    }
                    Array.Sort(samples);
                    bool pass=ok==samples.Length && Math.Abs(samples[45]/(1000*refresh)-(planned?divisor:divisor+1))<=.3;
                    Console.WriteLine("{0} {1} divisor={2} planned={3} n={4} completed={5} ms p50={6:f3} p95={7:f3} max={8:f3}",
                        pass?"PASS":"FAIL",output?"DXGI":"DWM",divisor,planned,samples.Length,ok,samples[45],samples[85],samples[89]);
                    if(!pass)failures++;
                }
              }
            }
        }
        return failures==0?0:3;
    }
}
