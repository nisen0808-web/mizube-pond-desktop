using System;
using System.IO;

public sealed unsafe partial class Renderer {
    static void TestAnomalies67(){
        const long MiB=1048576;
        var log=new Soak66(400);
        log.Observe(400,"visible",0);
        log.LongFrame67(400.2,499);
        log.LongFrame67(400.75,750);
        log.Observe(401,"visible",20);
        for(int i=2;i<=5;i++)log.Observe(400+i,"visible",20);
        log.LongFrame67(405.5,500);
        log.Interrupt67();log.Observe(406,"visible",21);
        log.LongFrame67(406.8,800);
        log.Observe(407,"window",22);
        log.Observe(408,"sleep",22);
        log.Observe(459,"visible",23);
        log.Observe(460,"visible",24);
        log.LongFrame67(460.9,900);
        log.ResetCadence67();log.Observe(461,"visible",25);
        log.Observe(462,"visible",26,1);
        log.Observe(463,"visible",26,1);
        log.Observe(464,"visible",26,1);
        log.Observe(465,"visible",26,1);
        var c=log.Capture();
        Require37(c.slowFrames==1 && c.slowestMs==750 && c.lastSlow==.75 &&
            c.freezes==1 && c.longestFreeze==4 && c.lastFreeze==1 && c.gaps==1,
            "continuous, eligible intervals only; no pause, rate, gap or sleep false positives");

        var growth=new Soak66(0);
        growth.Observe(0,"visible",0);
        Soak66.Sample point=new Soak66.Sample();
        for(int i=1;i<=16;i++){
            for(int j=1;j<=30;j++)growth.Observe((i-1)*30+j,"visible",j);
            point=growth.Capture();
            bool elevated=i==6 || (i>=9 && i<=13);
            long bytes=(elevated?640L:512L)*MiB;
            int handles=elevated?328:200;
            growth.Record(point,bytes,handles,i==2?100*MiB:-1,50*MiB,
                          i==1?long.MaxValue:i==3?-1:16*MiB,32*MiB);
            if(i==10)Require37(growth.Report(point).Contains("\"privateGrowthRuns128MiB\":null"),
                "baseline and duration required");
        }
        string report=growth.Report(point);
        Require37(report.Contains("\"privateGrowthRuns128MiB\":1,") &&
            report.Contains("\"handleGrowthRuns128\":1,") &&
            report.Contains("\"lastPrivateGrowthSeconds\":330,") &&
            report.Contains("\"lastHandleGrowthSeconds\":330") &&
            report.Contains("\"gpuAvailableSamples\":1,") &&
            report.Contains("\"gpuCombinedPeakMiB\":150,") &&
            report.Contains("\"dxgiFallbackSamples\":13,") &&
            report.Contains("\"dxgiCombinedPeakMiB\":48,"),"sustained growth and disjoint GPU sources");

        foreach(string variant in new[]{"sleep","missing","break","spike","invalid"}){
            var clean=new Soak66(0);
            clean.Observe(0,"visible",0);
            for(int i=1;i<=28;i++){
                for(int j=1;j<=30;j++){
                    if(variant=="break" && i==12 && j==4)clean.Interrupt67();
                    string status=variant=="sleep" && i==12 && j==4?"sleep":"visible";
                    clean.Observe((i-1)*30+j,status,j);
                }
                point=clean.Capture();
                if(variant=="missing" && i==12)continue;
                bool high=variant=="spike"?i==12 || i==13:i>=12;
                long bytes=variant=="invalid" && i==12?-1:(high?700:500)*MiB;
                clean.Record(point,bytes,high?500:200,-1,-1);
            }
            report=clean.Report(point);
            Require37(report.Contains("\"privateGrowthRuns128MiB\":0,") &&
                report.Contains("\"handleGrowthRuns128\":0,") &&
                report.Contains("\"dxgiCombinedPeakMiB\":null,"),"ignore discontinuous growth "+variant);
        }
        Console.WriteLine("PASS RC67 frame stalls, sustained growth and separate DXGI fallback, excluded transitions and gaps");
    }

    static void TestVideo68(){
        const long MiB=1048576;
        foreach(string mode in new[]{"dedicated","local","source","adapter","during","missing","break","spike","shared","pause"}){
            var log=new Soak66(0);
            log.Observe(0,"visible",0);
            var device=new object();
            Soak66.Sample snapshot=new Soak66.Sample();
            for(int i=1;i<=24;i++){
                for(int t=1;t<=30;t++){
                    if(i==12 && t==1 && mode=="break")log.Interrupt67();
                    log.Observe((i-1)*30+t,(mode=="pause" && i==12)?"window":"visible",t);
                }
                snapshot=log.Capture();
                if(mode=="adapter" && i==12)device=new object();
                bool dxgi=mode=="local" || (mode=="source" && i>=12);
                long extra=(i>=12 && (mode!="spike" || i<=13))?128L*MiB:0;
                long bytes=512L*MiB+(mode=="shared"?0:extra);
                long nonLocal=mode=="shared"?extra:0;
                bool gap=mode=="missing" && i==12;
                log.Record(snapshot,MiB,8,dxgi||gap?-1:bytes,nonLocal,dxgi?bytes:-1,nonLocal,device,
                           mode!="during" || i!=12);
                if(i==10)Require37(log.Report(snapshot).Contains("\"videoGrowthRuns128MiB\":null"),"no short baseline");
            }
            var report=log.Report(snapshot);
            bool positive=mode=="dedicated" || mode=="local";
            Require37(report.Contains("\"videoGrowthRuns128MiB\":"+(positive?"1,":"0,")) &&
                report.Contains("\"lastVideoGrowthSeconds\":"+(positive?"420,":"null,")),mode+" video growth");
        }
        Console.WriteLine("PASS RC68 sustained dedicated/local growth, 10 histories, no source, adapter or transition mixing");
    }
    internal static void TestSoak66(){
        TestAnomalies67();
        TestVideo68();
        const long MiB=1048576;
        var monitor=new Soak66(90);
        monitor.Observe(90,"visible",0);
        Soak66.Sample point=new Soak66.Sample();
        for(int i=1;i<=86400;i++){
            monitor.Observe(90+i,"visible",((i-1)%30+1)*120);
            if(i%30!=0)continue;
            point=monitor.Capture();
            monitor.Record(point,(512+i/3600)*MiB,240,i%60==0?512*MiB:-1,64*MiB);
        }
        string final=monitor.Report(point);
        Require37(point.Ended && point.visible==86400 && point.frames==10368000 &&
            point.unknown==0 && point.gaps==0 && final.Contains("\"resourceSamples\":2880,") &&
            final.Contains("\"processCoverageWithin45s\":true,") &&
            final.Contains("\"gpuEveryProcessSample\":false,") &&
            final.Contains("\"continuousVisibleCoverage\":true,") &&
            final.Contains("\"visiblePrivateFirstMiB\":512,") &&
            final.Contains("\"visiblePrivateLastMiB\":536,") &&
            final.Contains("\"gpuAvailableSamples\":1440,") &&
            final.Contains("\"gpuCombinedPeakMiB\":576"),"24h synthetic sample accounting");
        monitor.Observe(90000,"window",0);
        point=monitor.Capture();
        monitor.Record(point,1,2,3,4);
        Require37(final==monitor.Report(point),"summary must freeze after the first day");
        // Poll slightly after 24h. Only submissions before the deadline count.
        var drift=new Soak66(0);
        drift.Observe(0,"visible",0);
        for(int i=1;i<86400;i++)drift.Observe(i,"visible",i);
        drift.Observe(86400.2,"visible",86400);
        var end=drift.Capture();
        Require37(end.Ended && end.visible==86400 && end.frames==86400 &&
            end.outside && end.unknown==0,"partial interval at end of day");
        foreach(string state in new[]{"sliver","throttled"}){
            var limited=new Soak66(0);
            for(int i=0;i<=86400;i++)limited.Observe(i,state,i*30);
            var segment=limited.Capture();
            limited.Record(segment,MiB,10,-1,-1);
            Require37(segment.Ended && segment.visible==0 && !segment.stableVisible &&
                (state=="sliver"?segment.sliver:segment.throttled)==86400 &&
                segment.frames==86400*30 && limited.Report(segment).Contains("\"continuousVisibleCoverage\":false,") &&
                limited.Report(segment).Contains("\"visibleResourceSamples\":0,"),"separate limited day "+state);
        }
        var switched=new Soak66(0);
        for(int i=0;i<=86400;i++)switched.Observe(i,i<300?"visible":i<600?"sliver":i<900?"throttled":"visible",i*60);
        var mix=switched.Capture();
        Require37(mix.unknown==3 && mix.visible==85799 && mix.sliver==299 && mix.throttled==299 &&
            mix.frames==86397*60 && switched.Report(mix).Contains("\"continuousVisibleCoverage\":false,"),
            "transitions cannot count as continuous ordinary visible time");
        Console.WriteLine("PASS RC66 separate 24h sliver, throttled and mixed samples, no ordinary continuous claim");
        var paused=new Soak66(0);
        for(int i=0;i<=86400;i++)paused.Observe(i,"window",0);
        var p=paused.Capture();
        Require37(p.Ended && p.paused==86400 && p.visible==0 && p.frames==0 &&
            paused.Report(p).Contains("\"continuousVisibleCoverage\":false,") &&
            paused.Report(p).Contains("\"processCoverageWithin45s\":false,") &&
            paused.Report(p).Contains("\"gpuCombinedPeakMiB\":null"),"paused duration cannot imply playback");
        var gap=new Soak66(0);
        gap.Observe(0,"visible",0);gap.Observe(1,"visible",0);
        gap.Observe(2,"saver",0);gap.Observe(4,"saver",0);
        gap.Observe(5,"sleep",0);gap.Observe(10,"sleep",0);
        gap.Observe(11,"loading",0);gap.Observe(12,"loading",0);
        gap.Observe(13,"visible",0);gap.Observe(14,"visible",120);
        gap.Observe(9,"visible",1);
        gap.Observe(90000,"visible",99999);
        p=gap.Capture();
        gap.Record(p,1000,40,1000,1000);
        Require37(p.Ended && p.visible==1 && p.saver==2 && p.sleep==5 && p.noFrame==1 &&
            p.loading==1 && p.gaps==1 && p.frames==120 && p.unknown==86390 &&
            p.longestGap==86386 && gap.Report(p).Contains("\"resourceSamples\":0,"),
            "suspended clock and missing work must not masquerade as coverage");
        string dir=Path.Combine(Path.GetTempPath(),"MizubeSoak-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string csv=Path.Combine(dir,"performance.csv"),summary=Path.ChangeExtension(csv,"24h.json");
        try{
            var writer=new Soak66(0);
            writer.Observe(0,"covered",0);writer.Observe(30,"covered",0);
            writer.Save(csv,writer.Capture());
            string first=File.ReadAllText(summary);
            writer.Observe(75,"paused",0);writer.Save(csv,writer.Capture());
            Require37(first==File.ReadAllText(summary),"no early rewrite");
            writer.Observe(335,"paused",0);writer.Save(csv,writer.Capture());
            Require37(first!=File.ReadAllText(summary),"atomic checkpoint");
            monitor.Save(csv,point);
            Require37(File.ReadAllText(summary)==final && new FileInfo(summary).Length<2048 &&
                !File.Exists(summary+".tmp"),"bounded final checkpoint");
        }finally{
            File.Delete(summary);File.Delete(summary+".tmp");File.Delete(Path.ChangeExtension(csv,"24h.previous.json"));Directory.Delete(dir);
        }
        Console.WriteLine("PASS RC66 simulated 24h 120Hz, 2880 process and 1440 available GPU samples, paused day, saver, suspend gaps and bounded summary");
    }
}
