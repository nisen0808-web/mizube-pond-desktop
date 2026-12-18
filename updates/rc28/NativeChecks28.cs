using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
static class NativeChecks28 {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr CreateWindowExW(int style,string name,string caption,int ws,int x,int y,
        int w,int h,IntPtr parent,IntPtr menu,IntPtr app,IntPtr p);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    static Type host;
    static object Call(string f,object arg){
        return host.GetMethod(f,F).Invoke(null,new[]{arg});
    }
    static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
    [STAThread] static void Main(){
        host=Assembly.LoadFrom("Mizube.exe").GetType("Host",true);
        foreach(var s in new[]{"","WorkerW","Progman","SHELLDLL_DefView","Shell_TrayWnd","Shell_SecondaryTrayWnd"})
            Check(Call("TextKind28",s).ToString()=="Shell","shell "+s);
        foreach(var s in new[]{"tooltips_class32","#32768"})
            Check(Call("TextKind28",s).ToString()=="Popup","popup "+s);
        foreach(var s in new[]{"workerw","Shell_TrayWndX","App","工具窗口","x","#327680"})
            Check(Call("TextKind28",s).ToString()=="Ordinary","ordinary "+s);
        Check(Call("ReadKind28",IntPtr.Zero).ToString()=="Shell","invalid handle");
        int n=0;
        for(int i=0;i<200;i++)foreach(var name in new[]{"STATIC","BUTTON","EDIT"}){
            var h=CreateWindowExW(0,name,"",0,0,0,1,1,new IntPtr(-3),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            Check(h!=IntPtr.Zero,"private "+name);
            try{
                string original=(string)Call("Class",h);
                Check(original.Length>0 && Call("ReadKind28",h).Equals(Call("TextKind28",original)),"native class "+name);
            }finally{Check(DestroyWindow(h),"destroy");}
            Check(Call("ReadKind28",h).ToString()=="Shell","reused stale window");
            n++;
        }
        Console.WriteLine("PASS compiled app: {0} native class reads, close/recheck, popup and shell exclusions",n);
    }
}
