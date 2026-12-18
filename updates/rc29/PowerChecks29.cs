using System;

// Compile two real DesktopPower implementations with deterministic OS probes.
// No application, display, battery or session settings are changed.
static class PowerChecks29 {
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    [STAThread] static void Main(){
        var a=new Power28();var b=new Power29();
        Check(a.calls==1 && b.calls==1 && b.Limit==0,"startup sample");
        for(int i=0;i<600;i++){a.Survey();b.Survey();}
        Console.WriteLine("RC29 600 idle surveys after startup, battery probes RC28={0} RC29={1}",a.calls-1,b.calls-1);
        Check(a.calls==601 && b.calls==1,"idle queries");
        b.ac=0;
        Check(b.Limit==60 && b.calls==2,"fresh cap before resumed frame");
        for(int i=0;i<2400;i++)Check(b.Limit==60,"steady read");
        Check(b.calls==2,"per-frame battery polling");
        b.Survey();b.eco=1;b.BatterySignal();b.Survey();
        Check(b.calls==3 && !b.Changed && b.Limit==30 && b.calls==3,"power event must refresh eagerly");
        b.eco=0;b.ac=1;b.Survey();b.fail=true;
        for(int i=0;i<10000;i++)Check(b.Limit==30,"keep last successful value on OS failure");
        Check(b.calls==4,"no retries until next poll");
        b.fail=false;b.Survey();Check(b.Limit==0 && b.calls==5,"recovery");
        b.Lose();b.Survey();
        Check(b.registrations==2 && b.locks==2 && b.calls==5,"session checks deferred");
        int suspends=0;
        b.OnSuspend=delegate{suspends++;};
        b.Display(0);b.Session(7);b.Survey();
        Check(b.Hidden && b.calls==6 && suspends==1,"off and lock");
        b.Display(1);b.Survey();Check(b.Hidden && b.calls==7,"locked");
        b.Session(8);b.Survey();Check(!b.Hidden && b.calls==8,"unlock");
        // Exercise both baselines with an unavailable power source.
        a=new Power28();b=new Power29();
        a.eco=b.eco=1;a.Survey();b.Survey();
        Check(a.Limit==30 && b.Limit==30,"initial eco setting");
        a.eco=b.eco=0;a.fail=b.fail=true;
        a.BatterySignal();b.BatterySignal();a.Survey();b.Survey();
        Check(a.Limit==30 && b.Limit==30 && a.calls==3 && b.calls==3,"failed signal retains prior limits");
        a.fail=b.fail=false;a.Survey();b.Survey();
        Check(a.Limit==0 && b.Limit==0 && a.calls==4 && b.calls==4,"normal polling restored");
        var r=new Random(290018);
        a=new Power28();b=new Power29();
        int demand=0,signals=0;
        for(int t=0;t<50000;t++){
            int code=r.Next(16);
            if(code==0){a.Display(t%3);b.Display(t%3);}
            if(code==1){int n=1+r.Next(8);a.Session(n);b.Session(n);}
            if(code==2){a.BatterySignal();b.BatterySignal();}
            if(code==3){a.Lose();b.Lose();}
            if(a.Changed)signals++;
            a.ac=b.ac=(byte)r.Next(3);a.eco=b.eco=(byte)r.Next(2);
            a.Survey();b.Survey();
            Check(a.Hidden==b.Hidden && a.Changed==b.Changed && a.locks==b.locks &&
                  a.registrations==b.registrations,"session mismatch");
            if(code>=10){demand++;Check(a.Limit==b.Limit,"active cap mismatch");}
        }
        Console.WriteLine("PASS RC29 50000 surveys demand={0} notifications={1} RC28 calls={2} RC29 calls={3}",demand,signals,a.calls,b.calls);
        Check(b.calls<a.calls && b.calls<=demand+signals+1,"duplicate samples");
        Console.WriteLine("PASS RC29 battery demand, signals, idle, failure, retry, session and registration checks");
    }
}
