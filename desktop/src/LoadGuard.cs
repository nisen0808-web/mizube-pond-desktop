using System;

// Only complete, uninterrupted windows count. An occasional slow frame,
// a monitor switch, a pause or a long sleep must not start a cooldown.
internal struct LoadGuard {
    double start,previous,period,until,boundedSpan;
    int frames,slow,limit;
    int recoverySeconds33,moderate55;
    // Give the 60 Hz tier a short trial before jumping from 30 to 120.
    // Never raise a lower power, user or software ceiling.
    internal int Effective55(double now){
        return limit==30 && now>=until && now<until+4?60:Limit(now);
    }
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
            moderate55=0;Begin(now,target);return;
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
        // A single brief slowdown stays at the selected rate. Require
        // two full windows before reacting to a moderate throughput loss.
        moderate55=frames*target<.88*span?moderate55+1:0;
        if((slow>=3 && slow*4>=frames) || frames*target<.75*span || moderate55>=2){
            moderate55=0;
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
