using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using P=System.IntPtr;
class TestShell {
 [DllImport("user32.dll")] static extern bool IsWindow(P h);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(P h);
 [DllImport("user32.dll")] static extern P GetParent(P h);
 [DllImport("user32.dll")] static extern P GetWindow(P h,int code);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(P h,out int pid);
 [DllImport("user32.dll")] static extern bool GetWindowRect(P h,out Rect r);
 [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(P h,int key,byte alpha,int flags);
 [DllImport("user32.dll")] static extern bool SetWindowPos(P h,P next,int x,int y,int w,int height,int flags);
 [DllImport("user32.dll")] static extern bool PostMessage(P h,uint m,P w,P l);
 [StructLayout(LayoutKind.Sequential)]struct Rect{public int x,y,r,b;}
 const int layered=0x80000;
 const int noActivate=0x08000000;
 static readonly P Z=P.Zero;
 static void Expect(bool ok,string s){if(!ok) throw new Exception(s);Console.WriteLine("PASS "+s);}
 class Window:NativeWindow,IDisposable{
    bool top;
    public Window(P owner,int ex){
        top=owner==Z;
        CreateHandle(new CreateParams{Caption="Mizube QA synthetic surface",Parent=owner,Style=(top?unchecked((int)0x80000000):0x40000000)|0x8000000,ExStyle=noActivate|0x80|ex,X=top?-24400:0,Y=top?-24400:0,Width=1536,Height=432});
        if((ex&layered)!=0&&!SetLayeredWindowAttributes(Handle,0,255,2))throw new Exception("layer setup");
        if(!SetWindowPos(Handle,Z,0,0,0,0,0x10|0x40|3))throw new Exception("show setup");
    }
    protected override void WndProc(ref Message m){if(m.Msg==0x10&&top){Application.ExitThread();return;}base.WndProc(ref m);}
    public void Dispose(){if(Handle!=Z)DestroyHandle();}
 }
 static void Mock(bool raised){
   using(var root=new Window(Z,raised?0x200000:0))
   using(var background=new Window(raised?root.Handle:Z,0))
   using(var view=new Window(root.Handle,raised?layered:0))
   using(var timer=new System.Windows.Forms.Timer{Interval=25000}){
     if(!raised)SetWindowPos(background.Handle,root.Handle,0,0,0,0,0x10|3);
     timer.Tick+=delegate{Application.ExitThread();};timer.Start();
     Console.WriteLine("{0} {1} {2}",root.Handle,background.Handle,view.Handle);
     Console.Out.Flush(); Application.Run();
   }
 }
 static readonly BindingFlags flags=BindingFlags.Public|BindingFlags.Instance|BindingFlags.NonPublic;
 static void Test(bool raised){
   var pi=new ProcessStartInfo(Application.ExecutablePath,raised?"modern":"classic"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WindowStyle=ProcessWindowStyle.Hidden};
   using(var p=Process.Start(pi)){
     var fields=p.StandardOutput.ReadLine().Split(' ');
     var root=new P(long.Parse(fields[0]));var back=new P(long.Parse(fields[1]));var icons=new P(long.Parse(fields[2]));
     foreach(P h in new[]{root,back,icons}){int pid; GetWindowThreadProcessId(h,out pid);if(pid!=p.Id)throw new Exception("Foreign handle");}
     try{
        Type desk=typeof(Host).GetNestedType("Desk",BindingFlags.NonPublic);
        var d=Activator.CreateInstance(desk,true);
        P target=raised?root:back;
        desk.GetField("prog").SetValue(d,root);
        desk.GetField("iconRoot").SetValue(d,root);
        desk.GetField("parent").SetValue(d,target);
        desk.GetField("icons").SetValue(d,icons);
        desk.GetField("backing").SetValue(d,raised?back:Z);
        Rect area; GetWindowRect(target,out area);
        Expect(area.x< -20000&&area.y< -20000,pi.Arguments+" isolated fixture");
        var rect=new Rectangle(area.x+16,area.y+12,1280,360);
        Type surface=typeof(Host).GetNestedType("Surface",BindingFlags.NonPublic);
        P h=Z;
        using(var s=(IDisposable)Activator.CreateInstance(surface,flags,null,new object[]{d,rect},null)){
           h=((NativeWindow)s).Handle;
           using(var renderer=new Renderer(h,rect.Width,rect.Height)){
             surface.GetMethod("Place").Invoke(s,new object[]{rect,true});
             int pid;GetWindowThreadProcessId(h,out pid);
             Expect(pid==Process.GetCurrentProcess().Id&&GetParent(h)==target&&IsWindowVisible(h),"cross-process placement");
             Expect((bool)desk.GetMethod("Contains").Invoke(d,new object[]{h}),"stacking");
             for(int i=0;i<120;++i)renderer.Draw(150+i/60.0,true);
             Expect((bool)surface.GetMethod("Aligned").Invoke(s,new object[]{rect}),"120 Present(1) calls, position retained");
           }
        }
        Expect(!IsWindow(h)&&IsWindow(icons)&&IsWindow(back),"release removes only our surface");
     }finally{
        if(!p.HasExited){PostMessage(root,0x10,Z,Z);p.WaitForExit(4000);}
     }
   }
 }
 [STAThread] public static int Main(string[] args){try{if(args.Length>0)Mock(args[0]=="modern");else{Test(false);Test(true);}return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
