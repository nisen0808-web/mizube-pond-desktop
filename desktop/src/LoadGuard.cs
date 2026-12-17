using System;

// Only complete, uninterrupted windows count. An occasional slow frame,
// a monitor switch, a pause or a long sleep must not start a cooldown.
internal struct LoadGuard {
    double start,previous,period,until;
    int frames,slow,limit;
    public int Limit(double now){return now<until?limit:0;}
    public void Reset(){this=new LoadGuard();}
    void Begin(double now,double target){
        start=previous=now;period=target;frames=slow=0;
    }
    public void Submitted(double now,double target){
        if(target<=0 || target>=1.0/30 || previous==0 || now<=previous ||
           now-previous>1 || Math.Abs(period-target)>.00005){
            Begin(now,target);return;
        }
        if(now-previous>1.5*target)slow++;
        previous=now;frames++;
        if(now-start<2)return;
        // Either repeated misses or extremely low throughput. One single
        // outlier must not throttle an otherwise healthy 120 Hz screen.
        if(slow>=3 && (slow*4>=frames || frames*target<.75*(now-start))){
            limit=target<1.0/65?60:30;
            until=now+20;
        }
        Begin(now,target);
    }
}
