using System;
using System.Threading;

public sealed unsafe partial class Renderer {
    static void CheckResource65(bool ok,string label){
        if(!ok)throw new InvalidOperationException("RC65 "+label);
    }
    internal static void TestResource65(){
        const long unit=1L<<20;
        // Same 12-minute interval, same endpoints, different allocation paths.
        for(int mode=0;mode<6;mode++){
            var trend=new Growth45();
            long value=512;
            for(int i=0;i<=24;i++){
                if(i!=0){
                    if(mode==0)value+=12;
                    else if(mode==1 || mode==5)value+=(i%2==1?64:-40);
                    else if(mode==2)value+=(i%2==1?64:-64);
                    else if(mode==3)value=1024+(i%9);
                    else value=800;
                }
                double t=i*30;
                trend.Add(t,-1,mode==5 && i==12?-1:value*unit,50,4);
                if(mode>=2)CheckResource65(trend.Level(t)==0,"spurious trend "+mode+" at "+i);
            }
            if(mode<=1){
                CheckResource65(value==800 && trend.Level(720)==2,"512-800 MiB trace "+mode);
                for(int i=1;i<=3;i++)trend.Add(720+30*i,-1,value*unit,50,4);
                CheckResource65(trend.Level(810)==0,"high plateau must clear");
            }
        }
        var channels=new Growth45();
        for(int i=0;i<=6;i++)channels.AddVideo59(30*i,90*i*unit);
        channels.AddProcess59(240,200*unit,50,10);
        CheckResource65(channels.Level(240)==2 && channels.Level(255)==0,"GPU expiry independent of RAM");
        for(int i=1;i<=6;i++)channels.AddProcess59(240+30*i,(200+90*i)*unit,50,10);
        channels.AddVideo59(450,-1);
        CheckResource65(channels.Level(450)==2 && channels.Level(495)==0,"RAM expiry independent of GPU");
        Console.WriteLine("PASS RC58 12min 512-800 MiB linear and +64/-40 traces, stable oscillation, jumps, plateau, missing sample");

        var budget=new Budget36();
        int calls=0,id;
        using(var proc=System.Diagnostics.Process.GetCurrentProcess())id=proc.Id;
        using(var entered=new ManualResetEvent(false))
        using(var release=new ManualResetEvent(false)){
            long a,b;
            GpuMemorySample.Fake39=delegate(int pid,out long d,out long s){
                d=s=0;
                if(pid!=id)return false;
                Interlocked.Increment(ref calls);
                entered.Set();
                return release.WaitOne(15000);
            };
            try{
                // Evict a previous sample if this smoke host already rendered.
                GpuMemorySample.TryRead(int.MaxValue,out a,out b);
                budget.ForcePoll59();
                CheckResource65(entered.WaitOne(3000),"injected video reader not called");
                for(int i=1;i<=12;i++){
                    CheckResource65(SpinWait.SpinUntil(delegate{return Budget36.ProcessDone59;},2000),"process timeout");
                    CheckResource65(budget.samples59==i && !Budget36.VideoDone59,"lost process sample "+i);
                    CheckResource65(!GpuMemorySample.ForLog59(id,out a,out b) && a==-1 && b==-1,"stale log values");
                    if(i<12)budget.ForcePoll59();
                }
                CheckResource65(calls==1,"driver query piled up");
            }finally{
                release.Set();
                bool finished=SpinWait.SpinUntil(delegate{return Budget36.VideoDone59;},3000);
                GpuMemorySample.Fake39=null;
                CheckResource65(finished,"video worker failed to drain");
            }
        }
        Console.WriteLine("PASS RC59 one blocked synthetic GPU query, 12 independent real process samples, no stale diagnostic data, worker drained");
    }
}
