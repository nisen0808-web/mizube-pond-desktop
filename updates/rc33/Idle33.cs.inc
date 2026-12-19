    static HandoffTrace Parked33(){
        var r=new HandoffTrace();r.renderer.Parked=true;
        return r;
    }
    static void Run33(){
        var r=Parked33();
        int loops=0,baseline=Before33.Count();
        for(double now=0;now<86400;now+=r.clock.delay){
            r.Tick(now,false,true);
            Check(r.clock.delay==5 && r.darkIdle27 && !r.desktopLease.owns &&
                  r.renderer.Parked && r.layer!=null && r.restores==0,"idle invariant");
            loops++;
        }
        Check(baseline==345600 && loops==17280 && r.power.surveys==1 &&
            r.desktopLease.leaves==1 && r.desktopLease.probes==0,"24h polling");
        Console.WriteLine("PASS RC33 24h simulated stable attached dark: before={0} after={1} surveys={2} WTS checkpoints={3}",baseline,loops,r.power.surveys,r.power.rechecks);
        r.windowPoll=r.leasePoll=Double.MaxValue;
        r.Tick(86400,false,false);
        Check(r.windowPoll==0 && !r.yielding && r.desktopLease.owns && r.restores==1 && r.layer!=null,"direct wake");
        r=Parked33();r.Tick(0,false,true);r.Tick(.05,true,false);
        Check(r.yielding && !r.darkIdle27 && !r.desktopLease.owns && r.layer==null &&
            r.detaches==1 && r.restores==0 && !r.parkedHandoff33,"saver still running");
        r.Tick(.32,true,false);Check(r.detaches==1 && r.restores==0,"duplicate detach");
        r.Tick(.6,false,false);Check(r.desktopLease.owns && r.restores==1,"saver left");
        r=Parked33();r.Tick(0,false,true);r.desktopLease.blocked=true;r.Tick(.01,false,false);
        Check(r.yielding && r.restores==0 && !r.desktopLease.owns,"blocked reacquire");
        r.Tick(.3,true,false);Check(r.detaches==1 && r.layer==null,"saver after failed claim");
        r=Parked33();r.Tick(0,false,true);r.power.unlocked=true;r.Tick(30,false,true);
        Check(r.power.rechecks==1 && r.restores==1 && r.desktopLease.owns,"missed unlock");
        r=Parked33();r.stop.failed=true;r.Tick(0,false,true);
        Check(r.darkIdle27 && r.clock.delay==.25 && !r.desktopLease.owns,"failed wait");
        for(int i=0;i<10;i++){
            r=Parked33();
            switch(i){
                case 0:r.renderer.Parked=false;break;
                case 1:r.renderer.PoolLoading=true;break;
                case 2:r.renderer.WindowDecodePending=true;break;
                case 3:r.releaseAt=2;break;
                case 4:r.power.Set(true);r.saverSleepUntil=12;break;
                case 5:r.waking=true;break;
                case 6:r.replacement.Busy=true;break;
                case 7:r.replacement.Ready=true;break;
                case 8:r.power.SaverSignalsReady26=false;break;
                case 9:r.preview=true;break;
            }
            r.Tick(0,false,true);
            Check(!r.darkIdle27 && r.clock.delay==.25 && r.desktopLease.owns,"unsafe entry "+i);
        }
        r=Parked33();r.saverSleepUntil=12;r.Tick(0,false,true);
        Check(r.saverSleepUntil==0 && r.darkIdle27,"prior interval must reset on a new suspend edge");
        var rng=new Random(330071);
        int detaches33=0;
        for(int i=0;i<10000;i++){
            r=Parked33();r.Tick(0,false,true);
            bool saver=rng.Next(2)==1;
            double wake=rng.Next(1,3001)*.01;
            r.Tick(wake/2,!saver,true);
            r.Tick(wake,saver,false);
            if(saver){
                Check(r.detaches==1 && r.restores==0 && !r.desktopLease.owns,"saver overlap");
                detaches33++;
                r.Tick(wake+.26,false,false);
            }
            Check(r.desktopLease.owns && r.restores==1 && !r.parkedHandoff33,"restore exactly once");
        }
        Console.WriteLine("PASS RC33 10000 simulated handoffs; saver present on wake={0}; 10 guard exclusions and missed unlock",detaches33);
    }
