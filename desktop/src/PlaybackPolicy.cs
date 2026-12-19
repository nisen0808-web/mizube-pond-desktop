using System;

public sealed partial class Renderer {
    // Only the optional idle throttle changes here. A smaller user or power
    // limit remains in force, even at the peak of the train or dog animation.
    internal static int PlaybackCap(double seconds,int cap) {
        return QuietCap31(seconds,cap,false,0);
    }
    static double Distance56(double t,double start,double end) {
        return Math.Max(start-t,t-end);
    }
    // Protect the visible waterline crossings and the fast middle of the
    // return turn. The approach, braking and ordinary walking can use 60.
    static double ShoreDistance56(double t) {
        t%=150;
        double land=Distance56(t,46,55);
        double dive=Distance56(t,98.5,102);
        double swim=Distance56(t,119,123);
        double rise=Distance56(t,144,150);
        return Math.Min(Math.Min(land,dive),Math.Min(swim,rise));
    }
    internal static int QuietCap31(double seconds,int cap,bool efficient,double hz) {
        if(cap!=0 && cap<=60)return cap;
        double t=(seconds%MeadowPeriod+MeadowPeriod)%MeadowPeriod;
        double slot=t%75;
        double gap=Math.Min(75-slot,slot-(t%300<150?16:6));
        if(gap<=1.5)return cap;
        double detail=ShoreDistance56(t);
        // A crossing lamp and its water reflection can be active outside
        // the train's visible span. Use the actual warning curve (Scene.At)
        // with a quarter second lead and hold, including across rail loops.
        if(gap<5 && (At(t-.25).alert>0 || At(t+.25).alert>0))
            detail=0;

        // Landings and WakePace use the 900 s meadow clock, not the 300 s
        // railway loop. Cover head shakes through the last glance, and full
        // body shakes from the initial ear flick until the chest settles.
        for(int i=0;i<Landings.Length;i++){
            double contact=t-Landings[i];
            // All three responses include the visitor, gaze and ear flicks.
            // The first two settle back into their resting pose at 11.86.
            double rest=.59+WakePace[i]*(i%3==2?17.84:11.86);
            detail=Math.Min(detail,Distance56(contact,0,rest));
            if(i%3==0)continue;
            double end=.59+WakePace[i]*(i%3==1?6.94:17.84);
            gap=Math.Min(gap,Math.Max(-contact,contact-end));
        }
        // Pre-roll and hold each event for 1.5 s at full speed, then run
        // a 120 fps transition tier before returning to the quiet 60 fps cap.
        if(gap<=1.5)return cap;
        int ceiling=gap<=3 || detail<=.25?120:60;
        // Keep a 60 fps shoulder on both sides before deep idle. A lower
        // power, user or display limit still wins over every motion tier.
        if(efficient && hz>=119 && gap>6 && detail>2)ceiling=48;
        return cap==0?ceiling:Math.Min(cap,ceiling);
    }
}
