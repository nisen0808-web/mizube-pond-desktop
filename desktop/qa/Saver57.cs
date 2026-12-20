using System;
using System.Drawing;

public sealed unsafe partial class Renderer {
    internal static void TestSaver57(){
        Size wide=new Size(7680,2160);
        if(!Host.NativeSaver52(wide) || !Host.TiledSaver52(wide,false,false) ||
           !Host.TiledSaver52(wide,true,false) || Host.TiledSaver52(wide,false,true) ||
           Host.TiledSaver52(wide,true,true) || Host.TiledSaver52(new Size(3840,1080),true,false) ||
           Host.NativeSaver52(new Size(7679,2160)) || Host.NativeSaver52(new Size(7680,2161)) ||
           Host.TiledSaver52(new Size(3840,1080),false,false))
            throw new Exception("Wrong saver texture policy");
        var idle=new Host.SaverIdle53();
        if(idle.Sample(1)!=0 || idle.Sample(2)!=1 || idle.ReleaseDue(3,true) ||
           idle.Delay(3,true)!=30 || idle.Delay(3,false)!=.5 || idle.ReleaseDue(32.9,true) ||
           idle.ReleaseDue(32.95,false) || idle.Sample(33)!=1 || idle.Sample(34)!=2)
            throw new Exception("Short hidden pause or animation clock");
        if(idle.ReleaseDue(35,true) || idle.ReleaseDue(64.75,true) ||
           idle.Delay(64.75,true)!=.25 || !idle.ReleaseDue(65,true) ||
           idle.ReleaseDue(3600,true) || idle.Delay(3600,true)!=30 ||
           idle.ReleaseDue(3601,false) || idle.Sample(3612)!=2)
            throw new Exception("Continuous hidden timeout, duplicate release or clock jump");
        int wakes=0,releases=0;
        for(double now=4000;now<7600;now+=idle.Delay(now,true)){
            if(idle.ReleaseDue(now,true))releases++;
            if(++wakes>120)throw new Exception("Too many idle deadlines");
        }
        if(wakes!=120 || releases!=1)throw new Exception("Hidden fallback cadence");
        var work=new Host.SaverWork53();
        for(int i=0;i<1000;i++){
            int old,other;
            if(!work.Start(out old) || !work.Current(old))throw new Exception("Worker reservation");
            work.Cancel();
            if(work.Current(old) || work.Start(out other))throw new Exception("Stale worker admitted");
            work.Finish();
            if(!work.Start(out other) || !work.Current(other) || work.Current(old))
                throw new Exception("Worker generation lost");
            work.Finish();
        }
        Console.WriteLine("PASS RC52/53 saver texture policy, 30s release, frozen playback, 120 simulated timer deadlines/hour, 1000 stale worker rejections");
    }
}
