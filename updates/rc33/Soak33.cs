// Standalone diagnostic. No desktop window, shell integration or settings.
using System;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
internal static class Soak33 {
    static volatile bool stop;
    [STAThread] static int Main(string[] args){
        if(args.Length!=1 || (args[0]!="smoke" && args[0]!="8" && args[0]!="24"))return 2;
        bool smoke=args[0]=="smoke";
        int w=smoke?960:7680,h=smoke?270:2160;
        double seconds=smoke?10:3600*Int32.Parse(args[0]);
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        Console.CancelKeyPress+=delegate(object sender,ConsoleCancelEventArgs e){stop=true;e.Cancel=true;};
        Renderer.ForceSoftware=smoke;
        string name="soak33-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".csv";
        int samples=0;
        using(var p=Process.GetCurrentProcess())
        using(var r=new Renderer(IntPtr.Zero,w,h,!smoke,null,true))
        using(var writer=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){
            writer.WriteLine("elapsed_s,warp,tiled,width,height,frames,submitted_fps,submit_p95_ms,submit_max_ms,private_bytes,working_bytes,handles,threads,gpu_dedicated_bytes,gpu_shared_bytes,cpu_seconds");
            writer.AutoFlush=true;
            double start=0,deadline=0,period=smoke?1.0/20:1.0/120;
            var spans=new List<double>(8192);
            var timer=Stopwatch.StartNew();
            while(!stop && timer.Elapsed.TotalSeconds<seconds){
                double t=timer.Elapsed.TotalSeconds;
                if(t<deadline){Thread.Sleep(1);continue;}
                r.Draw(t,t,false);
                double end=timer.Elapsed.TotalSeconds;
                spans.Add(1000*(end-t));
                deadline=Math.Max(end,deadline+period);
                if(end-start<(smoke?2:60) && end+period<seconds)continue;
                if(!r.DeviceHealthy)throw new InvalidOperationException("Device removed");
                p.Refresh();
                long dedicated,shared;
                bool ok=GpuMemorySample.TryRead(p.Id,out dedicated,out shared);
                spans.Sort();
                writer.WriteLine(String.Join(",",new object[]{end,r.Software,r.Pooled,w,h,spans.Count,spans.Count/(end-start),
                    spans[(int)Math.Ceiling(spans.Count*.95)-1],spans[spans.Count-1],p.PrivateMemorySize64,p.WorkingSet64,p.HandleCount,
                    p.Threads.Count,ok?dedicated.ToString():"NA",ok?shared.ToString():"NA",p.TotalProcessorTime.TotalSeconds}));
                spans.Clear();samples++;start=end;
            }
            if(stop)return 130;
            if(samples<2)throw new Exception("Too few samples");
            Console.WriteLine("PASS RC33 offscreen duration={0:F2}s WARP={1} samples={2} log={3}",timer.Elapsed.TotalSeconds,r.Software,samples,name);
        }
        return 0;
    }
}
