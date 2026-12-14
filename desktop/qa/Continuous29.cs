using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
class Benchmark
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    const BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static void Report(string name, double[] samples, double tol) {
        double sum=0;int skipped=0; foreach(var x in samples){sum+=x;if(x>tol)skipped++;} Array.Sort(samples);
        Console.WriteLine("{0} n={1} fps={2:F2} min={3:F2} median={4:F2} p95={5:F2} max={6:F2} >{7:F1}ms={8}",name,samples.Length,samples.Length*1000/sum,samples[0],samples[samples.Length/2],samples[(int)(samples.Length*.95)],samples[samples.Length-1],tol,skipped);
    }
    [STAThread] static void Main(string[] args) {
      try{ SetThreadDpiAwarenessContext(new IntPtr(-4)); }catch(EntryPointNotFoundException){}
      int n=2400;
      Application.EnableVisualStyles();
      var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
      var player=typeof(Host).GetNestedType("Player",BindingFlags.NonPublic);
      using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{true,null,null},null))
      using(var win=(Form)Activator.CreateInstance(player,any,null,new object[]{run},null)){
        win.ShowInTaskbar=false;win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-24500,-24500);
        win.PerformLayout();
        var panel=(Panel)player.GetField("surface",any).GetValue(win);
        panel.Dock=DockStyle.None;panel.Size=new Size(7680,2160);
        runner.GetField("win",any).SetValue(run,win);
        runner.GetMethod("Load",any).Invoke(run,new object[]{panel.Handle,panel.Width,panel.Height});
        var r=(Renderer)runner.GetField("renderer",any).GetValue(run);
        Console.WriteLine("panel={0} hidden={1} software={2}",panel.Size,!win.Visible,r.Software);
        var sw=Stopwatch.StartNew(); var samples=new double[n]; double last=0;
        for(int i=-5;i<Math.Min(n,40);++i){
            r.Draw(19+i/60.0,true);
            double now=sw.Elapsed.TotalMilliseconds;
            if(i>=0)samples[i]=now-last;
            last=now;
        }
        
        var step=runner.GetMethod("Step",any);var next=runner.GetField("next",any);
        bool trains=Array.IndexOf(args,"--trains")>=0;
        var synced=typeof(Renderer).GetProperty("CompositorSynced",any);
        var occluded=typeof(Renderer).GetProperty("Occluded",any);
        var elapsed=typeof(Renderer).GetProperty("CompositorWait",any);
        var scheduled=runner.GetField("scheduledPeriod",any);
        double[] starts=trains?new double[]{-.25,74.75,149.75,224.75}:new double[]{384.5};
        foreach(double start in starts) {
          int cap=Array.IndexOf(args,"--half")>=0?60:120; runner.GetMethod("SeekScene",any).Invoke(run,new object[]{start,false});
          int success=0,hidden=0,plausible=0,aligned=0,resets=0;
          runner.GetField("cap",any).SetValue(run,cap);
          runner.GetField("dirty",any).SetValue(run,true);
          double stamp=0;int i=-8;int wait=0;
          while(i<n){
            step.Invoke(run,null); Application.DoEvents();
            double target=(double)next.GetValue(run);
            if(target==stamp){wait++; continue;}
            double now=sw.Elapsed.TotalMilliseconds;
            if(i>=0)samples[i]=now-last;
            if(i>=0){
                if((bool)occluded.GetValue(r,null))hidden++;
                if((bool)synced.GetValue(r,null))success++;
                double dt=(double)scheduled.GetValue(run);
                double duration=(double)elapsed.GetValue(r,null);
                if(duration>=.03*dt && duration<=1.40*dt)plausible++;
                double change=Math.Abs(target-stamp-dt);
                if(change>.001001*dt)resets++;
                else if(change>1e-10)aligned++;
            }
            last=now; stamp=target; ++i;
          }
          Console.WriteLine("hz={0} waits={1}",runner.GetField("hz",any).GetValue(run),wait);
          Console.WriteLine("completed DwmFlush={0} plausible={1} adjusted={2} resets={3} occluded={4}",success,plausible,aligned,resets,hidden);
          for (int j=0;j<4;j++){
              var group = new double[600]; Array.Copy(samples,j*600,group,0,600);
              Report("window "+(start+j*600.0/cap)+"s",group,1500.0/cap);
          }
          Report("D3D11 hidden t="+start+" cap="+cap,samples,1500.0/cap);
        }
      }
    }
}
