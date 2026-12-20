using System;
using System.Threading;
using System.Diagnostics;
using System.IO;
class Day {
    static void Check(bool ok,string mes){if(!ok)throw new Exception(mes);}
    static int Main(){
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"performance.csv");
        var worker=new PerformanceLog(file,0);
        worker.Poll(0,"visible","hardware",7680,2160,120);
        var timer=Stopwatch.StartNew();
        for(int second=1;second<=86400;second++){
            double hz=((second-1)/60)%2==0?120:60;
            int begin=second==1001?95:0;
            if(second!=2000 && second!=2001 && second!=2002)
                for(int i=begin;i<(int)hz;i++)worker.Frame(second-1+(i+.3)/hz);
            worker.Poll(second,"visible","hardware",7680,2160,hz);
            if(second%30==0)while(PerformanceLog.Writing){
                if(timer.Elapsed.TotalSeconds>150)throw new Exception("timeout");
                Thread.Sleep(1);
            }
            Check(!worker.Failed,"writer");
        }
        string report=File.ReadAllText(Path.ChangeExtension(file,"24h.json"));
        Check(worker.Done66,"not finished");
        Check(report.Contains("\"periodEnded\":true"),"elapsed");
        Check(report.Contains("\"continuousVisibleCoverage\":false"),"missed discontinuity");
        Check(report.Contains("\"visibleNoFrameRuns2s\":1,"),"freeze");
        Check(report.Contains("\"visibleFrameGaps500ms\":1,"),"slow");
        Check(report.Contains("\"resourceSamples\":2880,"),"lost samples");
        Check(report.Contains("\"privateGrowthRuns128MiB\":0,"),"adaptive cadence reset resource windows");
        Check(new FileInfo(file).Length<=524288,"oversize CSV");
        string prior=Path.ChangeExtension(file,"previous.csv");
        if(File.Exists(prior))Check(new FileInfo(prior).Length<=524288,"oversize previous CSV");
        Console.WriteLine("PASS 24h synthetic time, 2880 real asynchronous writes, alternating 60/120 Hz, slow frame and freeze registration. Writer runtime {0}ms",timer.ElapsedMilliseconds);
        Console.WriteLine(report);
        Console.WriteLine("Current CSV: {0}, previous CSV: {1}",new FileInfo(file).Length,File.Exists(prior)?new FileInfo(prior).Length:0L);
        File.Delete(file);
        if(File.Exists(prior))File.Delete(prior);
        File.Delete(Path.ChangeExtension(file,"24h.json"));
        Directory.Delete(dir);
        return 0;
    }
}
