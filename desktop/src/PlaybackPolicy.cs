using System;

public sealed partial class Renderer {
    // Only the optional idle throttle changes here. A smaller user or power
    // limit remains in force, even at the peak of the train or dog animation.
    internal static int PlaybackCap(double seconds,int cap) {
        return QuietCap31(seconds,cap,false,0);
    }
    internal static int QuietCap31(double seconds,int cap,bool efficient,double hz) {
        if(cap!=0 && cap<=60)return cap;
        double t=(seconds%MeadowPeriod+MeadowPeriod)%MeadowPeriod;
        double slot=t%75;
        double gap=Math.Min(75-slot,slot-(t%300<150?16:6));

        // Landings and WakePace use the 900 s meadow clock, not the 300 s
        // railway loop. Cover head shakes through the last glance, and full
        // body shakes from the initial ear flick until the chest settles.
        for(int i=0;i<Landings.Length;i++){
            if(i%3==0)continue; // The quiet yawn needs no extra frames.
            double contact=t-Landings[i];
            double end=.59+WakePace[i]*(i%3==1?6.94:17.84);
            gap=Math.Min(gap,Math.Max(-contact,contact-end));
        }
        // Pre-roll and hold each event for 1.5 s at full speed, then run
        // a 120 fps transition tier before returning to the quiet 60 fps cap.
        if(gap<=1.5)return cap;
        int ceiling=gap<=3?120:60;
        // Keep the existing event margins and six seconds of normal approach.
        if(efficient && hz>=119 && gap>6)ceiling=48;
        return cap==0?ceiling:Math.Min(cap,ceiling);
    }
}
