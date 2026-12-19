    // Off-thread, bounded to one outstanding process query. A monitor owns
    // no device reference. Discard it on a new surface or after parking.
    internal sealed class Budget36 {
        const long Growth=256L*1024*1024;
        static int busy;
        long baseline=-1;
        int streak;
        double next,previous,started;
        long expires;
        internal bool Raised(double now){
            return now<System.Threading.Interlocked.Read(ref expires)/1000.0;
        }
        internal void Observe(double now,bool ok,long dedicated,long shared){
            if(!ok || dedicated<0 || shared<0 || dedicated>long.MaxValue-shared ||
               (previous>0 && (now<=previous || now-previous>75))){
                baseline=-1;streak=0;previous=0;
                System.Threading.Interlocked.Exchange(ref expires,0);
                return;
            }
            previous=now;
            long total=dedicated+shared;
            if(baseline<0)baseline=total;
            if(total-baseline>=Growth){
                streak=Math.Min(3,streak+1);
                if(streak==3)System.Threading.Interlocked.Exchange(ref expires,(long)((now+75)*1000));
            }else{
                streak=0;
                System.Threading.Interlocked.Exchange(ref expires,0);
            }
        }
        internal void Poll(double now){
            if(next==0){next=now+30;return;}
            if(now<next)return;
            next=now+30;
            if(System.Threading.Interlocked.CompareExchange(ref busy,1,0)!=0)return;
            started=now;
            bool queued=false;
            try{queued=System.Threading.ThreadPool.QueueUserWorkItem(Read);}
            catch(System.NotSupportedException){}
            finally{if(!queued)System.Threading.Interlocked.Exchange(ref busy,0);}
        }
        void Read(object ignored){
            long dedicated=0,shared=0;
            bool ok=false;
            try{
                using(var process=System.Diagnostics.Process.GetCurrentProcess())
                    ok=GpuMemorySample.TryRead(process.Id,out dedicated,out shared);
            }catch(Exception){ok=false;}
            finally{
                double end=Now35();
                Observe(end,ok && end-started<15,dedicated,shared);
                System.Threading.Interlocked.Exchange(ref busy,0);
            }
        }
    }
    Budget36 watch36;
    internal bool Pressure36 {get{return watch36!=null && watch36.Raised(Now35());}}
    void Monitor36(){
        if(Software || swap==Nil || Parked)return;
        if(watch36==null)watch36=new Budget36();
        watch36.Poll(Now35());
    }
