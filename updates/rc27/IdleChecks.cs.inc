    static HandoffTrace Empty(){
        var t=new HandoffTrace();
        t.renderer=null;t.layer=null;
        return t;
    }
    // Each version uses its own chosen timeout. No extra messages in this run.
    static HandoffTrace Simulate(bool old,int exit){
        var t=Empty();
        t.power.Set(true);
        int steps=0;
        for(double now=0;now<600;now+=t.clock.delay){
            t.clock.Now=now;t.clock.delay=0;
            t.desktopLease.present=now<exit;
            if(old)t.PreviousStep();else t.Step();
            if(t.clock.delay<=0 || ++steps>3000)throw new Exception("unbounded wait");
            if(!old && t.desktopLease.owns)throw new Exception("held drawing");
        }
        Check(steps==(old?(exit==600?600:2385):120),"intervals "+steps);
        if(!old)Check(t.desktopLease.leaves==1 && t.desktopLease.claims==0 &&
            t.desktopLease.probes==0 && t.power.surveys==1,"polling during dark wait");
        Console.WriteLine("PASS {0} 600s saverUntil={1} loops={2} polls={3} battery={4} sessionChecks={5}",
            old?"RC26":"RC27",exit,steps,t.desktopLease.probes,t.power.surveys,t.power.rechecks);
        return t;
    }
    static void IdleChecks(){
        Simulate(true,600);Simulate(true,5);
        Simulate(false,600);var t=Simulate(false,5);
        t.leasePoll=Double.MaxValue;
        t.Tick(600.01,false,false);
        Check(!t.darkIdle27 && !t.yielding && t.desktopLease.owns && t.restores==1 &&
            t.desktopLease.claims==1 && t.power.surveys==2,"wake/reclaim");
        t=Empty();t.Tick(0,false,true);t.Tick(.05,true,false);
        Check(t.yielding && !t.darkIdle27 && !t.desktopLease.owns && t.restores==0 &&
            t.clock.delay==.25,"new saver started while dark");
        t.Tick(.30,false,false);
        Check(t.restores==1 && t.desktopLease.owns,"late return");
        t=Empty();t.Tick(0,true,true);t.desktopLease.blocked=true;t.Tick(.02,false,false);
        Check(t.restores==0 && t.yielding && !t.desktopLease.owns && t.clock.delay==.25,"race");
        t.desktopLease.blocked=false;t.Tick(.4,false,false);
        Check(t.restores==1 && t.desktopLease.owns,"retry");
        t=Empty();t.Tick(0,false,true);t.power.Set(false);t.power.Set(true);t.Tick(.01,true,true);
        Check(t.darkIdle27 && t.desktopLease.claims==0 && t.restores==0,"two edges");
        t=Empty();t.Tick(0,true,true);t.power.SaverSignalsReady26=false;t.Tick(1,true,true);
        Check(t.clock.delay==.25 && !t.darkIdle27 && t.power.surveys==2,"notification failure");
        t.power.SaverSignalsReady26=true;t.Tick(1.1,true,true);
        Check(t.darkIdle27 && t.clock.delay==5,"registration recovered");
        t=Empty();t.Tick(0,false,true);t.power.unlocked=true;t.Tick(29.999,false,true);
        Check(t.power.rechecks==0 && t.darkIdle27,"early session refresh");
        t.Tick(30,false,true);
        Check(t.power.rechecks==1 && t.restores==1 && t.desktopLease.owns,"lost unlock");
        t=Empty();t.Tick(0,false,true);t.power.unlocked=true;t.Tick(30,true,true);
        Check(!t.darkIdle27 && t.restores==0 && !t.desktopLease.owns,"lost unlock under saver");
        t=Empty();t.Tick(0,false,true);t.stop.failed=true;t.Tick(.02,false,true);
        Check(t.clock.delay==.25 && t.darkIdle27 && !t.desktopLease.owns,"failed wait");
        t.Tick(.27,false,false);Check(t.restores==1 && t.desktopLease.owns,"wait recovery");
        t=Empty();t.preview=true;t.Tick(0,false,true);
        Check(!t.darkIdle27 && t.clock.delay==.25 && t.desktopLease.owns,"preview");
        t=Empty();t.replacement.Ready=true;t.Tick(0,false,true);
        Check(!t.darkIdle27 && t.clock.delay==.25,"pending");
        t=Empty();t.replacement.Busy=true;t.Tick(0,true,true);
        Check(!t.darkIdle27 && t.desktopLease.owns && t.clock.delay==.25,"worker");
        t=Empty();t.waking=true;t.Tick(0,false,true);Check(!t.darkIdle27,"waking");
        t=Empty();t.layer=new object();t.Tick(0,false,true);Check(!t.darkIdle27,"attached");
        t=Dark();t.Tick(29.99,true,true);
        Check(!t.darkIdle27 && t.releases==0 && t.stop.calls==0,"device still retained");
        t.Tick(30,true,true);t.Tick(31,false,true);
        Check(t.releases==1 && t.darkIdle27 && !t.desktopLease.owns,"device retired");
        t=Empty();t.Tick(0,true,false);t.power.hideOnSurvey=true;t.Tick(1,false,false);
        Check(t.darkIdle27 && t.restores==0 && !t.desktopLease.owns,"lock on return");
        t=Empty();t.Tick(0,true,true);t.desktopLease=null;t.Tick(1,false,false);
        Check(t.restores==0 && t.clock.delay==.25,"unavailable lease");
        Console.WriteLine("PASS dark idle guards, lost unlock, busy transitions and lease races");
    }
