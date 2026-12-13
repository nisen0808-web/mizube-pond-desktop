using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
class Assertions {
    const BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    const BindingFlags stat=BindingFlags.Static|BindingFlags.NonPublic;
    static void Check(double hz,int cap,bool software,int expectedSync,double expectedFps){
        var args=new object[]{hz,cap,software,0};
        double step=(double)typeof(Host).GetMethod("Cadence",stat).Invoke(null,args);
        int sync=(int)args[3];
        Console.WriteLine("refresh={0} cap={1} sw={2} sync={3} dt={4:F5} ms fps={5:F3}",hz,cap,software,sync,step*1000,1.0/step);
        if(sync!=expectedSync||Math.Abs(1.0/step-expectedFps)>.001)throw new Exception("failed");
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        using(var run=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{true,null,null},null)){
            int cap=(int)runner.GetField("cap",any).GetValue(run);
            var choices=(int[])typeof(Host).GetField("Rates",stat).GetValue(null);
            Console.WriteLine("cap={0} options={1}",cap,string.Join(",",choices));
            if(cap!=120||choices.Length!=((Array)runner.GetField("rateItems",any).GetValue(run)).Length) throw new Exception("tray");
        }
        Check(60,120,false,1,60); Check(119.88,120,false,1,119.88);Check(120,120,false,1,120); Check(144,120,false,1,120); Check(240,120,false,2,120); Check(239.98,120,false,2,119.99);Check(240,0,false,1,240);Check(120,0,true,4,30); Check(120,60,false,2,60); Check(144,144,false,1,144); Check(240,240,false,1,240); 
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
