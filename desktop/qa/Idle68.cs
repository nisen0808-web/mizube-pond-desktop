using System;
using System.Diagnostics;
using System.Threading;

// Compile with src/Runtime49.cs, src/Idle65.cs and src/Soak66.cs. No real desktop lease.
internal static class Idle68 {
    static void Check(bool ok,string reason){
        if(!ok)throw new Exception(reason);
    }
    static void Timing(){
        var idle=new CoveredPoll68();
        double d=.8,w=.8,p=.8;
        idle.Update(0,false,true,true,ref d,ref w,ref p);
        Check(!idle.Active && d==.8 && w==.8 && p==.8,"normal watchdog");
        d=w=1.6;p=1.2;
        idle.Update(.8,true,true,false,ref d,ref w,ref p);
        Check(!idle.Active && d==p && w==p && p==1.2,"align without skipping power");
        idle.Update(1.2,true,true,true,ref d,ref w,ref p);
        Check(idle.Active && d==3.2 && d==p && d==w,"coalesced wake");
        idle.Update(3.19,true,false,false,ref d,ref w,ref p);
        Check(d==3.2 && d==p && d==w,"no sliding delay on early wake");
        using(var events=new WindowEvents43()){
            events.Invalidate();
            Check(events.Next(w)<=1.4 && events.Take(1.4),"window preemption");
            events.Invalidate();
            Check(events.Next(w)<1.433 && events.Next(w)>1.431,"burst limit");
        }
        w=1.4+.18;
        idle.Update(1.4,false,false,false,ref d,ref w,ref p);
        Check(!idle.Active && w==1.4+.18 && p==1.4+.8 && p==d,"180 ms clear confirmation");
        idle.Update(4,true,true,true,ref d,ref w,ref p);
        w=4+WindowEvents43.Interval(true,false);
        idle.Update(4,false,true,true,ref d,ref w,ref p);
        Check(w==4.25 && !idle.Active && idle.Limit==.8,"unavailable hooks");
        int scans=0;
        for(double now=0;now<3600;now=w){
            idle.Update(now,true,true,true,ref d,ref w,ref p);
            Check(w==now+2 && d==w && p==w,"bounded missed notification");
            scans++;
        }
        Check(scans==1800,"steady one-hour model");
        Console.WriteLine("PASS RC68 simulated parked watchdog: 1800/h, clear 180 ms, fallback 250 ms, no deadline drift");
    }
    static void Sampling69(){
        // An unrelated wake can begin a long wait at any point during the
        // one-second sampling cadence. Include 400 ms of dispatch jitter.
        for(int ms=0;ms<1000;ms++){
            double now=ms*.001;
            bool early=CoveredPoll68.SampleBeforeWait69(now,1,2);
            Check(early==(ms>500),"watchdog phase "+ms);
            Check(now+2.4-(early?now:0)<3,"gap margin "+ms);
            Check(!CoveredPoll68.SampleBeforeWait69(now,1,.18),"clear confirmation");
        }
        var idle=new CoveredPoll68();
        var log=new Soak66(0);
        log.Observe(0,"window",0,0);
        Soak66.Sample sample=new Soak66.Sample();
        double d=0,w=0,p=0,next=1;
        int wakes=0;
        for(double t=0;t<86400;t=w){
            idle.Update(t,true,true,true,ref d,ref w,ref p);
            Check(w==t+2 && !CoveredPoll68.SampleBeforeWait69(t,next,w-t),"additional idle poll");
            wakes++;
            log.Observe(w,"window",0,0);
            next=w+1;
            if(w%30==0){
                sample=log.Capture();
                log.Record(sample,1024,1,0,0);
            }
        }
        Check(wakes==43200 && sample.paused==86400 && sample.unknown==0 && sample.gaps==0 &&
              sample.freezes==0 && sample.frames==0 &&
              log.Report(sample).Contains("\"processCoverageWithin45s\":true"),"paused day");

        // Every minute passes through occlusion, playback, saver and sleep.
        // Deliberately leave boundaries unobserved; they must remain unknown.
        log=new Soak66(0);
        log.Observe(0,"window",0,0);
        for(int t=0;t<86400;t+=60){
            for(int i=2;i<=20;i+=2)log.Observe(t+i,"window",0,0);
            for(int i=1;i<=10;i++)log.Observe(t+20+i,"visible",i*120,120);
            sample=log.Capture();
            log.Record(sample,1024,1,0,0);
            for(int i=32;i<=40;i+=2)log.Observe(t+i,"saver",0,0);
            log.Observe(t+40,"sleep",0,0); // first dark wait starts here
            for(int i=45;i<=60;i+=5)log.Observe(t+i,"sleep",0,0);
            sample=log.Capture();
            log.Record(sample,1024,1,0,0);
        }
        Check(sample.Ended && sample.gaps==0 && sample.freezes==0 && sample.noFrame==0 &&
              sample.visible==9*1440 && sample.frames==9*1440*120 && sample.saver==8*1440 &&
              sample.sleep==20*1440 && sample.paused==18*1440+2 && sample.unknown==5*1440-2,
              "mixed day attribution");
        string report=log.Report(sample);
        Check(report.Contains("\"resourceSamples\":2880,") &&
              report.Contains("\"processCoverageWithin45s\":true") &&
              report.Contains("\"continuousVisibleCoverage\":false"),"mixed day coverage");
        Console.WriteLine("PASS RC69 simulated 24h parked, 43200 scheduled wakes; mixed 24h, 1440 cycles, 2880 synthetic samples, no false gaps or freezes");
    }
    static void Wake(){
        string key=@"Local\Mizube.Idle68."+Guid.NewGuid().ToString("N");
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var idle=new IdleSignals60(key,stop,menu)){
            Check(idle.Ready,"isolated listener");
            foreach(uint expected in new[]{IdleSignals60.Notice,IdleSignals60.Menu,IdleSignals60.Stop}){
                var sender=new Thread(new ThreadStart(delegate{
                    Thread.Sleep(20);
                    if(expected==IdleSignals60.Notice)IdleSignals60.Notify(key);
                    else if(expected==IdleSignals60.Menu)menu.Set();
                    else stop.Set();
                }));
                var elapsed=Stopwatch.StartNew();
                sender.Start();
                uint result;
                do{result=idle.Wait(2);}while(result==IdleSignals60.Messages && elapsed.ElapsedMilliseconds<1800);
                sender.Join();
                Check(result==expected && elapsed.ElapsedMilliseconds<1800,"signal "+expected);
            }
            Check(stop.WaitOne(0) && !menu.WaitOne(0) && !idle.Changed(),"event reset semantics");
        }
        Console.WriteLine("PASS RC68 Windows wait preempted by saver notification, tray and stop");
    }
    [STAThread] static void Main(){Timing();Sampling69();Wake();}
}
