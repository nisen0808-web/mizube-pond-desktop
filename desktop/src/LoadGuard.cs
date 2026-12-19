using System;

// Only complete, uninterrupted windows count. An occasional slow frame,
// a monitor switch, a pause or a long sleep must not start a cooldown.
internal struct LoadGuard {
    double start,previous,period,until,boundedSpan;
    int frames,slow,limit;
    int recoverySeconds33;
    public int Limit(double now){return now<until?limit:0;}
    public void Reset(){this=new LoadGuard();}
    // WARP can miss every deadline and leave no CPU time between frames.
    // Allow half the work duration for rest, counting any scheduled idle time.
    internal static double SoftwareDeadline(double scheduled,double drawStart,double wake){
        if(wake<=drawStart)return scheduled;
        return Math.Max(scheduled,wake+Math.Min(.25,(wake-drawStart)*.5));
    }
    void Begin(double now,double target){
        start=previous=now;period=target;frames=slow=0;boundedSpan=0;
    }
    public void Submitted(double now,double target){
        if(now<=previous || now-previous>1)recoverySeconds33=0;
        if(target<=0 || target>=1.0/30 || previous==0 || now<=previous ||
           now-previous>1 || Math.Abs(period-target)>.00005){
            Begin(now,target);return;
        }
        double dt=now-previous;
        if(dt>1.5*target)slow++;
        boundedSpan+=Math.Min(dt,2*target);
        previous=now;frames++;
        if(now-start<2 || frames<3)return;
        // Sustained 12 ms frames already miss a 120 Hz target by over 25%,
        // even though none crosses 1.5 periods. Bound isolated hitches, but
        // keep the full cost of repeated stalls in the throughput check.
        double span=slow>=3?now-start:boundedSpan;
        if((slow>=3 && slow*4>=frames) || frames*target<.75*span){
            // Only back off when an actual retry fails again in the
            // same tier. The first miss and escalation still get 20s.
            int nextLimit=target<1.0/65?60:30;
            bool retry=recoverySeconds33>0 && limit==nextLimit && now>=until && now-until<=6;
            recoverySeconds33=retry?Math.Min(80,recoverySeconds33*2):20;
            limit=nextLimit;
            until=now+recoverySeconds33;
        }
        Begin(now,target);
    }
}
