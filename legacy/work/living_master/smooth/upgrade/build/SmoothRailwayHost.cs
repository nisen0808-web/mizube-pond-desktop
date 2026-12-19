using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
internal static class RailwayHost {
    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string SceneRoot = Path.GetFullPath(Path.Combine(Base, ".."));
    static readonly string Key = SceneUpgrade.NewProtocol + BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(SceneRoot.ToUpperInvariant()))).Replace("-","").Substring(0,20);
    static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MizubePondRailway");
    static string LogPath { get { return Path.Combine(Data, "startup-smooth-v1.txt"); } }
    const int Child=0x40000000, ClipSiblings=0x04000000, ClipChildren=0x02000000, NoActivate=0x08000000, Transparent=0x20;
    static bool selfTest;
    static string testRoot;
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
    sealed class Layer{public IntPtr Parent,Above,Below;public int X,Y,W,H;public bool Own;}
    static Layer Locate(){
        var l=new Layer{W=GetSystemMetrics(0),H=GetSystemMetrics(1)};
        if(selfTest){
            l.W=7680;l.H=2160;
            l.Parent=CreateWindowEx(0,"STATIC","Offscreen railway verification",unchecked((int)0x80000000),-30000,-30000,l.W,l.H,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            l.Below=CreateWindowEx(0,"STATIC","Backdrop",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            l.Above=CreateWindowEx(0,"STATIC","Icon layer",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            SetWindowPos(l.Above,IntPtr.Zero,0,0,1,1,0x0010);
            l.Own=true;return l;
        }
        if(GetSystemMetrics(80)!=1)throw new InvalidOperationException("Multiple displays are connected. Choose the G9 in Lively or Wallpaper Engine, as described in the guide.");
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
    static bool Signaled(string suffix) {
        try { using(var ev=EventWaitHandle.OpenExisting(Key+suffix))return ev.WaitOne(0); }
        catch(WaitHandleCannotBeOpenedException){return false;}
    }
    static bool Stop() {
        try {using(var ev=EventWaitHandle.OpenExisting(Key+"-stop"))ev.Set();}
        catch(WaitHandleCannotBeOpenedException){return true;}
        for(int i=0;i<80;i++) {
            try {using(var ev=EventWaitHandle.OpenExisting(Key+"-stop")){}}
            catch(WaitHandleCannotBeOpenedException){return true;}
            Thread.Sleep(100);
        }
        return false;
    }
    static int Start() {
        if(Signaled("-ready"))return 0;
        Directory.CreateDirectory(Data);
        var start=new ProcessStartInfo(Path.Combine(Base,"MizubeDesktop.exe"),"host") {
            UseShellExecute=false,WorkingDirectory=Base,CreateNoWindow=true
        };
        using(var proc=Process.Start(start)) {
            for(int i=0;i<400;i++) {
                if(Signaled("-ready")){Console.WriteLine("水边的电车已在桌面运行。");return 0;}
                if(proc.HasExited) {
                    if(proc.ExitCode==0 && Signaled("-ready"))return 0;
                    throw new InvalidOperationException(File.Exists(LogPath)?File.ReadAllText(LogPath):"无法启动桌面视图。");
                }
                Thread.Sleep(125);
            }
            Stop();
            throw new InvalidOperationException("加载超时。请先用 Preview.cmd 检查本地画面。");
        }
    }

    static int Run() {
        string root=selfTest?testRoot:SceneRoot;
        if(!File.Exists(Path.Combine(root,"index.html")))throw new FileNotFoundException("请完整解压 ZIP，再打开桌面。");
        string tag=selfTest?Key+"-test-"+Process.GetCurrentProcess().Id:Key;
        var layer=Locate();
        IntPtr holder=IntPtr.Zero;
        CoreWebView2Controller controller=null;
        try {
            holder=CreateWindowEx(NoActivate|Transparent,"STATIC","Mizube Pond Railway",
                Child|ClipChildren|ClipSiblings,layer.X,layer.Y,layer.W,layer.H,layer.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(holder==IntPtr.Zero || !SetWindowPos(holder,layer.Above,layer.X,layer.Y,layer.W,layer.H,0x0050) || !Good(holder,layer))
                throw new InvalidOperationException("Windows Explorer 未提供稳定的图标下层，已撤销加载。");
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,tag+"-stop"))
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,tag+"-ready"))
            using(var timer=new System.Windows.Forms.Timer {Interval=180})
            using(var context=new ApplicationContext()) {
                Exception error=null;
                DateTime began=DateTime.UtcNow;
                bool started=false,loaded=false,checking=false,exiting=false;
                CoreWebView2 browser=null;
                Action<Exception> fail=delegate(Exception e){if(!exiting){exiting=true;error=e;context.ExitThread();}};
                timer.Tick+=async delegate {
                    if(exiting)return;
                    try {
                        if(stop.WaitOne(0)){exiting=true;context.ExitThread();return;}
                        if(!Good(holder,layer))throw new InvalidOperationException("桌面图层已变化。重新运行 Apply-Wallpaper.cmd 可再次载入。");
                        if(!loaded && (DateTime.UtcNow-began).TotalSeconds>43)throw new TimeoutException("等待壁纸完成加载超时。");
                        if(!started) {
                            started=true;
                            string profile=selfTest?Path.Combine(Path.GetTempPath(),"Mizube-offscreen-"+Guid.NewGuid().ToString("N")):Path.Combine(Data,"WebView2SmoothV1");
                            var options=new CoreWebView2EnvironmentOptions();
                            var env=await CoreWebView2Environment.CreateAsync(null,profile,options);
                            if(exiting)return;
                            controller=await env.CreateCoreWebView2ControllerAsync(holder);
                            if(exiting)return;
                            controller.Bounds=new Rectangle(0,0,layer.W,layer.H);
                            controller.IsVisible=true;
                            browser=controller.CoreWebView2;
                            browser.Settings.AreDefaultContextMenusEnabled=false;
                            browser.Settings.AreDevToolsEnabled=false;
                            browser.Settings.IsStatusBarEnabled=false;
                            browser.Settings.IsZoomControlEnabled=false;
                            browser.SetVirtualHostNameToFolderMapping("mizube-smooth-v1.test",root,CoreWebView2HostResourceAccessKind.DenyCors);
                            browser.NavigationStarting+=(s,e)=>{if(e.Uri!="https://mizube-smooth-v1.test/index.html")e.Cancel=true;};
                            browser.NewWindowRequested+=(s,e)=>e.Handled=true;
                            browser.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess)fail(new InvalidOperationException("网页加载失败："+e.WebErrorStatus));};
                            browser.ProcessFailed+=(s,e)=>fail(new InvalidOperationException("网页渲染进程中断："+e.ProcessFailedKind));
                            browser.Navigate("https://mizube-smooth-v1.test/index.html");
                        }
                        if(browser!=null&&!loaded&&!checking) {
                            checking=true;
                            string state;
                            try {state=await browser.ExecuteScriptAsync("document.documentElement.dataset.wallpaperReady === '1'");}
                            finally {checking=false;}
                            if(state=="true") {
                                loaded=true;ready.Set();
                                if(selfTest) {
                                    Console.WriteLine("Offscreen Windows host OK: physical bounds={0}x{1}; CSS viewport/DPR = {2}; scene-ready=1; sibling order verified.",
                                      layer.W,layer.H,await browser.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio].join('/')"));
                                    exiting=true;context.ExitThread();
                                } else timer.Interval=900;
                            }
                        }
                        if(loaded&&!selfTest&&GetSystemMetrics(80)==1 && controller!=null) {
                            int w=GetSystemMetrics(0),h=GetSystemMetrics(1);
                            if(w!=layer.W || h!=layer.H) {
                                var origin=new Pnt();MapWindowPoints(IntPtr.Zero,layer.Parent,ref origin,1);
                                layer.W=w;layer.H=h;
                                SetWindowPos(holder,layer.Above,origin.X,origin.Y,w,h,0x0010);
                                controller.Bounds=new Rectangle(0,0,w,h);
                            }
                        } else if(loaded&&!selfTest&&GetSystemMetrics(80)!=1) {
                            throw new InvalidOperationException("显示器布局已变化，请在 Lively 或 Wallpaper Engine 选择目标屏幕。");
                        }
                    } catch(Exception ex) {fail(ex);}
                };
                timer.Start();Application.Run(context);timer.Stop();exiting=true;ready.Reset();
                if(error!=null)throw error;
            }
        } finally {
            if(controller!=null)controller.Close();
            if(holder!=IntPtr.Zero && IsWindow(holder))DestroyWindow(holder);
            if(layer.Own&&IsWindow(layer.Parent))DestroyWindow(layer.Parent);
        }
        return 0;
    }

    [STAThread] static int Main(string[] args) {
        try {
            return SceneUpgrade.Dispatch(args,Execute,Stop,Path.Combine(Base,"MizubeDesktop.exe"));
        } catch(Exception ex) {
            Console.Error.WriteLine(ex.Message);return 1;
        }
    }
    static int Execute(string[] args) {
        try {
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            string action=args.Length>0?args[0]:"";
            if(action=="selftest" && args.Length==2){selfTest=true;testRoot=Path.GetFullPath(args[1]);return Run();}
            if(action=="status"){Console.WriteLine(Signaled("-ready")?"active":"inactive");return Signaled("-ready")?0:2;}
            if(action=="host"){bool owner;using(var mutex=new Mutex(true,Key+"-host",out owner))return owner?Run():0;}
            if(action=="restore") {
                if(!Stop())throw new InvalidOperationException("桌面窗口尚未退出，请稍后重试。");
                return Wallpaper.EngineAction(args);
            }
            if(action!="apply")return 2;
            if(!File.Exists(Path.Combine(SceneRoot,"index.html"))||!File.Exists(Path.Combine(SceneRoot,"project.json")))
                throw new FileNotFoundException("请将整个 ZIP 解压到一个文件夹，再运行 Apply-Wallpaper.cmd。");
            string tempRoot=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if((SceneRoot.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar).StartsWith(tempRoot,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("当前是临时解压目录。请将整个 ZIP 解压到正式的壁纸文件夹，再运行 Apply-Wallpaper.cmd。");
            if(Signaled("-ready"))return 0;
            bool engine=false;
            try {Engine.RunningHost();engine=true;}catch(InvalidOperationException){}
            if(engine && GetSystemMetrics(80)>1 && args.Length==1)
                throw new InvalidOperationException("检测到多个显示器，请在 Wallpaper Engine 选择 G9，或运行 Apply-Wallpaper.cmd 屏幕编号（从 0 开始）。");
            if(engine)return Wallpaper.EngineAction(args);
            if(args.Length>1)throw new ArgumentException("指定显示器编号时，请先打开 Wallpaper Engine。");
            return Start();
        } catch(Exception ex) {
            if(args.Length>0&&args[0]=="host") {
                try{Directory.CreateDirectory(Data);File.WriteAllText(LogPath,ex.Message);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
internal sealed class DesktopRecord {
    public string Original { get; set; }
    public string Installed { get; set; }
}

internal sealed class Engine {
    public readonly string Exe;
    readonly string config;
    readonly int monitor;
    internal const string Unavailable = "没有取得 Wallpaper Engine 的当前壁纸。请先在 Windows 通知区启动 Wallpaper Engine，再运行桌面入口。";

    public Engine(string exe, int display) {
        Exe = exe;
        config = Path.Combine(Path.GetDirectoryName(exe), "config.json");
        monitor = display;
    }

    public static string RunningHost() {
        int session = Process.GetCurrentProcess().SessionId;
        foreach (string name in new[] { "wallpaper64", "wallpaper32" }) {
            foreach (Process process in Process.GetProcessesByName(name)) {
                using (process) {
                    try {
                        if (process.SessionId == session && File.Exists(process.MainModule.FileName))
                            return process.MainModule.FileName;
                    } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                }
            }
        }
        throw new InvalidOperationException(Unavailable);
    }

    public string Control(string command, int timeout) {
        var start = new ProcessStartInfo(Exe, "-control " + command + " -monitor " + monitor) {
            WorkingDirectory = Path.GetDirectoryName(Exe), CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        using (Process process = Process.Start(start)) {
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeout)) {
                try { process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                return null;
            }
            if (process.ExitCode != 0 || !output.Wait(500) || !errors.Wait(500)) return null;
            return output.Result.Trim('\uFEFF','\0','\r','\n',' ','"');
        }
    }

    static IDictionary<string,object> Dict(object value) {
        return value as IDictionary<string,object>;
    }

    static object Field(object obj, string key) {
        var map = Dict(obj);
        object value;
        return map != null && map.TryGetValue(key, out value) ? value : null;
    }

    // Configuration is a read-only fallback for hosts that do not echo their IPC output.
    public string Saved() {
        try {
            if (!File.Exists(config)) return null;
            var map = Dict(new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(File.ReadAllText(config)));
            if (map == null) return null;
            var accounts = map.Where(kv => Field(Field(kv.Value, "general"), "wallpaperconfig") != null).ToArray();
            var matching = accounts.Where(kv => String.Equals(kv.Key, Environment.UserName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matching.Length != 0) accounts = matching;
            if (accounts.Length != 1) return null;
            var state = Field(Field(accounts[0].Value, "general"), "wallpaperconfig");
            var selected = Dict(Field(state, "selectedwallpapers"));
            if (selected == null) return null;
            if (selected.Count == 0 && monitor == 0) return "";
            var selection = Field(selected, "Monitor" + monitor);
            var previous = Field(selection, "file") as string;
            return previous != null && Path.IsPathRooted(previous) ? Path.GetFullPath(previous) : null;
        } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
          catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
    }

    static string ParseReply(string text) {
        if (text == null || text.Length == 0) return text;
        foreach (string line in text.Split(new[]{'\n','\r'}, StringSplitOptions.RemoveEmptyEntries).Reverse()) {
            string path = line.Trim().Trim('"');
            if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        }
        return null;
    }

    public string Current() {
        string live = ParseReply(Control("getWallpaper", 1600));
        // Some GUI builds return no stdout even with an active file.
        return !String.IsNullOrEmpty(live) ? live : Saved();
    }

    public bool Confirm(string target) {
        var elapsed = Stopwatch.StartNew();
        do {
            if (Wallpaper.Same(Current(), target)) return true;
            Thread.Sleep(200);
        } while (elapsed.ElapsedMilliseconds < 5000);
        return false;
    }

    public void Select(string file) {
        string command = file.Length == 0 ? "closeWallpaper" : "openWallpaper -file \"" + file + "\"";
        Control(command, 4000);
        if (!Confirm(file))
            throw new InvalidOperationException("Wallpaper Engine 尚未确认切换。可以在通知区查看当前壁纸；原壁纸记录已保留。");
    }
}

internal static class Wallpaper {
    static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public static bool Same(string first, string second) {
        if (first == null || second == null) return false;
        if (first.Length == 0 || second.Length == 0) return first == second;
        first = Path.GetFullPath(first); second = Path.GetFullPath(second);
        if (Paths.Equals(first, second)) return true;
        if (!Paths.Equals(Path.GetDirectoryName(first), Path.GetDirectoryName(second))) return false;
        string manifest = Paths.Equals(Path.GetFileName(first),"project.json") ? first : Paths.Equals(Path.GetFileName(second),"project.json") ? second : null;
        if (manifest == null || !File.Exists(manifest)) return false;
        var obj = Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(manifest));
        object value;
        if (!obj.TryGetValue("file", out value) || !(value is string)) return false;
        string entry = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest),(string)value));
        return Paths.Equals(entry, Paths.Equals(first,manifest) ? second : first);
    }

    public static void Run(Engine engine, string action, string target, string record) {
        DesktopRecord remembered = File.Exists(record) ? Json.Deserialize<DesktopRecord>(File.ReadAllText(record)) : null;
        if (remembered != null && (remembered.Original == null || String.IsNullOrEmpty(remembered.Installed)))
            throw new IOException("还原记录不完整。可以在 Wallpaper Engine 中手动选择原壁纸。");
        if (action == "restore" && remembered == null) { Console.WriteLine("这块屏幕没有水边日和的还原记录。"); return; }
        string current = engine.Current();
        if (current == null) throw new InvalidOperationException(Engine.Unavailable);

        if (action == "restore") {
            if (!Same(current, remembered.Installed)) {
                if (Same(current,remembered.Original)) File.Delete(record);
                Console.WriteLine("当前屏幕已经选择了其他壁纸。");
                return;
            }
            if (remembered.Original.Length != 0 && !File.Exists(remembered.Original))
                throw new FileNotFoundException("原壁纸文件已移动，请在 Wallpaper Engine 中手动选择。", remembered.Original);
            engine.Select(remembered.Original);
            File.Delete(record);
            Console.WriteLine("原壁纸已恢复。");
            return;
        }
        if (Same(current,target)) { Console.WriteLine("水边日和已选中。"); return; }
        if (!File.Exists(target) || !File.Exists(Path.Combine(Path.GetDirectoryName(target), "index.html")))
            throw new FileNotFoundException("请完整解压桌面包，再打开 Set-Desktop.cmd。");
        string previous = remembered != null && Same(current,remembered.Installed) ? remembered.Original : current;
        if (previous.Length != 0 && !File.Exists(previous))
            throw new FileNotFoundException("当前壁纸的原文件不可用。可先双击 Preview.cmd 试玩。", previous);
        string temp = record + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, Json.Serialize(new DesktopRecord { Original = previous, Installed = target }), new UTF8Encoding(false));
        if (File.Exists(record)) File.Replace(temp, record, null); else File.Move(temp, record);
        engine.Select(target);
        Console.WriteLine("水边日和已设为桌面。");
    }

    public static int EngineAction(string[] args) {
        try {
            if (args.Length < 1 || args.Length > 2 || (args[0] != "apply" && args[0] != "restore"))
                throw new ArgumentException("Usage: PondWallpaper apply|restore [monitor]");
            int monitor = 0;
            if (args.Length == 2 && (!Int32.TryParse(args[1], out monitor) || monitor < 0 || monitor > 63))
                throw new ArgumentException("显示器编号从 0 开始。");
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MizubePondRailway");
            string record = Path.Combine(data,"previous-" + monitor + ".json");
            if (args[0] == "restore" && !File.Exists(record)) { Console.WriteLine("这块屏幕没有水边日和的还原记录。"); return 0; }
            var engine = new Engine(Engine.RunningHost(), monitor);
            Directory.CreateDirectory(data);
            using (var guard = File.Open(record + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) {
                Run(engine,args[0],Path.Combine(RailwayHost.SceneRoot,"project.json"),record);
            }
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
