using System;
using System.Threading;
using System.Runtime.InteropServices;

// Only the desktop owns this listener. The saver may overlap a listener
// restart, so the existing drawing/saver leases remain authoritative.
internal sealed class IdleSignals60 : IDisposable {
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(
        uint count,IntPtr[] handles,uint ms,uint mask,uint flags);
    readonly EventWaitHandle stop,menu,notice;
    readonly IntPtr[] handles;
    internal bool Ready {get;private set;}
    internal IdleSignals60(string key,EventWaitHandle quit,EventWaitHandle open){
        stop=quit;menu=open;
        if(stop==null || menu==null)return;
        try{
            bool own;
            notice=new EventWaitHandle(false,EventResetMode.AutoReset,key+".state60",out own);
            if(!own){notice.Dispose();return;}
            // All three handles live for the duration of the STA loop and
            // are closed by its owner only after the loop has exited.
            handles=new[]{stop.SafeWaitHandle.DangerousGetHandle(),menu.SafeWaitHandle.DangerousGetHandle(),
                notice.SafeWaitHandle.DangerousGetHandle()};
            Ready=true;
        }catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
    }
    internal static void Notify(string key){
        try{
            EventWaitHandle ev;
            if(EventWaitHandle.TryOpenExisting(key+".state60",out ev))using(ev)ev.Set();
        }catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
    }
    internal bool Changed(){return Ready && notice.WaitOne(0);}
    internal const uint Stop=0,Menu=1,Notice=2,Messages=3,Timeout=258,Failed=0xffffffff;
    internal uint Wait(double seconds){
        if(!Ready)return Failed;
        uint result=MsgWaitForMultipleObjectsEx(3,handles,(uint)Math.Ceiling(Math.Min(2,Math.Max(0,seconds))*1000),0x04FF,4);
        GC.KeepAlive(this);
        if(result>Messages && result!=Timeout){Ready=false;return Failed;}
        return result;
    }
    public void Dispose(){Ready=false;if(notice!=null)notice.Dispose();}
}

// Bound retention by the first interruption, never by the last poll.
internal sealed class Switches62 {
    int cancelled;
    double last,until;
    internal double Cancelled(double now){
        if(now-last>45)cancelled=0;
        last=now;cancelled=Math.Min(3,cancelled+1);
        return now+(5<<(cancelled-1));
    }
    internal double Interrupted(double now,bool constrained){
        if(constrained){until=0;return now+.25;}
        if(until==0 || now>until+5){until=now+3;return now+1;}
        if(now>=until)return now;
        return Math.Min(until,now+2);
    }
    internal void Reset(){cancelled=0;last=until=0;}
}
