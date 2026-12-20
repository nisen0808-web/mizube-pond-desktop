using System;
using System.Diagnostics;
using System.Threading;

// Compile with src/Runtime49.cs and src/Idle65.cs. No real desktop lease.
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
    [STAThread] static void Main(){Timing();Wake();}
}
