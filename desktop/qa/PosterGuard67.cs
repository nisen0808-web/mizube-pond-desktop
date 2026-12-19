using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

static class PosterGuard67 {
    // Graphics.FromImage uses a color key when releasing an emulated HDC.
    // A memory DC with a selected DIB exercises the actual Win32 paint path.
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr h,int[] header,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr h,IntPtr bitmap);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")]static extern bool GdiFlush();
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance;
    static void Verify(bool ok,string message){if(!ok)throw new Exception(message);}
    [STAThread] static int Main(){
        try{Run();return 0;}
        catch(Exception e){
            for(;e!=null;e=e.InnerException)Console.Error.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);
            return 1;
        }
    }
    static void Run(){
        var a=Assembly.LoadFrom(Path.GetFullPath("Mizube.exe"));
        var host=a.GetType("Host",true);
        var check=host.GetMethod("CheckApps67",F);
        var defer=host.GetMethod("Defer54",F);
        var limited=host.GetMethod("Protection67",F);
        for(int i=0;i<16;i++){
            bool pause=(i&1)!=0,after=(i&2)!=0,started=(i&4)!=0,live=(i&8)!=0;
            bool partial=(bool)check.Invoke(null,new object[]{pause,after,started,live});
            Verify(partial==(pause && (after || !started || !live)),"application gate");
            Verify((bool)defer.Invoke(null,new object[]{true,partial,false}),"full coverage");
            Verify((bool)defer.Invoke(null,new object[]{false,partial,true})==partial,"partial coverage");
            Verify(!(bool)defer.Invoke(null,new object[]{false,partial,false}),"clear");
            Verify((bool)limited.Invoke(null,new object[]{pause?30:0,after,started})==(pause||after||started),"thermal limit");
        }
        var runner=host.GetNestedType("Runner",F);
        using(var instance=(IDisposable)Activator.CreateInstance(runner,F,null,new object[]{false,null,null},null)){
            var observe=runner.GetMethod("ObserveHandles67",F);
            Func<double,int,bool> ok=(time,n)=>(bool)observe.Invoke(instance,new object[]{time,n});
            Verify(ok(0,450) && ok(1,1169) && !ok(2,1170),"threshold");
            Verify(!ok(121,450) && !ok(122,450) && !ok(137,900) && !ok(257,810) && !ok(271,450) && ok(272,460),"growth and cooldown");
            Verify(!ok(273,-1) && !ok(302,461) && !ok(303,461) && ok(318,462),"read error recovery");
            Verify(!ok(320,1170) && !ok(440,1400),"unmoved baseline");
            var hold=runner.GetMethod("HoldForWindows",F);
            runner.GetField("windowPaused",F).SetValue(instance,true);
            Verify((bool)hold.Invoke(instance,new object[]{10.0,false,false}) &&
                   (bool)hold.Invoke(instance,new object[]{10.17,false,false}) &&
                  !(bool)hold.Invoke(instance,new object[]{10.19,false,false}),"clear confirmation");
            Verify(runner.GetField("renderer",F).GetValue(instance)==null,"unexpected renderer");
        }
        Console.WriteLine("PASS RC67 sign-in and restoration policies, 180ms clear gate, thermal limits and handle cooldown");
        var paint=a.GetType("Poster67",true).GetMethod("Paint",F);
        const int w=7680,h=2160;
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bits;
        var b=CreateDIBSection(dc,new[]{40,w,-h,1+(24<<16),0,w*h*3,0,0,0,0},0,out bits,IntPtr.Zero,0);
        Verify(dc!=IntPtr.Zero && b!=IntPtr.Zero && bits!=IntPtr.Zero,"offscreen target");
        IntPtr old=SelectObject(dc,b);
        try{
            var box=new Rectangle(0,0,w,h);
            using(var g=Graphics.FromHdc(dc)){
                Verify(!(bool)paint.Invoke(null,new object[]{g,new Rectangle(0,0,512,144)}),"thumbnail size");
                Verify((bool)paint.Invoke(null,new object[]{g,box}),"native paint");
            }
            Verify(GdiFlush(),"flush");
                using(var data=a.GetManifestResourceStream("Poster67.bgr")){
                    Verify(data!=null && data.Length==w*h*3,"image size");
                    int min=255,max=0;
                    var expected=new byte[w*3];var actual=new byte[w*3];
                    for(int y=0;y<h;y++){
                        Verify(data.Read(expected,0,w*3)==w*3,"resource length");
                        Marshal.Copy(IntPtr.Add(bits,y*w*3),actual,0,w*3);
                        for(int x=0;x<actual.Length;x++){
                            if(expected[x]!=actual[x])throw new Exception("pixel mismatch at row "+y+" index "+x+" RGB "+BitConverter.ToString(expected,x/3*3,3)+" vs "+BitConverter.ToString(actual,x/3*3,3));
                            min=Math.Min(min,actual[x]);max=Math.Max(max,actual[x]);
                        }
                    }
                    Verify(max-min>=128,"empty surface");
                }
        }finally{SelectObject(dc,old);DeleteObject(b);DeleteDC(dc);}
        Console.WriteLine("PASS RC67 16588800 poster pixels match top-down BGR resource; thumbnail path unchanged");
    }
}
