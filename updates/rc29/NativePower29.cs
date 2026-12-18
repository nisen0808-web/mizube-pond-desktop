// CI only. Exercise the compiled DesktopPower type with the real OS entry
// points. Deliver display transitions directly to this private object only.
using System;
using System.Reflection;
using System.Runtime.InteropServices;

static class NativePower29 {
    [StructLayout(LayoutKind.Sequential)]
    struct Status {
        public byte ac,battery,remaining,saver;
        public uint seconds,full;
    }
    [DllImport("kernel32.dll")]static extern bool GetSystemPowerStatus(out Status status);
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static int Expected(){
        Status s;
        Check(GetSystemPowerStatus(out s),"native power query failed");
        return s.saver==1?30:s.ac==0?60:0;
    }
    [STAThread]static void Main(){
        var t=Assembly.LoadFrom("Mizube.exe").GetType("DesktopPower",true);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var pending=t.GetField("limitDue29",flags);
        var survey=t.GetMethod("Survey");
        var display=t.GetMethod("Display",flags);
        var cap=t.GetProperty("Limit");
        using(var p=(IDisposable)Activator.CreateInstance(t)){
            Check(!(bool)pending.GetValue(p),"initial power snapshot");
            for(int i=0;i<600;i++)survey.Invoke(p,null);
            Check((bool)pending.GetValue(p),"deferred power read");
            int expected=Expected();
            int current=(int)cap.GetValue(p,null);
            Check(current==expected && !(bool)pending.GetValue(p),"demand did not refresh");
            for(int state=0;state<2;state++){
                survey.Invoke(p,null);
                Check((bool)pending.GetValue(p),"ordinary poll");
                display.Invoke(p,new object[]{state});
                Check((bool)t.GetProperty("Changed").GetValue(p,null),"signal not observed");
                survey.Invoke(p,null);
                Check(!(bool)pending.GetValue(p) && !(bool)t.GetProperty("Changed").GetValue(p,null),"signal pending");
                Check((int)cap.GetValue(p,null)==Expected(),"signal limit");
            }
            Console.WriteLine("PASS RC29 compiled DesktopPower: 600 surveys deferred, OS cap={0}, two injected display signals refreshed",current);
        }
    }
}
