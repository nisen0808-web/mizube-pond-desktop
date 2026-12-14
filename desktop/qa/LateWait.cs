using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
class LateWait {
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    [STAThread] static int Main(){
        using(var panel=new Panel())
        using(var r=new Renderer(panel.Handle,640,180)){
            var field=typeof(Renderer).GetField("SyncInterval",Any);
            var plan=typeof(Renderer).GetMethod("PlanWait",Any);
            var sync=typeof(Renderer).GetProperty("CompositorSynced",Any);
            var sw=Stopwatch.StartNew();
            double hz=(double)typeof(Host).GetMethod("RefreshRate",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{Screen.PrimaryScreen});
            double refresh=1/hz;
            Console.WriteLine("hz={0:F4} hardware={1}",hz,!r.Software);
            if(hz<100 || hz>140)return 2;
            for(int i=0;i<10;i++)r.Draw(7+i*refresh,true);
            foreach(int divisor in new[]{2,4}){
                field.SetValue(r,divisor);
                foreach(bool planned in new[]{false,true}){
                    double[] samples=new double[90];int ok=0;
                    for(int i=-4;i<samples.Length;i++){
                        double t=sw.Elapsed.TotalSeconds;
                        if(planned)plan.Invoke(r,new object[]{divisor*refresh,hz});
                        // Emulate CPU work lasting more than one display refresh before a present.
                        Thread.Sleep(7);
                        while(sw.Elapsed.TotalSeconds<t+refresh*1.27)Thread.SpinWait(25);
                        r.Draw(7+i*divisor*refresh,true);
                        if(i>=0){
                            samples[i]=1000*(sw.Elapsed.TotalSeconds-t);
                            if((bool)sync.GetValue(r,null))ok++;
                        }
                    }
                    Array.Sort(samples);
                    Console.WriteLine("divisor={0} planned={1} n={2} completed={3} ms p50={4:f3} p95={5:f3} max={6:f3}",
                        divisor,planned,samples.Length,ok,samples[45],samples[85],samples[89]);
                    if(ok!=90 || Math.Abs(samples[45]/(1000*refresh)-(planned?divisor:divisor+1))>.3)return 3;
                }
            }
        }
        return 0;
    }
}
