// Compile as a standalone x64 executable. Test each build in a fresh process:
// SaverMemory57.exe path-to-Mizube.exe native [--required]
// Other cases: resize, small, efficient, bc7, both, fallback.
// --attach also exercises the real swap chain on an invisible window.
// No Run(), activation, desktop leases, input hooks or preference changes.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

static class SaverMemory57 {
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static object Field(object o,string name){return o.GetType().GetField(name,F).GetValue(o);}
    static bool Flag(object o,string name){return (bool)o.GetType().GetProperty(name,F).GetValue(o,null);}
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    sealed class HiddenTarget : System.Windows.Forms.NativeWindow,IDisposable {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hwnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr hwnd,out Rectangle size);
        public bool Visible {get{return IsWindowVisible(Handle);}}
        public void Create(Size size){
            CreateHandle(new System.Windows.Forms.CreateParams{
                Style=unchecked((int)0x88000000),ExStyle=0x08000080,
                X=-26000,Y=-26000,Width=size.Width,Height=size.Height});
            Rectangle actual;
            Require(!Visible && GetClientRect(Handle,out actual) && actual.Size==size,
                "Unexpected hidden client dimensions");
        }
        public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
    }
    static void AwaitReady(object saver,Size size){
        saver.GetType().GetMethod("Request",F).Invoke(saver,new object[]{size});
        object gate=Field(saver,"gate");
        var wait=Stopwatch.StartNew();
        while(true){
            lock(gate){
                if(!(bool)Field(Field(saver,"work53"),"busy")){
                    Require(!(bool)Field(saver,"failed") && Field(saver,"ready")!=null,"Worker failed");
                    return;
                }
            }
            Require(wait.Elapsed.TotalSeconds<60,"Saver preparation timed out");
            Thread.Sleep(2);
        }
    }
    static void Run(string[] args){
        bool attach=Array.IndexOf(args,"--attach")>=0;
        bool required=Array.IndexOf(args,"--required")>=0;
        Require(args.Length==2+(attach?1:0)+(required?1:0),"Expected binary and test case");
        string mode=args[1];
        bool efficient=mode=="efficient" || mode=="both", bc7=mode=="bc7" || mode=="both";
        bool native=mode=="native" || mode=="resize";
        Require(native || efficient || bc7 || mode=="small" || mode=="fallback","Unknown case");
        var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var renderer=assembly.GetType("Renderer",true);
        renderer.GetField("EfficientGraphics",F).SetValue(null,efficient);
        renderer.GetField("UseBc7",F).SetValue(null,bc7);
        if(mode=="fallback")renderer.GetField("disableTiles",F).SetValue(null,true);
        var type=assembly.GetType("Host+SaverShow",true);
        var size=mode=="small"?new Size(1920,540):new Size(7680,2160);
        using(var testWindow=attach?new HiddenTarget():null)
        using(var saver=(IDisposable)Activator.CreateInstance(type,F,null,new object[]{null},null)){
            var elapsed=Stopwatch.StartNew();
            AwaitReady(saver,size);
            elapsed.Stop();
            object gpu=Field(saver,"ready");
            Require(gpu!=null && !(bool)Field(saver,"failed") && !Flag(gpu,"Software"),"Hardware preparation failed");
            Require(Flag(gpu,"MatchesSettings") && Flag(gpu,"UsesEfficientGraphics")==efficient &&
                Flag(gpu,"RequestedBc7")==bc7,"Unexpected graphics settings");
            var readPacked=renderer.GetProperty("PackedBc68Textures",F);
            if(readPacked!=null && bc7){
                int packed=(int)readPacked.GetValue(gpu,null);
                Require(packed==(int)renderer.GetProperty("Bc7Textures",F).GetValue(gpu,null),
                        "Unplanned runtime BC7 encoding");
                Console.WriteLine("packed68="+packed);
            }
            bool pooled=Flag(gpu,"Pooled");
            bool allowTiles=native || mode=="efficient";
            if(!allowTiles)Require(!pooled,"Unexpected tiled path");
            if(allowTiles && required)Require(pooled,"Native tiles required on this adapter");
            if(pooled)Require((bool)Field(gpu,"nativeTiles"),"Full chains selected for native output");
            // AttachWindow also calls Resize with the actual output size.
            // Stand in for a display change between queueing and attachment.
            if(mode=="resize")size=new Size(1920,540);
            var handoff=Stopwatch.StartNew();
            if(mode=="resize"){
                type.GetMethod("ReleaseGraphics",F).Invoke(saver,new object[]{true});
                Require((IntPtr)Field(gpu,"device")==IntPtr.Zero,"Stale device after size change");
                return;
            }
            if(attach){
                testWindow.Create(size);
                var hwnd=testWindow.Handle;
                renderer.GetMethod("AttachWindow",F).Invoke(gpu,new object[]{hwnd,size.Width,size.Height});
                Require((IntPtr)Field(gpu,"swap")!=IntPtr.Zero && Flag(gpu,"DeviceHealthy"),"Attach failed");
            }else renderer.GetMethod("Resize",F).Invoke(gpu,new object[]{size.Width,size.Height});
            handoff.Stop();
            
            Console.WriteLine("version={0} mode={1} size={2}x{3} initialPool={4} finalPool={5} bc7={6} prepareMs={7}",
                FileVersionInfo.GetVersionInfo(assembly.Location).ProductVersion,mode,size.Width,size.Height,
                pooled,Flag(gpu,"Pooled"),renderer.GetProperty("Bc7Textures",F).GetValue(gpu,null),elapsed.ElapsedMilliseconds);
            Console.WriteLine("handoffMs={0} preparePlusHandoffMs={1}",handoff.ElapsedMilliseconds,
                elapsed.ElapsedMilliseconds+handoff.ElapsedMilliseconds);
            var draw=renderer.GetMethod("Draw",new Type[]{typeof(double),typeof(double),typeof(bool)});
            var capture=renderer.GetMethod("Capture",F);
            byte[] pixels=null;
            using(var sha=SHA256.Create()){
                foreach(double t in new double[]{4.9,44,65.2,81.1,150.05,153.45,209.1,227.45,230.95,382.1,818.5,1799.9}){
                    draw.Invoke(gpu,new object[]{t,t,false});
                    if(attach)continue; // Present is allowed to discard the back buffer.
                    pixels=(byte[])capture.Invoke(gpu,new object[]{pixels});
                    Require(pixels.Length==size.Width*size.Height*4,"Wrong frame dimensions");
                    Console.WriteLine("frame {0} {1}",t,Convert.ToBase64String(sha.ComputeHash(pixels)));
                }
            }
            Require(Flag(gpu,"DeviceHealthy"),"Device lost");
            if(mode=="fallback")Require((bool)Field(gpu,"nativeOrdinary32"),"No native mip policy");
            if(attach)Require(!testWindow.Visible && (int)Field(gpu,"width")==size.Width &&
                (int)Field(gpu,"height")==size.Height,"Target changed during playback");
            // The offscreen case includes the target and a readback buffer.
            Thread.Sleep(250);
            using(var proc=Process.GetCurrentProcess()){
                if(attach)renderer.GetMethod("Monitor36",F).Invoke(gpu,null);
                else{
                    // Monitor36 requires a swap chain. Offscreen comparisons
                    // select the same adapter directly with no HWND.
                    var select=assembly.GetType("GpuMemorySample",true).GetMethod("Select67",F);
                    if(select!=null)select.Invoke(null,new[]{Field(gpu,"adapter67")});
                }
                object[] values={proc.Id,0L,0L};
                var read=assembly.GetType("GpuMemorySample",true).GetMethod("TryRead",F);
                if((bool)read.Invoke(null,values))
                    Console.WriteLine((attach?"hidden":"offscreen")+" dedicatedMiB={0:F2} sharedMiB={1:F2}",(long)values[1]/1048576d,(long)values[2]/1048576d);
                else{
                    var fallback=assembly.GetType("GpuMemorySample",true).GetMethod("Snapshot67",F);
                    if(fallback!=null && (bool)fallback.Invoke(null,values))
                        Console.WriteLine("DXGI process node0 localMiB={0:F2} nonLocalMiB={1:F2}",(long)values[1]/1048576d,(long)values[2]/1048576d);
                    else Console.WriteLine("GPU memory counters unavailable");
                }
            }
        }
    }
    [STAThread] static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        try{Run(args);return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
