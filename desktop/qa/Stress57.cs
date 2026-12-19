using System;
public sealed unsafe partial class Renderer {
    static bool Is120Hz57(double hz){return hz>=119.5 && hz<=120.5;}
    static void TestStress57(){
        Require37(Is120Hz57(119.88) && Is120Hz57(120) && !Is120Hz57(60)
                 && !Is120Hz57(0) && !Is120Hz57(144),"refresh gate");
        int i=5;
        foreach(string phase in new[]{"visibility","resize","attach","refill","load"}){
            using(var monitor=new FrameWatch38()){
                monitor.Begin(i++);
                monitor.SimulateDelay51(4.99);
                Require37(monitor.Count==0,"premature alarm");
                monitor.SimulateDelay51(5);monitor.SimulateDelay51(9);
                monitor.End();monitor.Begin();monitor.End();
                Require37(monitor.Count==1 && monitor.Detail.Contains("-"+phase+"-"),"phase "+phase);
            }
        }
        Console.WriteLine("PASS RC51 five simulated operation stalls, attribution and deduplication");
        for(int j=0;j<10000;j++){
            Require37(Host.Defer54(true,false,false) && Host.Defer54(false,true,true)
                && !Host.Defer54(false,false,true) && !Host.Defer54(false,true,false),"saver resume gate");
        }
        Console.WriteLine("PASS RC54 deferred return policy full, partial, unblocked, opt-out");
        var g=new LoadGuard();double t=0;
        for(int n=0;n<15000;n++){
            for(int j=0;j<210;j++)g.Submitted(t+=.010,1.0/120);
            Require37(g.Effective55(t)==0,"single moderate window");
            for(int j=0;j<210;j++)g.Submitted(t+=.010,1.0/120);
            Require37(g.Effective55(t)==60,"sustained misses");
            for(int j=0;j<70;j++)g.Submitted(t+=1.0/30,1.0/60);
            Require37(g.Effective55(t)==30 && g.Effective55(t+21)==60 &&
                      g.Effective55(t+25)==0,"stepped recovery");
            t+=30;g.Reset();
        }
        Console.WriteLine("PASS RC55 15000 simulated load cycles, 120/60/30 and staged recovery, 119.88 Hz gate");
    }
}
