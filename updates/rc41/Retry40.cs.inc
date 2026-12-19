    // Keep the saver lease and still frame throughout recovery. Only one
    // Prepare may be outstanding. Retry at 2/10/60 s, then park until exit.
    internal sealed class SaverRetry40 {
        int failures;
        double due,stable=-1;
        internal bool Allowed(double now){return failures<=3 && now>=due;}
        internal void Failed(double now){
            failures=Math.Min(4,failures+1);stable=-1;
            due=now+(failures==1?2:failures==2?10:60);
        }
        internal void Presented(double now){
            if(stable<0)stable=now;
            if(now-stable>=60){failures=0;due=0;}
        }
        internal void Break(){stable=-1;}
        internal static double Period(int limit,bool pressure){return limit>0 || pressure?1.0/15:1.0/30;}
    }
