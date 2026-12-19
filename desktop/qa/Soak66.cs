using System;
using System.IO;

public sealed unsafe partial class Renderer {
    internal static void TestSoak66(){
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
