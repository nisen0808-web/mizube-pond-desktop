// Uses the real compiled Runner.Step and SaverLease with a private session name.
// Power state is injected. Never start the tray, Explorer surface or full saver.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Runtime.Serialization;
static class HostSmoke26 {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static Assembly asm;
    static IDisposable New(string name,params object[] args){
        return (IDisposable)Activator.CreateInstance(asm.GetType(name,true),F,null,args,null);
    }
    static object Get(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
    static void Set(object o,string n,object v){o.GetType().GetField(n,F).SetValue(o,v);}
    static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,F).Invoke(o,args);}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    [STAThread] static void Main(){
        asm=Assembly.LoadFrom("Mizube.exe");
        string key=@"Local\Mizube.Idle26."+Guid.NewGuid().ToString("N");
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var run=New("Host+Runner",false,stop,menu))
        using(var desk=New("SaverLease",key)){
            // The uninitialized test instance owns NO window or registrations.
            // No native call uses this placeholder token. Do not dispose it.
            object p=FormatterServices.GetUninitializedObject(asm.GetType("DesktopPower",true));
            GC.SuppressFinalize(p);
            Set(p,"registered",true);Set(p,"displayToken",new IntPtr(1));
            try{
                Set(run,"power",p);Set(run,"desktopLease",desk);
                Check((bool)Call(desk,"TryDrawing"),"drawing");
                Call(p,"Display",0);
                using(var saver=New("SaverLease",key)){
                    Check((bool)Call(saver,"TrySaver"),"saver");
                    var sw=Stopwatch.StartNew();
                    Call(run,"Step");
                    long elapsed=sw.ElapsedMilliseconds;
                    Check((bool)Get(run,"yielding") && (bool)Get(run,"saverMayRest26") &&
                          !(bool)Call(saver,"DrawingPresent"),"saver handoff");
                    Check(Get(run,"renderer")==null && Get(run,"layer")==null,"created scene");
                    Set(run,"leasePoll",Double.MaxValue);
                    Call(p,"Display",1);
                    Call(run,"Step");
                    Check((double)Get(run,"leasePoll")<Double.MaxValue,"wake did not recheck lease");
                    Check((bool)Get(run,"yielding"),"premature reattachment");
                    Console.WriteLine("PASS real Runner.Step: yielded, hidden wait ms="+elapsed+", wake without drawing");
                }
                Call(p,"Display",0);
                Call(run,"Step");
                Check(!(bool)Get(run,"yielding") && (bool)Call(desk,"DrawingPresent"),"return");
                Check(Get(run,"renderer")==null && Get(run,"layer")==null,"restored while dark");
                Console.WriteLine("PASS real lease return while dark, no render surface");
            }finally{
                Set(run,"power",null);
                Set(run,"desktopLease",null);
            }
        }
    }
}
