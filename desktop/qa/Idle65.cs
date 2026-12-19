using System;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;

public sealed unsafe partial class Renderer {
    static uint WaitSignal65(IdleSignals60 idle){
        var watch=Stopwatch.StartNew();
        while(watch.ElapsedMilliseconds<1000){
            uint v=idle.Wait(.2);
            if(v!=IdleSignals60.Messages)return v;
            Application.DoEvents();
        }
        throw new TimeoutException("Message storm");
    }
    internal static void TestIdle65(){
        string key=@"Local\Mizube.Test."+Guid.NewGuid().ToString("N");
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var idle=new IdleSignals60(key,stop,menu))
        using(var desktop=new SaverLease(key)){
            Require37(idle.Ready && desktop.TryDrawing(),"idle listener");
            using(var other=new IdleSignals60(key,stop,menu))Require37(!other.Ready,"duplicate listener fallback");
            for(int i=0;i<1000;i++){
                using(var saver=new SaverLease(key)){
                    Require37(saver.TrySaver() && WaitSignal65(idle)==IdleSignals60.Notice,"enter");
                    Require37(!desktop.TryDrawing() && !saver.DrawingPresent(),"yield");
                }
                Require37(WaitSignal65(idle)==IdleSignals60.Notice && desktop.TryDrawing(),"exit");
            }
            using(var saver=new SaverLease(key))Require37(saver.TrySaver(),"brief visit");
            Require37(idle.Changed() && !idle.Changed() && desktop.TryDrawing(),"coalesced notices");
            menu.Set();
            Require37(WaitSignal65(idle)==IdleSignals60.Menu && !menu.WaitOne(0),"one tray signal");
            stop.Set();
            Require37(WaitSignal65(idle)==IdleSignals60.Stop && stop.WaitOne(0),"manual reset stop");
        }
        var burst=new Switches62();
        Require37(burst.Interrupted(1,false)==2 && burst.Interrupted(1.5,false)==3.5 &&
            burst.Interrupted(3,false)==4 && burst.Interrupted(4,false)==4 &&
            burst.Interrupted(6,true)==6.25,"bounded interruption");
        Require37(burst.Cancelled(1)==6 && burst.Cancelled(7)==17 && burst.Cancelled(18)==38 &&
            burst.Cancelled(40)==60 && burst.Cancelled(90)==95,"decode backoff");
        burst.Reset();
        Require37(burst.Cancelled(91)==96,"reset after success");
        Console.WriteLine("PASS RC60-62 1000 enter/exit handshakes, no double drawing, coalesced notices, stop/menu, bounded grace and decode backoff");
    }
}
