using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

class PerformanceTest {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    static string[] Row(PerformanceLog log,string path,int expected){
        var sw=Stopwatch.StartNew();
        while(!log.Failed && sw.ElapsedMilliseconds<10000){
            if(!PerformanceLog.Writing && File.Exists(path)){
                try{
                    var rows=File.ReadAllLines(path);
                    if(rows.Length==expected){
                        var row=rows[expected-1].Split(',');
                        if(row.Length==22 && row[21]!=""){
                            // The writer released its handle before we opened the file.
                            Check(rows[0].Split(',').Length==row.Length,"header columns");
                            return row;
                        }
                    }
                }catch(IOException){}
            }
            Thread.Sleep(20);
        }
        throw new Exception("missing diagnostic row");
    }
    static void Guard(){
        var guard=new LoadGuard();
        double t=1.0;
        for(int i=1;i<1500;i++){
            t+=i==90?.4:1.0/120;
            guard.Submitted(t,1.0/120);
        }
        Check(guard.Limit(t)==0,"no slowdown for one hitch");
        t+=3600;
        for(int i=0;i<132;i++)guard.Submitted(t+=1.0/60,1.0/120);
        Check(guard.Limit(t)==60,"persistent misses");
        for(int i=0;i<70;i++)guard.Submitted(t+=1.0/30,1.0/60);
        Check(guard.Limit(t)==30 && guard.Limit(t+21)==0,"escalation and cooldown");
        guard.Reset();
        for(int i=0;i<300;i++){
            guard.Submitted(t+=.05,1.0/120);
            if(i%20==0)guard.Reset();
        }
        Check(guard.Limit(t)==0,"pause resets partial windows");
        guard.Reset();
        for(int i=0;i<200;i++)guard.Submitted(t+=.012,1.0/120);
        Check(guard.Limit(t)==60,"sustained low throughput below the slow-frame threshold");
        guard.Reset();
        for(int i=0;i<240;i++)guard.Submitted(t+=.010,1.0/120);
        Check(guard.Limit(t)==0,"moderate slowdown stays above 75 percent throughput");
        guard.Reset();
        for(int i=0;i<200;i++)guard.Submitted(t+=i==90?.9:1.0/120,1.0/120);
        Check(guard.Limit(t)==0,"one long stall does not dominate throughput");
        guard.Reset();
        // With one second per interval the first two intervals fill the
        // window too soon. Wait for the third instead of discarding them.
        for(int i=1;i<=3;i++)guard.Submitted(i,1.0/120);
        Check(guard.Limit(3)==0,"wait for enough observations");
        guard.Submitted(4,1.0/120);
        Check(guard.Limit(4)==60,"very slow, sparse submissions");
        guard.Reset();
        t=1;
        guard.Submitted(t,1.0/120);
        for(int i=1;i<=120;i++)guard.Submitted(t+=i%40==0?.36:1.0/120,1.0/120);
        Check(guard.Limit(t)==60,"repeated long stalls retain their full cost");
    }
    static void SoftwarePacing(){
        double planned=1+1.0/6;
        Check(LoadGuard.SoftwareDeadline(planned,1,1.02)==planned,"fast WARP preserves deadline");
        Check(Math.Abs(LoadGuard.SoftwareDeadline(planned,1,1.22)-1.33)<1e-9,"overdue WARP yields CPU");
        Check(LoadGuard.SoftwareDeadline(planned,1,2)==2.25,"WARP rest bounded to 250 ms");
        Check(LoadGuard.SoftwareDeadline(planned,1,1)==planned,"zero duration keeps schedule");
    }
    static int Main(){
        try{Run();return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Run(){
        Guard();
        SoftwarePacing();
        Thread.CurrentThread.CurrentCulture=new CultureInfo("de-DE");
        string dir=Path.Combine(Path.GetTempPath(),"MizubeSampler-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(dir,"performance.csv"),prev=Path.ChangeExtension(path,"previous.csv");
        try{
            long a,b;
            Check(!GpuMemorySample.TryRead(-1,out a,out b) && !GpuMemorySample.TryRead(int.MaxValue,out a,out b),"invalid or absent PID");
            var log=new PerformanceLog(path,0);
            log.Poll(0,"visible","hardware",7680,2160,120);
            for(int i=1;i<=3600;i++)log.Frame(i/120.0);
            log.Poll(29.99,"visible","hardware",7680,2160,120);
            Check(!File.Exists(path),"no per-frame writes");
            log.Poll(30,"visible","hardware",7680,2160,120);
            var row=Row(log,path,2);
            Check(row[3]=="visible" && row[8]=="120" && row[9]=="8.5" && row[11]=="NA","fps percentile and initial CPU");
            Check(row[18]!="NA" && row[19]!="NA","system memory");
            log.Break();log.Poll(31,"covered","hardware",7680,2160,0);
            log.Poll(60,"covered","hardware",7680,2160,0);
            row=Row(log,path,3);
            Check(row[3]=="mixed" && row[8]=="0" && row[9]=="NA","hidden intervals");
            log.Frame(120);log.Poll(120,"visible","hardware",7680,2160,120);
            row=Row(log,path,4);
            Check(row[3]=="gap" && row[8]=="NA" && row[11]=="NA","sleep gap");
            log.Poll(135,"visible","hardware",7680,2160,60);
            log.Poll(150,"visible","hardware",7680,2160,120);
            Check(Row(log,path,5)[3]=="mixed","cap-only transition");
            log.Poll(165,"visible","hardware-efficient",3840,2160,120);
            log.Poll(180,"visible","hardware-efficient",3840,2160,120);
            Check(Row(log,path,6)[3]=="mixed","mode and size transition");
            for(int i=0;i<2;i++){
                File.WriteAllText(path,new string('x',512*1024));
                log.Poll(210+30*i,"visible","hardware",7680,2160,120);
                Row(log,path,2);
                Check(new FileInfo(prev).Length==512*1024 && new FileInfo(path).Length<1024,"bounded rotation");
            }
            string summary=Path.ChangeExtension(path,"24h.json");
            Check(File.Exists(summary) && File.ReadAllText(summary).Contains("\"periodEnded\":false"),"first checkpoint");
            log.Poll(86401,"visible","hardware",7680,2160,120);
            Row(log,path,3);
            Check(log.Done66 && File.ReadAllText(summary).Contains("\"periodEnded\":true") &&
                File.ReadAllText(summary).Contains("\"continuousVisibleCoverage\":false"),"elapsed vs continuous");
            log.Poll(86432,"visible","hardware",7680,2160,120);
            Check(!PerformanceLog.Writing && File.ReadAllLines(path).Length==3,"automatic stop");
            var nextSession=new PerformanceLog(path,0);
            nextSession.Poll(0,"visible","hardware",7680,2160,120);
            for(int i=1;i<=30;i++){
                nextSession.Frame(i-.1);
                nextSession.Poll(i,"visible","hardware",7680,2160,120);
            }
            Row(nextSession,path,4);
            Check(File.ReadAllText(Path.ChangeExtension(path,"24h.previous.json")).Contains("\"periodEnded\":true") &&
                File.ReadAllText(summary).Contains("\"observedFrames\":30,"),"keep previous session");
            string diagnostic=File.ReadAllText(summary);
            Check(diagnostic.Contains("\"visibleFrameGaps500ms\":29,") &&
                  diagnostic.Contains("\"longestVisibleGapOverThresholdMs\":1000,") &&
                  diagnostic.Contains("\"lastGap500msAtSeconds\":29.9,") &&
                  diagnostic.Contains("\"visibleNoFrameRuns2s\":0,") &&
                  diagnostic.Contains("\"privateGrowthRuns128MiB\":null,"),"worker writes bounded timing indicators");
            var interrupted=new PerformanceLog(path,0);
            interrupted.Poll(0,"visible","hardware",7680,2160,120);
            for(int i=1;i<=30;i++){
                if(i<=2 || i>=6)interrupted.Frame(i-.1);
                if(i==2)interrupted.Break();
                if(i>6)interrupted.Break();
                interrupted.Poll(i,"visible","hardware",7680,2160,120);
            }
            Row(interrupted,path,5);
            diagnostic=File.ReadAllText(summary);
            Check(diagnostic.Contains("\"visibleFrameGaps500ms\":0,") &&
                  diagnostic.Contains("\"visibleNoFrameRuns2s\":1,") &&
                  diagnostic.Contains("\"longestVisibleNoFrameSeconds\":3,"),"ignore stale inter-frame delays after explicit breaks");
            Console.WriteLine("PASS RC67 async writer records visible frame intervals and no-frame runs separately");
            Console.WriteLine("PASS RC66 opt-in worker checkpoint, discontinuous day, automatic stop and previous report");
            Console.WriteLine("PASS performance log: timing, memory, unavailable PID, sleep, rotation, invariant CSV");
        }finally{
            if(File.Exists(path))File.Delete(path);
            if(File.Exists(prev))File.Delete(prev);
            File.Delete(Path.ChangeExtension(path,"24h.json"));
            File.Delete(Path.ChangeExtension(path,"24h.previous.json"));
            File.Delete(Path.ChangeExtension(path,"24h.json.tmp"));
            if(Directory.Exists(dir))Directory.Delete(dir);
        }
    }
}
