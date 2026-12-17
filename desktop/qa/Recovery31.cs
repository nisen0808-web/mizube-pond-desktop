// Run beside the rebuilt Mizube.exe. Only hidden test HWNDs are used.
// The hardware handoff stage requires a D3D11 hardware device (exit 3 if absent).
using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class Recovery31 {
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static void Require(bool ok,string test){
        if(!ok)throw new Exception("FAIL "+test);
    }
    static object Get(object obj,string name){
        return obj.GetType().GetField(name,Any).GetValue(obj);
    }
    static void Set(object obj,string name,object value){
        obj.GetType().GetField(name,Any).SetValue(obj,value);
    }
    static object Nested(string name,params object[] args){
        return Activator.CreateInstance(typeof(Host).GetNestedType(name,Any),Any,null,args,null);
    }
    static object Call(object obj,string name,params object[] args){
        return obj.GetType().GetMethod(name,Any).Invoke(obj,args);
    }
    static void WaitForWorker(object queue){
        var watch=Stopwatch.StartNew();
        while(watch.Elapsed.TotalSeconds<90){
            lock(Get(queue,"gate")){
                if(!(bool)Get(queue,"working"))return;
            }
            Application.DoEvents();Thread.Sleep(10);
        }
        throw new TimeoutException("Candidate device did not finish");
    }
    static Renderer Frame(object queue,Renderer active,double now,IntPtr window){
        return (Renderer)Call(queue,"TryFrame",active,now,window,512,144,382.1,382.1);
    }
    static void TestLinks(Renderer active){
        IntPtr device=(IntPtr)Get(active,"device");
        var textures=(IDictionary)Get(active,"textures");
        var previous=new Hashtable(textures);
        Require(previous.Count>0,"textures loaded");
        for(int i=0;i<3;i++){
            var sw=Stopwatch.StartNew();
            Call(active,"DetachWindow");
            Require((IntPtr)Get(active,"swap")==IntPtr.Zero,"swap detached");
            using(var window=new Panel()){
                Call(active,"AttachWindow",window.Handle,512,144);
                long rebind=sw.ElapsedMilliseconds;
                active.Draw(384.625,false);
                active.Resize(640,180);
                active.Draw(385.625,false);
                Require(active.Capture().Length==640*180*4,"draw and resize");
                Require(device==(IntPtr)Get(active,"device"),"same device");
                foreach(DictionaryEntry t in previous)Require(t.Value.Equals(textures[t.Key]),"same texture "+t.Key);
                Console.WriteLine("PASS {0} reattach {1}, {2} ms, {3} textures retained",active.Software?"WARP":"hardware",i,rebind,previous.Count);
                Call(active,"DetachWindow");
            }
        }
    }
    static void TestHost(Renderer gpu){
        using(var run=(IDisposable)Nested("Runner",false,null,null))
        using(var root=(IDisposable)Nested("MockWindow",IntPtr.Zero,false)){
            var parent=((NativeWindow)root).Handle;
            using(var backing=(IDisposable)Nested("MockWindow",IntPtr.Zero,false))
            using(var icons=(IDisposable)Nested("MockWindow",parent,false)){
                var background=((NativeWindow)backing).Handle;
                object[] coords={background,null};
                Require((bool)typeof(Host).GetMethod("GetWindowRect",Any).Invoke(null,coords),"mock bounds");
                Require((bool)typeof(Host).GetMethod("SetWindowPos",Any).Invoke(null,
                    new object[]{background,parent,0,0,0,0,19u}),"mock stacking");
                var desk=Nested("Desk");
                Set(desk,"prog",parent);Set(desk,"parent",background);Set(desk,"iconRoot",parent);
                Set(desk,"icons",((NativeWindow)icons).Handle);
                var bounds=new Rectangle((int)Get(coords[1],"l")+40,(int)Get(coords[1],"t")+20,512,144);
                var surface=(NativeWindow)Nested("Surface",desk,bounds);
                Set(run,"layer",surface);Set(run,"renderer",gpu);
                try{
                    Call(run,"Load",surface.Handle,512,144);
                    gpu.Draw(385,false);
                    icons.Dispose();
                    Call(run,"Recover",new InvalidOperationException("Synthetic shell loss"));
                    Require(Get(run,"layer")==null && Get(run,"renderer")==gpu,"shell retention");
                    Require((IntPtr)Get(gpu,"swap")==IntPtr.Zero,"shell detached");
                    Call(run,"Recover",new InvalidOperationException("Still rebuilding"));
                    Require(Get(run,"renderer")==gpu,"retention on repeated loss");
                    using(var restored=(IDisposable)Nested("MockWindow",parent,false)){
                        Set(desk,"icons",((NativeWindow)restored).Handle);
                        surface=(NativeWindow)Nested("Surface",desk,bounds);
                        Set(run,"layer",surface);
                        Call(run,"Load",surface.Handle,512,144);
                        Require(Get(run,"renderer")==gpu,"reattached original renderer");
                        gpu.Draw(386,false);
                        Console.WriteLine("PASS Runner recovered the existing renderer after two simulated shell failures");
                    }
                }finally{
                    Set(run,"renderer",null);
                    Call(gpu,"DetachWindow");
                }
            }
        }
    }
    [STAThread] static int Main(){
        try{return Run();}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static int Run(){
        using(var win=new Panel())
        using(var gpu=new Renderer(win.Handle,512,144)){
            if(gpu.Software){Console.WriteLine("Hardware unavailable");return 3;}
            TestLinks(gpu);
            TestHost(gpu);
        }
        Renderer.ForceSoftware=true;
        using(var win=new Panel())
        using(var warp=new Renderer(win.Handle,512,144)){
            Renderer.ForceSoftware=false;
            Require(warp.Software,"WARP active");
            TestLinks(warp);
            Call(warp,"AttachWindow",win.Handle,512,144);
            var queue=Activator.CreateInstance(typeof(Renderer).Assembly.GetType("RendererChange"),true);
            Call(queue,"Invalidate",0d,true);
            Require(Frame(queue,warp,44.9,win.Handle)==null && !(bool)Get(queue,"working"),"early probe");
            Require(Frame(queue,warp,45,win.Handle)==null,"asynchronous probe");
            warp.Draw(383,false);
            WaitForWorker(queue);
            Require(Get(queue,"ready")!=null,"candidate");
            Require(Frame(queue,warp,55,IntPtr.Zero)==null,"bad HWND rejected");
            warp.Draw(384,false);
            Require(warp.Software && (IntPtr)Get(warp,"swap")!=IntPtr.Zero,"old WARP still usable");
            Console.WriteLine("PASS failed handoff retained WARP");
            Frame(queue,warp,90,win.Handle);
            Call(queue,"Invalidate",91d,true);
            WaitForWorker(queue);
            Require(Get(queue,"ready")==null,"cancelled worker discarded");
            Console.WriteLine("PASS late result discarded on cancellation");
            Frame(queue,warp,136,win.Handle);
#if INACTIVE_DESKTOP
            WaitForWorker(queue);
            var first=(Renderer)Get(queue,"ready");
            Require(first!=null,"actual candidate ready");
            using(var attempt=Frame(queue,warp,136.5,win.Handle)){
                if(attempt==null){
                    Require((bool)typeof(Renderer).GetProperty("Occluded",Any).GetValue(first,null) &&
                            (double)Get(queue,"due")==138 && (IntPtr)Get(first,"device")==IntPtr.Zero,
                            "reject real occluded present, dispose and schedule retry");
                    Console.WriteLine("PASS real occlusion kept WARP active and released candidate");
                }else Require(!attempt.Software,"real visible hardware");
            }
            Call(queue,"Invalidate",138d,false);
            InactiveDesktop.SimulateVisible();
            Frame(queue,warp,138,win.Handle);
#endif
            WaitForWorker(queue);
            using(var replacement=Frame(queue,warp,145,win.Handle)){
                Require(replacement!=null && !replacement.Software,"hardware first present");
                replacement.Draw(390,false);
                Console.WriteLine("PASS WARP to hardware on same hidden HWND");
                Renderer.UseBc7=true;
                Call(queue,"Invalidate",148d,false);
                Frame(queue,replacement,148,win.Handle);
                WaitForWorker(queue);
                using(var low=Frame(queue,replacement,154,win.Handle)){
                    Require(low!=null && (bool)Get(low,"requestBc7"),"BC7 handoff");
                    Renderer.UseBc7=false;Renderer.EfficientGraphics=true;
                    Call(queue,"Invalidate",155d,false);
                    Frame(queue,low,155,win.Handle);
                    WaitForWorker(queue);
                    using(var fast=Frame(queue,low,160,win.Handle)){
                        Require(fast!=null && !(bool)Get(fast,"requestBc7") && (bool)Get(fast,"efficient"),"quality handoff");
                        Console.WriteLine("PASS hardware to BC7 to efficient without BC7");
                    }
                }
            }
        }
        return 0;
    }
}
