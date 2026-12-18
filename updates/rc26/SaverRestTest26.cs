using System;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Standalone worker with a private message queue. No Explorer window or display changes.
static class SaverRestTest26 {
    [StructLayout(LayoutKind.Sequential)]
    struct Message {
        public IntPtr hwnd;
        public uint number;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int x,y;
        public uint extra;
    }
    const uint TestMessage=0x8026;
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint tid,uint msg,UIntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Message msg,IntPtr hwnd,uint lo,uint hi,uint flags);
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Drain(){
        Message msg;
        while(PeekMessageW(out msg,IntPtr.Zero,0,0,1)){}
    }
    static long Wake(bool message){
        Drain();
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset)){
            uint id=GetCurrentThreadId();
            bool sent=false;
            var signal=new Thread(new ThreadStart(delegate{
                Thread.Sleep(60);
                sent=message ? PostThreadMessageW(id,TestMessage,UIntPtr.Zero,IntPtr.Zero) : stop.Set();
            }));
            var watch=Stopwatch.StartNew();
            signal.Start();
            bool received=false;
            try{
                for(int i=0;i<10 && !received;i++){
                    Check(SaverRest26.Wait(stop),"wait failed");
                    Message msg;
                    received=message ? PeekMessageW(out msg,IntPtr.Zero,TestMessage,TestMessage,1) : stop.WaitOne(0);
                    if(!received && !message)Drain();
                }
            }finally{signal.Join();}
            long duration=watch.ElapsedMilliseconds;
            Check(sent && received,"signal consumed");
            Check(duration<950,"signal failed to interrupt one second wait");
            if(!message)Check(stop.WaitOne(0),"stop is no longer signalled");
            return duration;
        }
    }
    [STAThread] static void Main(){
        Check(!SaverRest26.Wait(null),"null event");
        var closed=new EventWaitHandle(false,EventResetMode.ManualReset);
        closed.Dispose();
        Check(!SaverRest26.Wait(closed),"closed event");
        long stopMs=Wake(false),queueMs=Wake(true);
        using(var ev=new EventWaitHandle(false,EventResetMode.ManualReset)){
            long elapsed=0;
            for(int i=0;i<5 && elapsed<900;i++){
                Drain();
                var watch=Stopwatch.StartNew();
                Check(SaverRest26.Wait(ev),"timeout wait failed");
                elapsed=watch.ElapsedMilliseconds;
            }
            Check(elapsed>=900 && elapsed<3000,"missing idle timeout");
            Console.WriteLine("PASS native wait ms: Stop={0} Message={1} Timeout={2}",stopMs,queueMs,elapsed);
        }
    }
}
