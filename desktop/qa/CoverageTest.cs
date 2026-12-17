// CPU only. Run beside Mizube.exe. No real windows or desktop settings are used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;

class CoverageTest {
    static T Bind<T>(string name) where T:class {
        var m=typeof(Host).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);
        return (T)(object)Delegate.CreateDelegate(typeof(T),m);
    }
    static readonly Action<List<Rectangle>,Rectangle> Cut=Bind<Action<List<Rectangle>,Rectangle>>("SubtractFrame");
    static readonly Func<List<Rectangle>,Rectangle,bool> Hits=Bind<Func<List<Rectangle>,Rectangle,bool>>("IntersectsVisible");
    static readonly Func<int,bool,bool> Opaque=Bind<Func<int,bool,bool>>("OpaqueCandidate");
    static readonly Func<int,Rectangle,Size,bool> Shape=Bind<Func<int,Rectangle,Size,bool>>("RectangularWindow");
    static readonly Func<string,bool> Shell=Bind<Func<string,bool>>("DesktopOrShell");
    static void Check(bool pass,string name){
        if(!pass)throw new Exception("Coverage: "+name);
    }
    static bool Covered(Rectangle screen,params Rectangle[] tiles){
        var visible=new List<Rectangle>{screen};
        foreach(var tile in tiles)if(Hits(visible,tile))Cut(visible,tile);
        return visible.Count==0;
    }
    static void CheckExposure(Rectangle area){
        var mostly=Bind<Func<List<Rectangle>,Rectangle,bool>>("MostlyCovered");
        foreach(int gap in new[]{0,1,8,64,384,385,768,3840}){
            var visible=new List<Rectangle>{area};
            Cut(visible,new Rectangle(area.Left,area.Top,3840,area.Height));
            Cut(visible,new Rectangle(area.Left+3840+gap,area.Top,3840,area.Height));
            Check((visible.Count==0)==(gap==0),"pause for zero gap only");
            Check(mostly(visible,area)==(gap>0 && gap<=384),"95% threshold at "+gap+" columns");
        }
        // Two visible strips must be counted together, ignoring duplicates.
        var parts=new List<Rectangle>{area};
        var middle=new Rectangle(area.Left+192,area.Top,area.Width-385,area.Height);
        Cut(parts,middle);Cut(parts,middle);
        Check(!mostly(parts,area),"separate gaps over budget");
        Cut(parts,new Rectangle(area.Left,area.Top,1,area.Height));
        Check(mostly(parts,area),"exact threshold across multiple gaps");
        parts.Clear();
        for(int i=0;i<257;i++)parts.Add(new Rectangle(area.Left+i,area.Top,1,1));
        Check(!mostly(parts,area),"fragment limit must fail open");
    }

    const BindingFlags Any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Rate(object run,bool mostly,int width,int height,int cap,double fps,int sync){
        var runner=run.GetType();
        runner.GetField("mostlyCovered",Any).SetValue(run,mostly);
        runner.GetField("width",Any).SetValue(run,width);
        runner.GetField("height",Any).SetValue(run,height);
        runner.GetField("cap",Any).SetValue(run,cap);
        var args=new object[]{0.0,0};
        double period=(double)runner.GetMethod("FramePeriod",Any).Invoke(run,args);
        Check(Math.Abs(1/period-fps)<.0001 && (int)args[1]==sync,"expected "+fps+" fps, sync "+sync);
        Check((int)runner.GetField("cap",Any).GetValue(run)==cap,"preserve chosen cap");
    }
    static void CheckPacing(){
        // FramePeriod only reads fields. Avoid constructing a form or a D3D device.
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        var warp=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Renderer));
        typeof(Renderer).GetProperty("Software").GetSetMethod(true).Invoke(warp,new object[]{true});
        foreach(bool preview in new[]{false,true})foreach(bool even in new[]{false,true}){
            var run=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(runner);
            runner.GetField("preview",Any).SetValue(run,preview);
            runner.GetField("evenCadence",Any).SetValue(run,even);
            runner.GetField("refresh",Any).SetValue(run,120.0);
            Rate(run,false,7680,2160,120,120,1);
            Rate(run,true,7680,2160,120,30,4);
            Rate(run,true,7680,2160,0,30,4);
            Rate(run,false,7680,2160,60,60,2);
            runner.GetField("renderer",Any).SetValue(run,warp);
            Rate(run,false,1920,1080,120,30,1);
            Rate(run,false,3840,2160,120,12,1);
            Rate(run,true,7680,2160,120,6,1);
            Rate(run,false,7680,2160,120,6,1);
            runner.GetField("renderer",Any).SetValue(run,null);
            Rate(run,false,7680,2160,120,120,1);
        }
    }
    static void CheckWindowTransitions(){
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        var run=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(runner);
        var enabled=runner.GetField("pauseOnWindow",Any);
        var held=runner.GetField("windowPaused",Any);
        var method=runner.GetMethod("HoldForWindows",Any);
        Func<double,bool,bool,bool> sample=delegate(double now,bool active,bool menu){
            bool hit=(bool)method.Invoke(run,new object[]{now,active,menu});
            held.SetValue(run,hit);
            return hit;
        };
        enabled.SetValue(run,true);
        Check(!sample(0,false,false) && sample(.2,true,false),"pause on first window sample");
        Check(sample(.4,false,false) && sample(.6,true,false),"no playback during window replacement");
        Check(sample(1,false,true) && sample(4,false,true),"tray does not wake paused desktop");
        Check(sample(4.2,false,false) && sample(4.25,false,false) && !sample(4.4,false,false),"stable return");
        Check(!sample(5,false,true) && sample(6,true,false),"tray alone does not pause");
        enabled.SetValue(run,false);
        Check(!sample(7,true,true),"disable preference without delay");
    }
    static void ComparePixels(){
        // Independent oracle on a small translated screen. Every visible pixel
        // must belong to exactly one remainder, even when frames overlap.
        var rand=new Random(733);
        var screen=new Rectangle(-13,11,19,13);
        for(int k=0;k<200;k++){
            var visible=new List<Rectangle>{screen};
            var covered=new bool[screen.Width,screen.Height];
            for(int n=0;n<20;n++){
                var f=new Rectangle(rand.Next(-20,9),rand.Next(6,26),rand.Next(16),rand.Next(16));
                if(Hits(visible,f))Cut(visible,f);
                foreach(var part in visible)
                    Check(screen.Contains(part) && part.Width>0 && part.Height>0,"fragment escaped screen");
                for(int x=0;x<screen.Width;x++)for(int y=0;y<screen.Height;y++){
                    int u=x+screen.Left,v=y+screen.Top;
                    covered[x,y]|=f.Contains(u,v);
                    int count=0;
                    foreach(var part in visible)if(part.Contains(u,v))count++;
                    if(count!=(covered[x,y]?0:1))throw new Exception("pixel mismatch at trial "+k+" tile "+n);
                }
            }
        }
    }
    delegate bool Visit(Rectangle area,Rectangle frame,bool solid,bool app,bool stop,
                        ref List<Rectangle> visible,out bool covered);
    static readonly Visit See=Bind<Visit>("ConsiderWindow");
    static void CheckIdleScan(){
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        var gate=runner.GetMethod("CanStopAtApp",BindingFlags.NonPublic|BindingFlags.Static);
        for(int i=0;i<16;i++){
            bool accept=(bool)gate.Invoke(null,new object[]{(i&1)!=0,(i&2)!=0,(i&4)!=0,(i&8)!=0});
            Check(accept==(i==1),"first-frame, preference, menu and logging gates "+i);
        }
        Rectangle area=new Rectangle(-7680,-20,7680,2088);
        Rectangle small=new Rectangle(-3,0,1,1);
        Rectangle left=new Rectangle(-7680,-20,3840,2088);
        Rectangle right=new Rectangle(-3840,-20,3840,2088);
        bool full;
        List<Rectangle> parts=null;
        Check(See(area,small,true,true,true,ref parts,out full) && !full && parts==null,
              "one pixel application stops without creating a fragment list");
        Check(See(area,small,false,true,true,ref parts,out full) && !full && parts==null,
              "layered app stops without claiming coverage");
        Check(!See(area,small,false,false,true,ref parts,out full) && parts==null,"ignored overlay");
        Check(!See(area,small,true,true,false,ref parts,out full),"initial still needs remaining stack");
        Check(!See(area,left,true,true,false,ref parts,out full),"first snapped half");
        Check(See(area,right,true,true,false,ref parts,out full) && full,"hidden behind both halves");
        parts=null;
        Check(See(area,area,true,false,true,ref parts,out full) && full && parts==null,"opaque tool covers display");
        // Compare the old full subtraction decision with the shipping early exit.
        // Use identical post-filter frames; this does not time Win32 calls.
        var random=new Random(31013);
        int slow=0,fast=0;
        for(int t=0;t<4096;t++){
            bool seen=false,covered=false,stopped=false,pause=false;
            var reference=new List<Rectangle>{area};
            parts=null;
            for(int n=0;n<24;n++){
                var box=new Rectangle(random.Next(-7680,-1),random.Next(-20,2067),
                                      random.Next(1,4000),random.Next(1,1300));
                bool solid=random.Next(3)!=0,app=t%5!=0 && random.Next(4)==0;
                slow++;seen|=app;
                if(solid && Hits(reference,box))Cut(reference,box);
                covered=reference.Count==0;
                if(!stopped){
                    fast++;
                    stopped=See(area,box,solid,app,true,ref parts,out full);
                    pause=full || app;
                }
                if(covered || reference.Count>256)break;
            }
            Check(pause==(covered||seen),"stack decision "+t);
        }
        Check(fast<slow,"short scan removes unnecessary work");
        Console.WriteLine("PASS RC13 simulated window stacks=4096 full visits="+slow+" early visits="+fast);
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PeekMessageW",ExactSpelling=true)]
    static extern bool Peek(IntPtr msg,IntPtr hwnd,uint low,uint high,uint mode);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostThreadMessageW",ExactSpelling=true)]
    static extern bool Post(uint id,uint msg,IntPtr w,IntPtr l);
    static void CheckIdleWait(){
        Exception error=null;
        var thread=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
            IntPtr msg=System.Runtime.InteropServices.Marshal.AllocHGlobal(128);
            try{
                const uint token=0x8000+313;
                var kind=typeof(Host).GetNestedType("Clock",BindingFlags.NonPublic);
                using(var clock=(IDisposable)Activator.CreateInstance(kind,true)){
                    var rest=(Action<double>)Delegate.CreateDelegate(typeof(Action<double>),clock,kind.GetMethod("Rest",Any));
                    // Use an isolated, windowless queue. Never send input to another thread.
                    Peek(msg,IntPtr.Zero,token,token,0);
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    rest(.050);
                    long idle=watch.ElapsedMilliseconds;
                    Check(idle>=10,"empty idle queue must not spin");
                    Check(Post(GetCurrentThreadId(),token,IntPtr.Zero,IntPtr.Zero),"queue private message");
                    watch.Restart();
                    rest(3);
                    Check(watch.ElapsedMilliseconds<1500,"queued input must interrupt idle wait");
                    Check(Peek(msg,IntPtr.Zero,token,token,1),"idle wait must not consume messages");
                    Console.WriteLine("PASS RC13 idle timeout and message wake, empty queue ms="+idle);
                }
            }catch(Exception ex){error=ex;}
            finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(msg);}
        }));
        thread.IsBackground=true;
        thread.Start();
        Check(thread.Join(10000),"isolated idle clock timeout");
        if(error!=null)throw error;
    }
    static void Main(){
        CheckIdleWait();
        CheckIdleScan();
        var a=new Rectangle(-7680,-72,7680,2088);
        var active=Bind<Func<Rectangle,Rectangle,int,string,bool>>("ApplicationIntersects");
        var small=new Rectangle(-100,-10,90,40);
        foreach(int style in new[]{0,0x80000,0x200000})
            Check(active(a,small,style,"App"),"active application, including composited windows");
        Check(active(a,new Rectangle(-12,0,100,80),0,"App"),"straddles monitors");
        Check(!active(a,new Rectangle(0,0,100,80),0,"App"),"touching edge on other screen");
        Check(!active(a,new Rectangle(-12,0,0,80),0,"App"),"empty frame");
        foreach(int style in new[]{0x20,0x08000000,0x80})
            Check(!active(a,small,style,"App"),"ignore passive overlays");
        foreach(string name in new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd",
                                     "SHELLDLL_DefView","#32768","tooltips_class32",""})
            Check(!active(a,small,0,name),"ignore shell, menu and tooltip: "+name);
        var left=new Rectangle(-7680,-72,3840,2088);
        var right=new Rectangle(-3840,-72,3840,2088);
        Check(Covered(a,left,right) && Covered(a,right,left),"32:9 snapped halves");
        Check(!Covered(a,left,left,new Rectangle(0,-72,3840,2088)),"duplicate and other monitor");
        Check(!Covered(a,left,new Rectangle(-3839,-72,3840,2088)),"one pixel gap");
        Check(Covered(a,left,new Rectangle(-3920,-100,3930,2500)),"overlap and clipping");
        var top=new Rectangle(-3840,-72,3840,1044);
        var bottom=new Rectangle(-3840,972,3840,1044);
        Check(Covered(a,top,left,bottom),"three panes");
        Check(!Covered(a,left,top,new Rectangle(-3839,972,3839,1),new Rectangle(-3840,973,3840,1043)),"one pixel opening");
        foreach(int style in new[]{0x80000,0x20,0x08000000,0x00200000})
            Check(!Opaque(style|8,false),"transparent or overlay");
        Check(!Opaque(0,true) && Opaque(0,false),"cloaked");
        foreach(string name in new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","SHELLDLL_DefView",""})
            Check(Shell(name),"shell "+name);
        Check(!Shell("ApplicationWindow"),"normal class");
        var box=new Rectangle(Point.Empty,a.Size);
        Check(Shape(0,Rectangle.Empty,a.Size) && Shape(2,box,a.Size),"whole rectangles");
        Check(!Shape(1,box,a.Size) && !Shape(3,box,a.Size) && !Shape(2,left,a.Size),"empty, irregular or partial region");
        CheckExposure(a);
        CheckPacing();
        CheckWindowTransitions();
        ComparePixels();
        Console.WriteLine("PASS coverage: window presence, shell exclusions, windows, 95% throttle, desktop/preview pacing, WARP budget and 4000 randomized subtractions");
    }
}
