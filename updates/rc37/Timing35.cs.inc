    // Absolute deadlines still pace the host when a failing primary
    // compositor temporarily stops providing a useful timing signal.
    internal struct FlushGuard35 {
        int strikes,level;
        double due;
        internal bool Cooling(double now){return now<due;}
        internal bool Record(double now,double elapsed,double period,bool ok){
            if(ok && elapsed<=Math.Max(.050,3*period)){
                this=new FlushGuard35();
                return true;
            }
            if(ok && ++strikes<3)return false;
            strikes=0;
            due=now+.25*(1<<level);
            level=Math.Min(3,level+1);
            return false;
        }
    }
    FlushGuard35 guard35;
    double expected35;
    static double Now35(){return (double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;}
    internal bool Cooling35 {get{return SelectedOutput==null && guard35.Cooling(Now35());}}
    internal double PresentSeconds35 {get;private set;}
    internal long Attempts35,Failures35,Skipped35;
    internal void InheritPlan35(Renderer prior){
        SyncInterval=prior.SyncInterval;
        lastWaitTick=prior.lastWaitTick;
        expected35=prior.expected35;
    }
    void ResetTiming35(){
        guard35=new FlushGuard35();expected35=0;lastWaitTick=0;
        CompositorSynced=false;CompositorWait=0;PresentSeconds35=0;
    }
#if PROBE37
    internal static Func<int> InjectFlush35;
#endif
    void PrimaryWait35(){
        double start=Now35();
        if(guard35.Cooling(start)){Skipped35++;return;}
        int waited=0;
        bool ok=true;
        double end;
        do{
            Attempts35++;
#if PROBE37
            int result=InjectFlush35==null?DwmFlush():InjectFlush35();
#else
            int result=DwmFlush();
#endif
            end=Now35();
            if(result!=0){Failures35++;ok=false;break;}
            waited++;
            if(waited>=SyncInterval || (lastWaitTick!=0 && System.Diagnostics.Stopwatch.GetTimestamp()>=lastWaitTick))break;
            // Never compound a stall by issuing several extra waits.
            if(end-start>Math.Max(.050,3*expected35))break;
        }while(true);
        CompositorWait=end-start;
        CompositorSynced=guard35.Record(end,CompositorWait,expected35,ok);
    }
