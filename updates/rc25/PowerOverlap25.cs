using System;
using System.Runtime.Serialization;

// Exercise the existing branch's Display/Session/Notify methods, without
// registering an HWND, reading the machine's state or changing any setting.
// The public reference source is RC18. Rebuild with RC24 when available.
static class PowerOverlap25 {
    static readonly int[][] orders = {
        new[]{0,1,2}, new[]{0,2,1}, new[]{1,0,2},
        new[]{1,2,0}, new[]{2,0,1}, new[]{2,1,0}
    };
    static int schedules;
    static void Edge(DesktopPower p,int reason,bool on){
        if(reason==0)p.Display(on?0:1);
        if(reason==1)p.Session(on?7:8);
        if(reason==2)p.Session(on?4:3);
    }
    static void Check(bool condition){
        if(!condition)throw new Exception("overlapping blockers failed: schedule "+schedules);
    }
    static void Main(){
        foreach(var enter in orders)foreach(var leave in orders){
            // Constructor registers Win32 notifications. Isolate only the
            // message state transitions, which start with zeroed booleans.
            var p=(DesktopPower)FormatterServices.GetUninitializedObject(typeof(DesktopPower));
            GC.SuppressFinalize(p);
            double until=0;
            int edges=0;
            p.OnSuspend=delegate {edges++;until=0;};
            for(int i=0;i<3;i++){
                Edge(p,enter[i],true);
                Check(!DetachedSleep25.Due(ref until,3+i,30,true,p.Hidden));
                Check(p.Hidden && edges==1 && until==33);
            }
            for(int i=0;i<2;i++){
                Edge(p,leave[i],false);
                Check(!DetachedSleep25.Due(ref until,25+i,30,true,p.Hidden));
                Check(p.Hidden && until==33 && edges==1);
            }
            Check(DetachedSleep25.Due(ref until,33,30,true,p.Hidden));
            Edge(p,leave[2],false);
            Check(!p.Hidden);
            // Visible and hidden again before the next idle iteration.
            Edge(p,enter[0],true);
            Check(edges==2 && until==0);
            Check(!DetachedSleep25.Due(ref until,35,30,true,p.Hidden) && until==65);
            Edge(p,enter[0],false);
            Check(!DetachedSleep25.Due(ref until,65,30,true,p.Hidden) && until==0);
            schedules++;
        }
        Console.WriteLine("PASS display / lock / session orderings: "+schedules);
    }
}
