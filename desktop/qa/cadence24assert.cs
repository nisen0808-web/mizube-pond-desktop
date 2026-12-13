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

        // Compare against every animated pose, independently of the policy's
        // window math. Check all three railway laps within the meadow cycle.
        int shaking=0,rising=0;
        for(int frame=0;frame<Renderer.MeadowPeriod*120;frame++){
            double t=frame/120.0;
            var p=Renderer.SchnauzerAt(t);
            if(p.shake<=0 && p.transfer<=0 && p.fore<=0 && p.rear<=0)continue;
            if(p.response==1)shaking++;else rising++;
            if((int)train.Invoke(null,new object[]{t,240})!=240)
                throw new Exception("Throttled active pose at "+t);
        }
        if(shaking==0 || rising==0)throw new Exception("Missing shake or rise");
        foreach(double t in new[]{213d,393,682,827,393+900,827-900}){
            foreach(int limit in new[]{0,30,60,120,144,240})
                if((int)train.Invoke(null,new object[]{t,limit})!=limit)
                    throw new Exception("Motion cap mismatch at "+t);
        }
        foreach(double t in new[]{97d,129,418,539,698,841})
            if((int)train.Invoke(null,new object[]{t,240})!=60)
                throw new Exception("Idle throttle at "+t);
        Console.WriteLine("PASS motion caps, {0} head-shake and {1} active rise/settle poses",shaking,rising);
    }
    static void RunnerRate(Type runner,bool preview,bool even,bool adaptive,double time,double wanted,int cap=120){
        using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{preview,null,null},null)){
            runner.GetField("refresh",any).SetValue(run,144.0);
            var type=typeof(Host).Assembly.GetType("DesktopPreferences");
            var settings=Activator.CreateInstance(type,true);
            type.GetField("Cap").SetValue(settings,cap);
            type.GetField("EvenCadence").SetValue(settings,even);
            type.GetField("Adaptive").SetValue(settings,adaptive);
            runner.GetMethod("ApplyPreferences",any).Invoke(run,new object[]{settings});
            if((int)runner.GetField("cap",any).GetValue(run)!=cap ||
               (bool)runner.GetField("evenCadence",any).GetValue(run)!=even)
                throw new Exception("Pacing preferences ignored");
            runner.GetField("position",any).SetValue(run,time);
            runner.GetField("paused",any).SetValue(run,true);
            var inputs=new object[]{0.0,0};
            double period=(double)runner.GetMethod("FramePeriod",any).Invoke(run,inputs);
            if(Math.Abs(1/period-wanted)>.001 || (int)inputs[1]==0)throw new Exception("Runner rate");
            int primarySync=(int)inputs[1];
            runner.GetField("secondary",any).SetValue(run,true);
            inputs[1]=0;
            double mixed=(double)runner.GetMethod("FramePeriod",any).Invoke(run,inputs);
            if(period!=mixed || (int)inputs[1]!=primarySync)throw new Exception("Secondary clock");
        }
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{true,null,null},null)){
            int cap=(int)runner.GetField("cap",any).GetValue(run);
            var choices=(int[])typeof(Host).GetField("Rates",stat).GetValue(null);
            var preferences=typeof(Host).Assembly.GetType("DesktopPreferences");
            if(!Object.ReferenceEquals(choices,preferences.GetField("Rates",stat).GetValue(null)))
                throw new Exception("Different tray and preference rate choices");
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
        RunnerRate(runner,false,true,true,393,144,144);
        RunnerRate(runner,false,true,true,827,144,144);
        RunnerRate(runner,true,true,true,35,72);
        RunnerRate(runner,true,false,true,35,120);
        RunnerRate(runner,true,true,false,35,48,60);
        RunnerRate(runner,true,true,false,35,144,0);
        Console.WriteLine("PASS desktop / preview preferences and matching sync divisors for both outputs");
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
