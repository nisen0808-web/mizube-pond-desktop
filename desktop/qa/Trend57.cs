using System;

public sealed unsafe partial class Renderer {
    static void CheckTrend57(bool ok,string label){
        if(!ok)throw new InvalidOperationException("RC50 "+label);
    }
    internal static void TestTrend57(){
        const long m=1L<<20;
        int[] mb={512,562,612,612,662,712,712,762,812,812,862,912,912};
        var g=new Growth45();
        for(int i=0;i<mb.Length;i++){
            double now=i*30;
            g.Add(now,-1,mb[i]*m,0,0);
            CheckTrend57(g.Level(now)==(i<8?0:2),"staircase "+i);
        }
        g.Add(390,-1,908*m,0,0);
        CheckTrend57(g.Level(390)==2,"brief dip");
        g.Add(420,-1,912*m,0,0);
        CheckTrend57(g.Level(420)==0,"plateau release");
        for(int i=1;i<=3;i++)g.Add(420+30*i,0,(912+90*i)*m,0,0);
        CheckTrend57(g.Level(510)==1,"fresh escalation");
        g.Add(540,0,1000*m,0,0);
        CheckTrend57(g.Level(540)==0,"large drop");
        // A large step and repeatedly revisited highs must not build credit.
        var series=new Growth45.Series(256*m);
        series.Add(0);
        for(int i=0;i<2880;i++)
            CheckTrend57(series.Add((800+i%10)*m)==0,"oscillating high");
        series.Add(-1);
        for(int i=0;i<=2048;i++){
            long value=512*m+i*(m/8);
            CheckTrend57(series.Add(value)==(i==2048?2:0),"slow growth");
        }
        // The sampler runs every 30 s. Simulate seven days of stable noise.
        for(int i=0;i<20160;i++){
            double now=600+30*i;
            g.Add(now,(400+i%23)*m,(700+i%11)*m,580+i%9,22+i%3);
            CheckTrend57(g.Level(now)==0,"stable week");
        }
        g=new Growth45();
        for(int i=0;i<=6;i++)g.Add(30*i,-1,-1,50*i,0);
        CheckTrend57(g.Level(180)==2 && g.Level(255)==0,"75s expiration");
        g.Add(255,-1,-1,400,0);
        CheckTrend57(g.Level(255)==0,"stale sample restart");
        for(int i=1;i<=6;i++)g.Add(255+30*i,-1,-1,400,3*i);
        CheckTrend57(g.Level(435)==2,"thread escalation");
        g.Add(465,-1,-1,400,-1);
        CheckTrend57(g.Level(465)==0,"missing metric");
        Console.WriteLine("PASS RC50 simulated 512 to 912 MiB staircase, plateau, dip, recovery, 7-day noise, expiry and missing data");
    }
}
