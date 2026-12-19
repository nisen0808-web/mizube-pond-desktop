using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

internal static class PondEco {
    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Key = "Local\\WillowEco-" + BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(Base.ToLowerInvariant()))).Replace("-","").Substring(0,20);
    const string Identity = "willow-pond-film-eco-v1";
    const int Child=0x40000000, ClipSiblings=0x04000000, ClipChildren=0x02000000, NoActivate=0x08000000;
    static bool selfTest;
    static int testPort=17867;
    static string URL { get {return "http://127.0.0.1:"+testPort+"/";} }
    static string LogPath {get{return Path.Combine(Base,"eco-startup.log");}}
    static void Log(string s){try{File.WriteAllText(LogPath,s,Encoding.UTF8);}catch(IOException){}catch(UnauthorizedAccessException){}}
    [StructLayout(LayoutKind.Sequential)]struct Pnt{public int X,Y;}
    delegate bool EnumCB(IntPtr w,IntPtr p);
    [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr awareness);
    [DllImport("user32.dll")]static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")]static extern bool EnumWindows(EnumCB cb,IntPtr data);
    [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint flag);
    [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr above,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")]static extern int MapWindowPoints(IntPtr a,IntPtr b,ref Pnt pt,uint n);
    [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr param);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder text,int max);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out Pnt point);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Pnt p);
    static string Class(IntPtr h){var s=new StringBuilder(160);GetClassName(h,s,s.Capacity);return s.ToString();}
    sealed class Layer{public IntPtr Parent,Above,Below;public int X,Y,W,H;public bool Own;}
    static Layer Locate(){
        var l=new Layer{W=GetSystemMetrics(0),H=GetSystemMetrics(1)};
        if(selfTest){
            l.Parent=CreateWindowEx(0,"STATIC","Offscreen ecological verification",unchecked((int)0x80000000),-30000,-30000,l.W,l.H,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            l.Below=CreateWindowEx(0,"STATIC","Backdrop",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            l.Above=CreateWindowEx(0,"STATIC","Icon layer",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            SetWindowPos(l.Above,IntPtr.Zero,0,0,1,1,0x0010);
            l.Own=true;return l;
        }
        var progman=FindWindow("Progman",null);
        if(progman==IntPtr.Zero)throw new InvalidOperationException("Windows Explorer desktop is unavailable.");
        for(int i=0;i<2;i++){
            var icons=FindWindowEx(progman,IntPtr.Zero,"SHELLDLL_DefView",null);
            var backing=FindWindowEx(progman,IntPtr.Zero,"WorkerW",null);
            if(icons!=IntPtr.Zero&&backing!=IntPtr.Zero){l.Parent=progman;l.Above=icons;l.Below=backing;break;}
            EnumWindows(delegate(IntPtr top,IntPtr ignore){
                if(FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero){
                    var behind=FindWindowEx(IntPtr.Zero,top,"WorkerW",null);
                    if(behind!=IntPtr.Zero){l.Parent=behind;return false;}
                }return true;
            },IntPtr.Zero);
            if(l.Parent!=IntPtr.Zero)break;
            if(i==0){IntPtr reply;SendMessageTimeout(progman,0x052C,new IntPtr(0xD),new IntPtr(1),2,1000,out reply);}
        }
        if(l.Parent==IntPtr.Zero)throw new InvalidOperationException("No Explorer wallpaper layer was available.");
        var p=new Pnt();MapWindowPoints(IntPtr.Zero,l.Parent,ref p,1);l.X=p.X;l.Y=p.Y;
        return l;
    }
    static bool InOrder(IntPtr hwnd,IntPtr target,uint dir){
        if(target==IntPtr.Zero)return true;
        for(int i=0;i<128&&hwnd!=IntPtr.Zero;i++){hwnd=GetWindow(hwnd,dir);if(hwnd==target)return true;}return false;
    }
    static bool Good(IntPtr h,Layer l){return IsWindow(h)&&IsWindow(l.Parent)&&GetParent(h)==l.Parent&&InOrder(h,l.Above,3)&&InOrder(h,l.Below,2);}
    static bool Service(){
        try{var r=(HttpWebRequest)WebRequest.Create(URL+"api/identity");r.Proxy=null;r.Timeout=850;
            using(var resp=r.GetResponse())using(var s=new StreamReader(resp.GetResponseStream()))return s.ReadToEnd().Contains("\""+Identity+"\"");
        }catch(WebException){return false;}catch(IOException){return false;}
    }
    static void EnsureService(){
        if(Service())return;
        if(selfTest)throw new InvalidOperationException("No isolated test service at "+URL);
        string root=Path.Combine(Base,"bridge"),python=Path.Combine(root,@"runtime\python.exe");
        var p=Process.Start(new ProcessStartInfo(python,"-I -B -X utf8 \""+Path.Combine(root,"server.py")+"\""){UseShellExecute=false,WorkingDirectory=root,CreateNoWindow=true});
        using(p){for(int i=0;i<45;i++){if(Service())return;if(p.HasExited)break;Thread.Sleep(160);}}
        throw new InvalidOperationException("Could not start the ecology service on "+URL);
    }
    static bool Signaled(string suffix){try{using(var ev=EventWaitHandle.OpenExisting(Key+suffix))return ev.WaitOne(0);}catch(WaitHandleCannotBeOpenedException){return false;}}
    static bool Stop(){
        try{using(var ev=EventWaitHandle.OpenExisting(Key+"-stop"))ev.Set();}catch(WaitHandleCannotBeOpenedException){return true;}
        for(int i=0;i<70;i++){
            try{using(var p=EventWaitHandle.OpenExisting(Key+"-stop")){} }catch(WaitHandleCannotBeOpenedException){return true;}
            Thread.Sleep(80);
        }return false;
    }
    static int Start(){
        if(Signaled("-ready"))return 0;
        EnsureService();
        var info=new ProcessStartInfo(Path.Combine(Base,"PondEco.exe"),"host"){UseShellExecute=false,WorkingDirectory=Base,CreateNoWindow=true};
        using(var proc=Process.Start(info)){
            for(int i=0;i<240;i++){
                if(Signaled("-ready"))return 0;
                if(proc.HasExited)throw new InvalidOperationException(File.Exists(LogPath)?File.ReadAllText(LogPath):"The native web host exited before attaching.");
                Thread.Sleep(125);
            }
            Stop();
            throw new InvalidOperationException("The ecology desktop did not confirm a displayed scene.");
        }
    }
    static async Task WaitBrowser(CoreWebView2 browser,string expression,string what) {
        for(int i=0;i<90;i++){if(await browser.ExecuteScriptAsync("!!("+expression+")")=="true")return;await Task.Delay(125);}
        throw new InvalidOperationException("Native self-test failed: "+what);
    }
    static int Run(){
        if(!Service())throw new InvalidOperationException("Pond service identity check failed.");
        var layer=Locate();int code=1;Exception error=null;
        var holder=CreateWindowEx(NoActivate,"STATIC","Willow Pond Ecology",Child|ClipChildren|ClipSiblings,layer.X,layer.Y,layer.W,layer.H,layer.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        bool placed=holder!=IntPtr.Zero&&SetWindowPos(holder,layer.Above,layer.X,layer.Y,layer.W,layer.H,0x0050);
        if(!placed||!Good(holder,layer))throw new InvalidOperationException("Could not place web surface below Explorer icons."+(selfTest?String.Format(" h={0} placed={1} parent={2}/{3}, above={4}/{5}, below={6}/{7}",holder,placed,GetParent(holder),layer.Parent,GetWindow(holder,3),layer.Above,GetWindow(holder,2),layer.Below):""));
        string tag=selfTest?Key+"-test-"+Process.GetCurrentProcess().Id:Key;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,tag+"-stop"))
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,tag+"-ready")){
            var tick=new System.Windows.Forms.Timer{Interval=120};var context=new ApplicationContext();
            CoreWebView2Controller controller=null;CoreWebView2 browser=null;
            bool initializing=false,loaded=false,probing=false,mouseDown=false;
            string progress="initializing"; int probeCount=0;
            DateTime began=DateTime.UtcNow;Pnt initial=new Pnt();
            Action<Exception> fail=delegate(Exception e){error=e;context.ExitThread();};
            tick.Tick+=async delegate{
                try{
                    if(stop.WaitOne(0)){code=0;context.ExitThread();return;}
                    if(!Good(holder,layer))throw new InvalidOperationException("The Explorer wallpaper layer changed. Reopen ecology to reattach.");
                    if(!loaded && (DateTime.UtcNow-began).TotalSeconds>27)throw new TimeoutException("Timed out loading the local ecological view: "+progress);
                    if(!initializing){
                        initializing=true;
                        string profile=selfTest?Path.Combine(Environment.GetEnvironmentVariable("TEMP"),"pond-eco-qa-"+Process.GetCurrentProcess().Id):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WillowPondFilmEco","web-profile");
                        Directory.CreateDirectory(profile);
                        progress="creating WebView2 environment";
                        var env=await CoreWebView2Environment.CreateAsync(null,profile,new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                        progress="creating WebView2 controller";
                        controller=await env.CreateCoreWebView2ControllerAsync(holder);
                        progress="setting WebView bounds";
                        controller.Bounds=new Rectangle(0,0,layer.W,layer.H);controller.IsVisible=true;
                        browser=controller.CoreWebView2;
                        browser.Settings.AreDefaultContextMenusEnabled=false;browser.Settings.AreDevToolsEnabled=false;browser.Settings.IsStatusBarEnabled=false;
                        browser.NavigationStarting+=(s,e)=>{Uri u;if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out u)||u.Scheme!="http"||u.Host!="127.0.0.1"||u.Port!=testPort)e.Cancel=true;};
                        browser.NewWindowRequested+=(s,e)=>{e.Handled=true;};
                        browser.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess)fail(new InvalidOperationException("Web view failed to navigate: "+e.WebErrorStatus));};
                        progress="navigating";browser.Navigate(URL+"?native=1");
                    }
                    if(browser!=null&&!loaded&&!probing){
                        probing=true;
                        string state;
                        try{state=await browser.ExecuteScriptAsync("(function(){if(!window.PondApp||!PondApp.world||!PondApp.world.animals.length)return null;var mode=document.body.dataset.view,v=document.getElementById('film');if(mode!=='eco'&&(!v||v.readyState<2||!v.videoWidth||(!v.paused&&v.currentTime<.1)))return null;return [PondApp.world.animals.length,PondApp.world.microbes.length,document.getElementById('fauna').width,document.getElementById('fauna').height,document.readyState,mode].join('|')})()");}
                        finally{probing=false;}
                        if(selfTest&&++probeCount%12==0)progress=await browser.ExecuteScriptAsync("[document.readyState,location.href,!!window.PondApp,document.body.dataset.view,...Array.from(document.querySelectorAll('video')).map(v=>[v.currentSrc,v.readyState,v.videoWidth,v.currentTime,v.paused,v.error&&v.error.code].join('|'))].join(';')");
                        if(state!="null"&&state!="\"\""&&state.IndexOf("complete",StringComparison.Ordinal)>=0){
                            loaded=true;ready.Set();code=0;
                            if(selfTest){
                                string media=await browser.ExecuteScriptAsync("Array.from(document.querySelectorAll('video')).map(v=>[v.currentSrc,v.readyState,v.videoWidth,v.currentTime].join('|')).join(';')");
                                Console.WriteLine("Verified hidden native WebView2 surface {0}x{1}; living world {2}; media {3}",layer.W,layer.H,state,media);
                                await browser.ExecuteScriptAsync("document.querySelector('button[data-view=forest]').click()");
                                await WaitBrowser(browser,"document.body.dataset.view==='forest' && document.getElementById('film').currentTime>.18 && document.getElementById('film').readyState>=2","forest decoding");
                                Console.WriteLine("Forest: "+await browser.ExecuteScriptAsync("document.getElementById('film').currentSrc+' '+document.getElementById('film').videoWidth"));
                                await browser.ExecuteScriptAsync("document.querySelector('button[data-view=eco]').click();document.getElementById('tool-micro').click();");
                                await WaitBrowser(browser,"document.body.dataset.view==='eco' && PondApp.mode==='micro'","microscope mode on the ecology map");
                                Console.WriteLine("Ecology map + microscope active: "+await browser.ExecuteScriptAsync("[document.body.dataset.view,PondApp.mode,PondApp.world.animals.length].join('|')"));
                                context.ExitThread();
                            }
                        }
                    }
                    if(loaded&&!selfTest&&browser!=null){
                        bool down=(GetAsyncKeyState(1)&0x8000)!=0;Pnt p;GetCursorPos(out p);
                        if(down&&!mouseDown)initial=p;
                        if(!down&&mouseDown&&Math.Abs(p.X-initial.X)<6&&Math.Abs(p.Y-initial.Y)<6&&p.X>=0&&p.Y>=0&&p.X<layer.W&&p.Y<layer.H){
                            var cls=Class(WindowFromPoint(p));
                            if(cls=="SysListView32"||cls=="SHELLDLL_DefView"||cls=="WorkerW"||cls=="Progman"){
                                string script="(function(){var x="+p.X+"*innerWidth/"+layer.W+",y="+p.Y+"*innerHeight/"+layer.H+",el=document.elementFromPoint(x,y);if(!el)return;var b=el.closest('button');if(b){b.click();return;} if(el.tagName==='CANVAS'){for(const type of ['pointerdown','pointerup'])el.dispatchEvent(new PointerEvent(type,{clientX:x,clientY:y,pointerId:1,button:0,bubbles:true}));}})()";
                                await browser.ExecuteScriptAsync(script);
                            }
                        }
                        mouseDown=down;
                    }
                }catch(Exception ex){fail(ex);}
            };
            tick.Start();Application.Run(context);tick.Stop();tick.Dispose();ready.Reset();
            if(controller!=null)controller.Close();context.Dispose();
        }
        DestroyWindow(holder);if(layer.Own)DestroyWindow(layer.Parent);
        if(error!=null)throw error;
        return code;
    }
    [STAThread]static int Main(string[] args){
        try{
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            string what=args.Length>0?args[0]:"status";
            if(what=="status"){bool live=Signaled("-ready");Console.WriteLine(live?"Ecology desktop active.":"Ecology desktop inactive.");return live?0:2;}
            if(what=="stop")return Stop()?0:1;
            if(what=="start")return Start();
            if(what=="selftest"){selfTest=true;if(args.Length!=2||!int.TryParse(args[1],out testPort)||testPort==17867||testPort<1024||testPort>65535)throw new ArgumentException("Self-test requires a separate ephemeral fixture port.");return Run();}
            if(what!="host")return 1;
            bool owner;using(var gate=new Mutex(true,Key+"-host",out owner))return owner?Run():0;
        }catch(Exception ex){if(!selfTest)Log(ex.ToString());Console.Error.WriteLine(ex);return 1;}
    }
}
