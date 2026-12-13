using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
class Assertions {
    const BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    const BindingFlags stat=BindingFlags.Static|BindingFlags.NonPublic;
    static void Check(double hz,int cap,bool software,int expectedSync,double expectedFps,string policy="Cadence"){
        var args=new object[]{hz,cap,software,0};
        double step=(double)typeof(Host).GetMethod(policy,stat).Invoke(null,args);
        int sync=(int)args[3];
        Console.WriteLine("refresh={0} cap={1} sw={2} sync={3} dt={4:F5} ms fps={5:F3}",hz,cap,software,sync,step*1000,1.0/step);
        if(sync!=expectedSync||Math.Abs(1.0/step-expectedFps)>.001)throw new Exception("failed");
    }
    static void CheckTiming(){
        var rate=typeof(Host).Assembly.GetType("DisplayTiming");
        var fraction=rate.GetMethod("Fraction",stat);
        string target=@"\\.\DISPLAY2";
        foreach(uint n in new uint[]{60000,120000}){
            double result=(double)fraction.Invoke(null,new object[]{target,target.ToLowerInvariant(),n,1001u});
            Check(result,120,false,1,n/1001.0);
        }
        if((double)fraction.Invoke(null,new object[]{target,@"\\.\DISPLAY1",60000u,1001u})!=0 ||
           (double)fraction.Invoke(null,new object[]{target,target,60000u,0u})!=0)
            throw new Exception("display path mismatch");
        foreach(Screen s in Screen.AllScreens) {
            int mode=(int)typeof(Host).GetMethod("Hz",stat).Invoke(null,new object[]{s.DeviceName});
            double active=(double)rate.GetMethod("PathRate").Invoke(null,new object[]{s.DeviceName,mode});
            Console.WriteLine("GDI {0} mode={1} path={2:0.######} Hz",s.DeviceName,mode,active);
        }
        var train=typeof(Host).GetMethod("TrainCap",stat);
        for(int i=0;i<4;i++)foreach(int limit in new int[]{0,30,60,120,144,240}){
            double start=i*75,end=start+(i<2?16:6);
            foreach(double time in new[]{start-1,start,start+.2,end-.1,end+1,end+2,end+4}){
                int expected=time<=end+1?limit:Math.Min(limit==0?240:limit,time<end+3?120:60);
                int actual=(int)train.Invoke(null,new object[]{time,limit});
                if(actual!=expected)throw new Exception("train cap");
            }
        }
        Console.WriteLine("PASS fractional paths and 168 adaptive boundaries");
    }
    static void RunnerRate(Type runner,bool preview,bool even,bool adaptive,double time,double wanted){
        using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{preview,null,null},null)){
            runner.GetField("refresh",any).SetValue(run,144.0);
            runner.GetField("adaptive",any).SetValue(run,adaptive);
            runner.GetField("evenCadence",any).SetValue(run,even);
            runner.GetField("position",any).SetValue(run,time);
            runner.GetField("paused",any).SetValue(run,true);
            var inputs=new object[]{0.0,0};
            double period=(double)runner.GetMethod("FramePeriod",any).Invoke(run,inputs);
            if(Math.Abs(1/period-wanted)>.001 || (int)inputs[1]==0)throw new Exception("Runner rate");
            runner.GetField("secondary",any).SetValue(run,true);
            double mixed=(double)runner.GetMethod("FramePeriod",any).Invoke(run,inputs);
            if(period!=mixed || (int)inputs[1]!=0)throw new Exception("Secondary clock");
        }
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{true,null,null},null)){
            int cap=(int)runner.GetField("cap",any).GetValue(run);
            var choices=(int[])typeof(Host).GetField("Rates",stat).GetValue(null);
            Console.WriteLine("cap={0} options={1}",cap,string.Join(",",choices));
            if(cap!=120||choices.Length!=((Array)runner.GetField("rateItems",any).GetValue(run)).Length) throw new Exception("tray");
        }
        Check(60,120,false,1,60); Check(119.88,120,false,1,119.88);Check(120,120,false,1,120);
        Check(120.001,120,false,1,120);Check(240.01,60,false,4,60);Check(144,120,false,2,72); Check(144,120,false,1,120,"FixedCadence");
        Check(165,120,false,2,82.5); Check(170,120,false,2,85); Check(180,120,false,2,90);
        Check(240,120,false,2,120); Check(239.98,120,false,2,119.99);Check(240,0,false,1,240);
        Check(120,0,true,4,30); Check(120,60,false,2,60); Check(144,144,false,1,144);
        Check(240,240,false,1,240); Check(240,120,true,8,30);
        CheckTiming();
        RunnerRate(runner,false,true,false,35,72);
        RunnerRate(runner,false,false,false,35,120);
        RunnerRate(runner,false,true,true,35,48);
        RunnerRate(runner,false,true,true,77,72);
        RunnerRate(runner,true,true,true,35,120);
        Console.WriteLine("PASS desktop / preview policy selection");
        if(args.Length>0 && args[0]=="--headless")return;
        double current=(double)typeof(Host).GetMethod("RefreshRate",stat).Invoke(null,new object[]{Screen.PrimaryScreen}); Console.WriteLine("current={0}",current);
        using(var panel=new Panel()){
            panel.Size=new Size(7680,2160);
            using(var r=new Renderer(panel.Handle,panel.Width,panel.Height)){
                foreach(int sync in new int[]{1,2,4}){
                    typeof(Renderer).GetField("SyncInterval",any).SetValue(r,sync);
                    for(int i=0;i<10;i++)r.Draw(8+i/120.0,true);
                    Console.WriteLine("Present({0}) 10 frames ok",sync);
                }
            }
        }
    }
}
