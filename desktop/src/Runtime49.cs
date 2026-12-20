using System;
using System.Threading;
using System.Runtime.InteropServices;

// No per-frame buffers. Only count intervals between successful submissions.
// Period is the actual scheduled interval, including power and WARP limits.
internal sealed class Cadence42 {
    double last=-1,elapsed,expected,window,windowDue;
    long intervals,windowFrames;
    int run;
    internal long Gaps,Missed;
    internal int Longest,BadWindows;
    internal double Worst;
    internal double FPS {get{return elapsed>0?intervals/elapsed:0;}}
    internal double Ratio {get{return expected>0?intervals/expected:0;}}
    internal void Break(){last=-1;run=0;}
    internal void Frame(double now,double period){
        double dt=now-last;
        bool valid=last>=0 && dt>0 && period>0;
        last=now;
        if(!valid)return;
        elapsed+=dt;intervals++;window+=dt;windowFrames++;
        double due=dt/period;
        expected+=due;windowDue+=due;
        if(dt>=.1-1e-8)Gaps++;
        Worst=Math.Max(dt,Worst);
        int lost=(int)Math.Min(1000000,Math.Max(0,Math.Floor(due+.5)-1));
        Missed+=lost;
        run=lost==0?0:Math.Min(10000000,run+lost);
        Longest=Math.Max(Longest,run);
        if(window>=10){
            if(windowFrames<.80*windowDue)BadWindows++;
            window=windowDue=0;windowFrames=0;
        }
    }
    // A deliberately conservative acceptance rule for the dedicated probe.
    // Do not translate a slow test into permanent throttling of the desktop.
    internal bool Pass(double targetSeconds){
        return elapsed>=.94*targetSeconds && Ratio>=.90 && BadWindows==0 &&
               Gaps<=Math.Max(1,elapsed/60) && Worst<5;
    }
}

// The callback only invalidates the last window survey. Never inspect titles,
// pixels or geometry on the event stack. Keep all normal filtering in Host.
internal sealed class WindowEvents43 : IDisposable {
    delegate void Event43(IntPtr hook,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint stamp);
    [DllImport("user32.dll",ExactSpelling=true)]
    static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Event43 callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll",ExactSpelling=true)]
    static extern bool UnhookWinEvent(IntPtr handle);
    readonly IntPtr[] hooks=new IntPtr[5];
    readonly Event43 callback;
    int changed;
    double earliest;
    internal bool Ready {get;private set;}
    internal WindowEvents43(){callback=OnEvent;}
    bool enabled;
    internal void Enable(bool value){
        if(enabled==value)return;
        enabled=value;
        if(value){Start();Invalidate();}else Dispose();
    }
    internal bool Start(){
        if(Ready)return true;
        try{
            uint flags=2; // OUTOFCONTEXT | SKIPOWNPROCESS
#if PROBE49
            flags=0; // allow the QA-only form to produce real events
#endif
            uint[] lo={3,0x16,0x8001,0x800B,0x8017};
            uint[] hi={3,0x17,0x8003,0x800B,0x8018};
            for(int i=0;i<hooks.Length;i++){
                hooks[i]=SetWinEventHook(lo[i],hi[i],IntPtr.Zero,callback,0,0,flags);
                if(hooks[i]==IntPtr.Zero){Dispose();return false;}
            }
            Ready=true;return true;
        }catch(EntryPointNotFoundException){Dispose();return false;}
    }
    void OnEvent(IntPtr hook,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint stamp){
        if(!Ready || hwnd==IntPtr.Zero || (kind>=0x8000 && (obj!=0 || child!=0)))return;
        Invalidate();
    }
    internal void Invalidate(){Interlocked.Exchange(ref changed,1);}
    internal bool Take(double now){
        if(now<earliest || Interlocked.Exchange(ref changed,0)==0)return false;
        earliest=now+.032;
        return true;
    }
    internal double Next(double deadline){
        return Volatile.Read(ref changed)==0?deadline:Math.Min(earliest,deadline);
    }
    internal static double Interval(bool enabled,bool ready){return enabled && !ready ? .25 : .8;}
    public void Dispose(){
        Ready=false;
        for(int i=0;i<hooks.Length;i++){
            if(hooks[i]!=IntPtr.Zero){UnhookWinEvent(hooks[i]);hooks[i]=IntPtr.Zero;}
        }
        Interlocked.Exchange(ref changed,0);
        GC.KeepAlive(callback);
    }
}

// Only a full display, window and power survey may start a long wait.
// Message wakes never slide the watchdog forward. Shorter deadlines such
// as the clear-window confirmation must survive leaving this state.
internal struct CoveredPoll68 {
    internal bool Active {get;private set;}
    internal double Limit {get{return Active?2.0:.8;}}
    // nextSample is one second after the last observation. Sample early
    // on this existing wake if the next idle deadline would leave a gap
    // over 2.5 s, preserving 0.5 s of margin before Soak66 marks a gap.
    // Neither an event nor an ordinary heartbeat is postponed for logging.
    internal static bool SampleBeforeWait69(double now,double nextSample,double wait){
        return now+Math.Min(wait,2)>nextSample+1.5;
    }
    internal void Update(double now,bool quiet,bool surveyed,bool sampledPower,
                         ref double display,ref double windows,ref double power){
        if(!quiet){
            if(Active){
                display=Math.Min(display,now+.8);
                windows=Math.Min(windows,now+.8);
                power=Math.Min(power,now+.8);
                Active=false;
            }
        }else if(surveyed){
            // Power and display timers can have different phases after a
            // message. Bring the display check forward rather than skipping
            // that power sample. Only extend once all three are in sync.
            Active=sampledPower;
            if(Active)display=windows=power=now+Limit;
            else display=windows=Math.Min(power,Math.Min(display,windows));
        }
    }
}

// Each metric has both a short accumulator and a fixed floor history.
// A single allocation can supply at most a third of the required growth,
// so even a large step followed by a little allocator jitter stays quiet.
internal sealed class Growth45 {
    internal sealed class Series {
        readonly long threshold,stepLimit,drop;
        // At the normal 30 s cadence, compare twelve one-minute lows.
        // Re-pair on each poll so the result does not depend on phase.
        readonly long[] history=new long[24];
        int head,used;
        long high=-1,credit;
        int rises,quiet;
        internal Series(long increase){
            threshold=increase;
            stepLimit=(increase+2)/3;
            drop=Math.Max(1,increase/8);
        }
        int Reset(long value){
            high=value;credit=0;rises=quiet=0;
            return 0;
        }
        int Short58(long value){
            if(value<0 || high<0 || high-value>=drop)return Reset(value);
            if(value>high){
                credit=Math.Min(threshold,credit+Math.Min(stepLimit,value-high));
                high=value;
                rises=Math.Min(6,rises+1);
                quiet=0;
            }else{
                // Preserve a slow staircase through flat samples and small
                // dips. Once pressured, three quiet observations rebase it.
                quiet=Math.Min(3,quiet+1);
                if(quiet==3 && credit>=threshold)return Reset(value);
            }
            if(rises<3 || credit<threshold)return 0;
            return rises>=6?2:1;
        }
        long Low58(int offset){
            int i=(head+offset)%history.Length;
            return Math.Min(history[i],history[(i+1)%history.Length]);
        }
        internal int Add(long value){
            int fast=Short58(value);
            if(value<0){head=used=0;return 0;}
            history[head]=value;
            head=(head+1)%history.Length;
            if(used<history.Length)used++;
            if(fast!=0 || used<history.Length)return fast;
            long floor=Low58(0),last=Low58(22);
            if(last-floor<threshold || last<=Low58(20))return 0;
            // A single step followed by jitter cannot supply the full
            // increase. Charge pullbacks in full; bound credit on the way up.
            long net=0;
            int advances=0;
            for(int i=2;i<24;i+=2){
                long next=Low58(i);
                if(next>floor)advances++;
                net=Math.Max(0,net+Math.Min(stepLimit,next-floor));
                floor=next;
            }
            if(advances<6 || net<threshold)return 0;
            return advances>=9?2:1;
        }
    }
    readonly Series gpu=new Series(256L<<20),memory=new Series(256L<<20),
                    handles=new Series(128),threads=new Series(8);
    // One writer per channel. A late or missing video counter must never
    // invalidate the private-memory history or refresh its expiration.
    sealed class Signal59 {
        double previous=-1;
        long expires;
        int level;
        internal bool Stale(double now){return previous>=0 && (now<=previous || now-previous>=75);}
        internal void Publish(double now,int value){
            previous=now;
            Volatile.Write(ref level,value);
            Interlocked.Exchange(ref expires,(long)((now+75)*1000));
        }
        internal int Level(double now){return now*1000<Interlocked.Read(ref expires)?Volatile.Read(ref level):0;}
    }
    readonly Signal59 system=new Signal59(),graphics=new Signal59();
    internal void AddProcess59(double now,long bytes,long count,long workers){
        if(system.Stale(now)){
            memory.Add(-1);handles.Add(-1);threads.Add(-1);
        }
        system.Publish(now,Math.Max(memory.Add(bytes),Math.Max(handles.Add(count),threads.Add(workers))));
    }
    internal void AddVideo59(double now,long video){
        if(graphics.Stale(now))gpu.Add(-1);
        graphics.Publish(now,gpu.Add(video));
    }
    internal void Add(double now,long video,long bytes,long count,long workers){
        AddVideo59(now,video);AddProcess59(now,bytes,count,workers);
    }
    internal int Level(double now){return Math.Max(system.Level(now),graphics.Level(now));}
}
