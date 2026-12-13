using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
class Benchmark
{
    const BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static void Report(string name, double[] samples, double tol) {
        double sum=0;int skipped=0; foreach(var x in samples){sum+=x;if(x>tol)skipped++;} Array.Sort(samples);
        Console.WriteLine("{0} n={1} fps={2:F2} min={3:F2} median={4:F2} p95={5:F2} max={6:F2} >{7:F0}ms={8}",name,samples.Length,samples.Length*1000/sum,samples[0],samples[samples.Length/2],samples[(int)(samples.Length*.95)],samples[samples.Length-1],tol,skipped);
    }
    [STAThread] static void Main(string[] args) {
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
        foreach(double start in new double[]{384.5}) { int cap=120; runner.GetMethod("SeekScene",any).Invoke(run,new object[]{start,false});
          runner.GetField("cap",any).SetValue(run,cap);
          runner.GetField("dirty",any).SetValue(run,true);
          double stamp=0;int i=-8;int wait=0;
          while(i<n){
            step.Invoke(run,null); Application.DoEvents();
            double target=(double)next.GetValue(run);
            if(target==stamp){wait++; continue;}
            double now=sw.Elapsed.TotalMilliseconds;
            if(i>=0)samples[i]=now-last;
            last=now; stamp=target; ++i;
          }
          Console.WriteLine("hz={0} waits={1}",runner.GetField("hz",any).GetValue(run),wait);
          for (int j=0;j<4;j++){
              var group = new double[600]; Array.Copy(samples,j*600,group,0,600);
              Report("window "+(start+5*j)+"s",group,12);
          }
          Report("D3D11 hidden t="+start+" cap="+cap,samples,12);
        }
      }
    }
}
