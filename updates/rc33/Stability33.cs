using System;
static class Stability33 {
    static void Check(bool b,string name){if(!b)throw new Exception(name);}
    static int Sim(bool old,bool overloaded){
        var a=new LoadGuard();var b=new OldGuard();
        int attempts=0;double t=1;
        int last=0;
        while(t<86401){
            int cap=old?b.Limit(t):a.Limit(t);
            if(cap==0 && last!=0)attempts++;
            last=cap;
            double target=1.0/(cap==0?120:cap);
            // An overloaded interval can deliver only 60 of 120 required frames.
            t+=overloaded?Math.Max(target,1.0/60):target;
            if(old)b.Submitted(t,target);else a.Submitted(t,target);
            Check(cap!=30 && (overloaded || cap==0),"unnecessary throttle");
        }
        return attempts;
    }
    static void Main(){
        var g=new LoadGuard();double t=1;
        foreach(int duration in new int[]{20,40,80,80}){
            int n=0;
            while(g.Limit(t)==0 && ++n<200)g.Submitted(t+=1.0/60,1.0/120);
            Check(g.Limit(t)==60 && g.Limit(t+duration-.02)==60 && g.Limit(t+duration+.01)==0,"retry tier "+duration);
            while(g.Limit(t)!=0)g.Submitted(t+=1.0/60,1.0/60);
        }
        for(int i=0;i<1200;i++)g.Submitted(t+=1.0/120,1.0/120);
        for(int i=0;i<150;i++)g.Submitted(t+=1.0/60,1.0/120);
        Check(g.Limit(t)==60 && g.Limit(t+21)==0,"healthy interval");
        g.Reset();Check(g.Limit(t)==0,"pause reset");
        int before=Sim(true,true),after=Sim(false,true);
        Check(after>0 && after<before && Sim(false,false)==0,"24 hour overload trace");
        Console.WriteLine("PASS RC33 24h simulated sustained 60/120 fps: retry attempts before={0} after={1}; healthy 120 fps throttles=0",before,after);
    }
}
