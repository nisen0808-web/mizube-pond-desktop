using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Run the real Step loop in a hidden test window. Do not install the wallpaper,
// create a tray icon or change settings. Sampling storage is independent of duration.
class Soak {
    const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p,int kind);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [STAThread] static int Main(string[] args){
        try{return Run(args);}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static int Run(string[] args){
        // Use invariant decimal separators in the CSV.
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        int seconds=args.Length>0?int.Parse(args[0]):180;
        int cap=args.Length>1?int.Parse(args[1]):120;
        if(seconds<10 || seconds>86400 || (cap!=30 && cap!=60 && cap!=120))return 2;
        try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
        Application.EnableVisualStyles();
        Type runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        Type player=typeof(Host).GetNestedType("Player",BindingFlags.NonPublic);
        using(var p=Process.GetCurrentProcess())
        using(var run=(IDisposable)Activator.CreateInstance(runner,Any,null,new object[]{true,null,null},null))
        using(var win=(Form)Activator.CreateInstance(player,Any,null,new object[]{run},null)){
            win.ShowInTaskbar=false;win.StartPosition=FormStartPosition.Manual;
            win.Location=new Point(-24500,-24500);win.PerformLayout();
            var panel=(Panel)player.GetField("surface",Any).GetValue(win);
            panel.Dock=DockStyle.None;panel.Size=new Size(7680,2160);
            runner.GetField("win",Any).SetValue(run,win);
            runner.GetMethod("Load",Any).Invoke(run,new object[]{panel.Handle,panel.Width,panel.Height});
            var r=(Renderer)runner.GetField("renderer",Any).GetValue(run);
            Console.WriteLine("pid={0} size={1} hidden={2} software={3} cap={4}",p.Id,panel.Size,!win.Visible,r.Software,cap);
            if(r.Software || panel.Width!=7680 || panel.Height!=2160)return 3;
            var step=(Action)Delegate.CreateDelegate(typeof(Action),run,runner.GetMethod("Step",Any));
            var next=runner.GetField("next",Any);
            var hidden=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),r,
                typeof(Renderer).GetProperty("Occluded",Any).GetGetMethod(true));
            int occluded=0;
            var near=runner.GetField("mostlyCovered",Any);
            var priority=typeof(Renderer).GetProperty("BackgroundGpu",Any);
            if(priority!=null)Console.WriteLine("background gpu hint accepted={0}",priority.GetValue(r,null));
            bool gap=Array.IndexOf(args,"--gap")>=0;
            if(gap && near==null)return 4;
            runner.GetMethod("SeekScene",Any).Invoke(run,new object[]{0.0,false});
            runner.GetField("cap",Any).SetValue(run,cap);
            // Optional synthetic near-coverage isolates the scheduler's cap.
            if(gap){
                runner.GetField("poll",Any).SetValue(run,Double.MaxValue);
                runner.GetField("refresh",Any).SetValue(run,120.0);
                near.SetValue(run,true);
            }
            var sw=Stopwatch.StartNew();
            var times=new double[4096];int n=0,frames=0;
            double last=0,target=0,start=0,cpu=p.TotalProcessorTime.TotalSeconds;
            Console.WriteLine("seconds,frames,fps,p95ms,maxms,cpuPct,privateMiB,workingMiB,peakWorkingMiB,managedMiB,handles,threads,gdi,user");
            while(true){
                step();Application.DoEvents();
                double t=(double)next.GetValue(run),now=sw.Elapsed.TotalSeconds;
                if(t!=target){
                    if(last>0 && n<times.Length)times[n++]=(now-last)*1000;
                    last=now;target=t;frames++;if(hidden())occluded++;
                }
                if(now-start<10 && now<seconds)continue;
                if(n==0)return 5;
                Array.Sort(times,0,n);p.Refresh();
                double current=p.TotalProcessorTime.TotalSeconds;
                Console.WriteLine("{0:F2},{1},{2:F2},{3:F2},{4:F2},{5:F2},{6:F1},{7:F1},{8:F1},{9:F1},{10},{11},{12},{13}",
                    now,frames,frames/(now-start),times[(n*95-1)/100],times[n-1],
                    (current-cpu)*100/((now-start)*Environment.ProcessorCount),
                    p.PrivateMemorySize64/1048576.0,p.WorkingSet64/1048576.0,p.PeakWorkingSet64/1048576.0,
                    GC.GetTotalMemory(false)/1048576.0,p.HandleCount,p.Threads.Count,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1));
                if(occluded>0)Console.Error.WriteLine("OCCLUDED {0}/{1}: draw attempts only, not displayed frames.",occluded,frames);
                occluded=0;
                if(now>=seconds || seconds-now<.25)break;
                cpu=current;start=now;n=frames=0;
            }
        }
        return 0;
    }
}
