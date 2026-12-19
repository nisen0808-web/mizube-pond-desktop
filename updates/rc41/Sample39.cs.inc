    // The diagnostics writer and active-render monitor both use this
    // process-wide entry point. Only workers call PDH. Never queue more
    // native queries behind a slow driver. Keep failed reads unavailable.
    static readonly object gate39=new object();
    static bool reading39,ok39;
    static int pid39;
    static long dedicated39,shared39;
    static double until39;
    internal static bool Snapshot39(int pid,out long d,out long s){
        lock(gate39){
            d=s=-1;
            if(!ok39 || pid39!=pid || Clock39()>=until39+40)return false;
            d=dedicated39;s=shared39;return true;
        }
    }
    static double Clock39(){return System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;}
#if PROBE41
    internal delegate bool Reader39(int pid,out long dedicated,out long shared);
    internal static Reader39 Fake39;
#endif
    internal static bool TryRead(int pid,out long dedicated,out long shared){
        dedicated=shared=0;
        if(pid<=0)return false;
        lock(gate39){
            if(reading39)System.Threading.Monitor.Wait(gate39,150);
            if(pid==pid39 && Clock39()<until39){
                if(ok39){dedicated=dedicated39;shared=shared39;}
                return ok39;
            }
            if(reading39)return false;
            reading39=true;
        }
        bool ok=false;
        long d=0,s=0;
        double start=Clock39();
        try{
#if PROBE41
            if(Fake39!=null)ok=Fake39(pid,out d,out s);
            else
#endif
            ok=ReadNative39(pid,out d,out s);
            ok=ok && Clock39()-start<15 && d>=0 && s>=0 && d<=long.MaxValue-s;
            if(ok){dedicated=d;shared=s;}
            return ok;
        }finally{
            lock(gate39){
                reading39=false;pid39=pid;ok39=ok;
                dedicated39=d;shared39=s;
                until39=Clock39()+(ok?5:1);
                System.Threading.Monitor.PulseAll(gate39);
            }
        }
    }
