    static HandoffTrace Empty(bool hidden){
        var t=new HandoffTrace();
        t.renderer=null;t.layer=null;
        t.Tick(0,true,hidden);
        return t;
    }
    static void IdleChecks(){
        var t=Empty(true);
        Check(t.yielding && !t.desktopLease.owns,"lease not yielded");
        Check(t.clock.delay==1,"empty hidden host cannot sleep");
        for(int i=1;i<600;i++)t.Tick(i,true,true);
        Check(t.power.surveys==1,"unnecessary periodic survey");
        Check(t.desktopLease.probes==600 && t.stop.calls==600,"idle probe count");
        var old=new HandoffTrace();
        old.renderer=null;old.layer=null;
        for(int i=0;i<2400;i++){
            old.clock.Now=i*.25;old.desktopLease.present=true;
            if(i==0)old.power.Set(true);
            old.PreviousStep();
            Check(old.clock.delay==.25,"old delay");
        }
        Check(old.desktopLease.probes==2400 && old.power.surveys==600,"old probes");
        Console.WriteLine("PASS 600s dark/empty polls: RC25="+old.desktopLease.probes+
            " RC26="+t.desktopLease.probes+" surveys="+old.power.surveys+" -> "+t.power.surveys);
        t.Tick(599.05,false,false);
        Check(!t.yielding && t.restores==1 && t.power.surveys==2,"visible edge must bypass 250ms poll");
        t=Empty(true);
        t.Tick(1,false,true);
        Check(!t.yielding && t.restores==0 && t.power.surveys==2,"restore behind lock");
        t=Empty(false);
        Check(t.clock.delay==.25,"visible saver");
        t.power.hideOnSurvey=true;
        t.Tick(1,false,false);
        Check(t.restores==0 && !t.yielding && t.power.Hidden && t.power.surveys==2,"stale restore");
        t=Empty(true);t.power.SaverSignalsReady26=false;t.Tick(1,true,true);
        Check(t.clock.delay==.25 && t.power.surveys==2,"registration failure fallback");
        t.power.SaverSignalsReady26=true;t.Tick(2,true,true);
        Check(t.clock.delay==1 && t.power.surveys==2,"recovered notifications");
        t=Empty(true);t.power.Changed=true;t.Tick(.02,true,true);
        Check(t.power.surveys==2 && t.desktopLease.probes==2,"queued change");
        t=Empty(true);t.replacement.Ready=true;t.Tick(2,true,true);
        Check(t.clock.delay==.25,"pending work");
        t=Empty(true);t.replacement.Busy=true;t.Tick(1,true,true);
        Check(t.clock.delay==.25,"active worker");
        t=Empty(true);t.waking=true;t.Tick(1,true,true);
        Check(t.clock.delay==.25,"refill");
        t=Empty(true);t.desktopLease.blocked=true;t.Tick(1,false,true);
        Check(t.clock.delay==.25 && t.yielding,"blocked drawing reacquisition");
        t=Empty(true);t.stop.failed=true;t.Tick(1,true,true);
        Check(t.clock.delay==.25,"failed native wait");
        t=Empty(true);t.preview=true;t.Tick(1,true,true);
        Check(t.clock.delay==.25 && t.power.surveys==2,"preview changed");
        t=Dark();t.Tick(29.999,true,true);
        Check(t.stop.calls==0 && t.renderer!=null,"long wait before deadline");
        t.Tick(30,true,true);
        Check(t.releases==1 && t.renderer==null,"deadline lost");
        t.Tick(30.25,true,true);
        Check(t.clock.delay==1,"no long wait after release");
        t=Empty(true);t.Tick(1,true,false);
        Check(t.clock.delay==.25 && t.power.surveys==2,"woke but saver still owns lease");
        t.Tick(2,false,false);Check(t.restores==1 && !t.yielding,"lease return");
        // Missing availability changes alone must never enable a long wait.
        t=Empty(true);t.power.SaverSignalsReady26=false;
        t.Tick(1,false,true);
        Check(t.power.surveys==2 && t.restores==0,"lost registration on return");
        t=Empty(true);t.stop.failed=true;t.Tick(1,true,true);
        t.Tick(1.25,false,false);
        Check(t.restores==1 && !t.yielding,"recovery after failed wait");
        Console.WriteLine("PASS idle guards and wake transitions");
    }
