    // A lazy timer observes an in-flight window draw, even when the rendering
    // thread cannot return from a driver call. No device or HWND references.
    internal sealed class FrameWatch38 : IDisposable {
        readonly object gate=new object();
        System.Threading.Timer timer;
        bool armed,inside,noticed,closed;
        int stage,incidents,reason;
        double since,peak,phaseStart,longest;
        int slowest;
        internal int Count {get{lock(gate)return incidents;}}
        internal string Detail {
            get{
                lock(gate){
                    if(incidents==0)return "";
                    string where=reason==1?"draw":reason==2?"submit":reason==3?"output":"dwm";
                    return "-stall"+incidents+"-"+where+"-"+(long)(peak*1000)+"ms";
                }
            }
        }
        void Check(double now){
            if(!inside || now-since<5)return;
            if(!noticed){incidents++;noticed=true;}
            if(now-since>peak){peak=now-since;reason=now-phaseStart>=longest?stage:slowest;}
        }
        void Inspect(object ignored){
            lock(gate){
                if(closed)return;
                if(!inside){armed=false;return;}
                double now=Now35();
                Check(now);
                int due=noticed?1000:Math.Max(1,(int)Math.Ceiling((since+5-now)*1000));
                timer.Change(due,-1);
            }
        }
        internal void Begin(){
            lock(gate){
                if(closed)return;
                since=phaseStart=Now35();longest=0;inside=true;noticed=false;slowest=stage=1;
                if(armed)return;
                if(timer==null)timer=new System.Threading.Timer(Inspect,null,5000,-1);
                else timer.Change(5000,-1);
                armed=true;
            }
        }
        internal void Stage(int value){
            lock(gate){
                if(!inside)return;
                double now=Now35();Check(now);
                if(now-phaseStart>longest){longest=now-phaseStart;slowest=stage;}
                phaseStart=now;stage=value;
            }
        }
        internal void End(){
            lock(gate){Check(Now35());inside=false;}
        }
        public void Dispose(){
            lock(gate){
                closed=true;inside=false;
                if(timer!=null){timer.Dispose();timer=null;}
            }
        }
    }
    readonly FrameWatch38 watch38=new FrameWatch38();
    internal string Stall38 {get{return watch38.Detail;}}
    internal long Presented38 {get;private set;}
