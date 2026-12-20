// Windows 10 / 11. Window operations and presentation stay on the STA.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public static partial class Host
{
    const string Title = "水边的电车";
    const int Layered=0x80000, NoRedirect=0x200000, Transparent=0x20, NoActivate=0x08000000;
    const int Child=0x40000000, Disabled=0x08000000, WS_ClipChildren=0x02000000;
    const uint NoActivation=0x10, NoChange=0x400, Show=0x40, Hide=0x80, KeepZ=4;
    static readonly IntPtr Z=IntPtr.Zero;
    static readonly string Key=@"Local\Mizube.FourTrains." + WindowsIdentity.GetCurrent().User.Value;
    static readonly string[] Trains={"海蓝电车","朱红电车","蓝白新干线","绯红新干线"};
    static readonly double[] Marks={9.1,81.1,153.45,227.45};
    static readonly int[] Rates=DesktopPreferences.Rates;
    static readonly Color Paper=Color.FromArgb(246,248,242);
    static readonly Color Teal=Color.FromArgb(21,53,55);
    static readonly Color Mint=Color.FromArgb(160,234,213);
    static Icon emblem;
    [StructLayout(LayoutKind.Sequential)] struct RC {public int l,t,r,b;}
    [StructLayout(LayoutKind.Sequential)] struct XY {public int x,y;}
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint msg; public IntPtr w,l; public uint time; public XY pt; public uint reserved; }
    [StructLayout(LayoutKind.Explicit,Size=220)] struct Mode {
        [FieldOffset(68)] public ushort size;
        [FieldOffset(184)] public int rate;
    }
    // Packed DWM_TIMING_INFO. Only its leading refresh rational is needed.
    [StructLayout(LayoutKind.Explicit,Size=292)] struct CompositionTiming {
        [FieldOffset(0)] public uint size;
        [FieldOffset(4)] public uint numerator;
        [FieldOffset(8)] public uint denominator;
    }
    [DllImport("dwmapi.dll")] static extern int DwmGetCompositionTimingInfo(IntPtr hwnd,ref CompositionTiming timing);
    delegate bool WindowEnum(IntPtr h, IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c,string t);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string c,string t);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string device,int mode,ref Mode d);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int len);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowEnum cb,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int dir);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RC r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RC r);
    [DllImport("user32.dll")] static extern int MapWindowPoints(IntPtr from,IntPtr to,ref XY pt,uint n);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr insert,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PeekMessage(out MSG msg,IntPtr h,uint min,uint max,uint remove);
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr[] handles,uint ms,uint mask,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWaitableTimerEx(IntPtr attr,string name,uint flags,uint access);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h,out p); return p; }
    static string Class(IntPtr h) { var s=new StringBuilder(128); GetClassName(h,s,s.Capacity);return s.ToString(); }
    static IntPtr ChildOf(IntPtr h,string cls) { return h==Z?Z:FindWindowEx(h,Z,cls,null); }
    static bool Follows(IntPtr top,IntPtr below) {
        if (top==Z || below==Z) return false;
        for(int n=0;n<512;n++) {
            top=GetWindow(top,2);
            if(top==Z)return false;
            if(top==below)return true;
        }
        return false;
    }
    static int Hz(string device) {
        var m=new Mode{size=220};
        return EnumDisplaySettings(device,-1,ref m) && m.rate>1 ? m.rate:60;
    }
    static double RefreshRate(Screen display) {
        int mode=Hz(display.DeviceName);
        // EnumDisplaySettings can round 119.88 Hz down to 119. The global
        // compositor rational is only useful on a matching primary display.
        if(display.Primary) {
            var timing=new CompositionTiming{size=292};
            if(DwmGetCompositionTimingInfo(Z,ref timing)==0 && timing.denominator>0) {
                double rate=timing.numerator/(double)timing.denominator;
                if(Math.Abs(rate-mode)<1.05)return rate;
            }
        }
        double path=DisplayTiming.PathRate(display.DeviceName,mode);
        return path>0?path:mode;
    }
    static double Cadence(double refresh,int cap,bool software,out int sync) {
        // Keep every frame on screen for an integral number of refreshes.
        // For example 144 Hz capped at 120 targets 72 fps, not 120/144 judder.
        int ceiling=software?30:(cap==0?240:cap);
        // A 120.001 Hz timing must not drop a nominal 120 Hz panel to 60.
        // Tolerate 0.05% clock drift but still enforce the absolute deadline.
        sync=Math.Max(1,(int)Math.Ceiling(refresh/(ceiling*1.0005)));
        return Math.Max(1.0/ceiling,sync/refresh);
    }
    static double FixedCadence(double refresh,int cap,bool software,out int sync) {
        int ceiling=software?30:(cap==0?240:cap);
        double fps=Math.Min(refresh,ceiling);
        // Wait for an integral number of compositor refreshes if possible.
        // Fractional limits also use the high-resolution application deadline.
        int divisor=(int)Math.Round(refresh/fps);
        sync=divisor>=1 && divisor<=4 && Math.Abs(refresh-fps*divisor)<1.05 ? divisor:1;
        return Math.Max(1/fps,sync/refresh);
    }
    // DwmFlush follows the primary compositor. Follow steady clock errors
    // without feeding its per-frame wake jitter into the scene clock.
    static double AlignDeadline(double deadline,double period,double wake,
                          bool even,bool secondary,bool waited,double elapsed,double previous=0) {
        if(!even || !waited || period<=0)return deadline;
        double delta=wake-deadline;
        if(secondary)return Math.Abs(delta)<.30*period?wake:deadline;
        // Ignore stalls and immediate returns. A stable sequence of wakes
        // can start out of phase, e.g. following a seek or unpause.
        if(elapsed<.03*period || elapsed>1.40*period || Math.Abs(delta)>=.97*period)return deadline;
        bool steady=previous>0 && Math.Abs(wake-previous-period)<.12*period;
        if(!steady && (Math.Abs(delta)>=.30*period || elapsed<.40*period))return deadline;
        double limit=.001*period;
        return deadline+Math.Max(-limit,Math.Min(limit,delta/16));
    }
    static int TrainCap(double t,int cap) {
        return Renderer.PlaybackCap(t,cap);
    }
    static Screen Display(string device) {
        if(!String.IsNullOrEmpty(device)) foreach(Screen s in Screen.AllScreens)
            if(s.DeviceName==device) return s;
        return Screen.PrimaryScreen;
    }

    // In raised mode Explorer paints to a separate WorkerW *child*. Regular
    // WorkerW desktops instead have two top-level windows. Never fall back to
    // a floating window or change the style/z-order of any Explorer window.
    sealed class Desk {
        public IntPtr prog, parent, icons, backing, iconRoot;
        public bool Raised {get{return backing!=Z;}}
        public bool Ready {
            get {
                if(!IsWindow(prog)||!IsWindow(parent)||!IsWindow(icons)|| !IsWindowVisible(parent))return false;
                if(Raised) return GetParent(icons)==parent && GetParent(backing)==parent && Follows(icons,backing);
                return GetParent(icons)==iconRoot && Follows(iconRoot,parent);
            }
        }
        public bool Contains(IntPtr h) {
            return h!=Z && IsWindow(h) && GetParent(h)==parent && Ready &&
                (!Raised || (Follows(icons,h) && Follows(h,backing)));
        }
        public static Desk Locate(IntPtr prog) {
            if(prog==Z)return null;
            var owner=Pid(prog);
            IntPtr icons=ChildOf(prog,"SHELLDLL_DefView");
            IntPtr back=ChildOf(prog,"WorkerW");
            if(icons!=Z && back!=Z && Pid(icons)==owner && Pid(back)==owner && Follows(icons,back))
                return new Desk {prog=prog,parent=prog,icons=icons,backing=back,iconRoot=prog};
            Desk result=null;
            EnumWindows(delegate(IntPtr top,IntPtr unused) {
                if(Pid(top)!=owner || (top!=prog && Class(top)!="WorkerW"))return true;
                IntPtr view=ChildOf(top,"SHELLDLL_DefView");
                if(view==Z || Pid(view)!=owner || (top==prog && (GetWindowLong(prog,-20)&NoRedirect)!=0)) return true;
                for(IntPtr w=GetWindow(top,2);w!=Z;w=GetWindow(w,2)) {
                    if(Pid(w)!=owner||Class(w)!="WorkerW"||!IsWindowVisible(w)||ChildOf(w,"SHELLDLL_DefView")!=Z)continue;
                    RC r; if(!GetClientRect(w,out r) || r.r<64 || r.b<64)continue;
                    result=new Desk{prog=prog,parent=w,iconRoot=top,icons=view};return false;
                }
                return true;
            },Z);
            return result;
        }
        public static void Request(IntPtr prog) {
            IntPtr ignored;
            SendMessageTimeout(prog,0x052C,new IntPtr(13),new IntPtr(1),2,1000,out ignored);
        }
        public static void Probe() {
            foreach(Screen s in Screen.AllScreens)
                Console.WriteLine("{0} {1} {2} Hz primary={3}",s.DeviceName,s.Bounds,Hz(s.DeviceName),s.Primary);
            var p=FindWindow("Progman",null); var d=Locate(p);
            Console.WriteLine("Progman={0:X} exStyle=0x{1:X} DefView={2:X} WorkerW={3:X}",p.ToInt64(),GetWindowLong(p,-20),
                ChildOf(p,"SHELLDLL_DefView").ToInt64(),ChildOf(p,"WorkerW").ToInt64());
            Console.WriteLine("Shell (read only) = "+(d==null?"not raised or unavailable":d.Raised?"raised":"classic"));
        }
    }

    sealed class Surface : NativeWindow, IDisposable {
        public readonly Desk desk;
        public Rectangle bounds { get; private set; }
        public Surface(Desk d,Rectangle b) {
            if(d==null || !d.Ready)throw new InvalidOperationException("图标下方的桌面图层暂时不可用。");
            desk=d;
            var cp=new CreateParams {Parent=d.parent,Caption="Mizube • Four Trains",Width=b.Width,Height=b.Height,
                Style=Child|Disabled|WS_ClipChildren, ExStyle=NoActivate|Transparent|(d.Raised?Layered:0)};
            try {
                CreateHandle(cp);
                if(d.Raised && !SetLayeredWindowAttributes(Handle,0,255,2)) throw new Win32Exception();
                Place(b,false);
            } catch(Win32Exception failure){
                Dispose();
                if(failure.NativeErrorCode==5)throw new LayerDenied66(d.parent,failure);
                throw;
            } catch {Dispose();throw;}
        }
        public bool Aligned(Rectangle b) {
            return bounds==b && desk.Contains(Handle) && AlignedAt(b);
        }
        public void Place(Rectangle b,bool show) {
            XY o = new XY{x=b.Left,y=b.Top};
            MapWindowPoints(Z,desk.parent,ref o,1);
            RC rect;
            if(!GetClientRect(desk.parent,out rect) || o.x< -1 || o.y< -1 ||
                o.x+b.Width>rect.r+1 || o.y+b.Height>rect.b+1)
                throw new InvalidOperationException("桌面图层尺寸与显示器不匹配。");
            if(!SetWindowPos(Handle,desk.Raised?desk.icons:Z,o.x,o.y,b.Width,b.Height,NoActivation|NoChange|(show?Show:Hide)))
                throw new Win32Exception();
            if(!desk.Contains(Handle) || (show&&!AlignedAt(b))) throw new InvalidOperationException("无法确认桌面图标的位置。");
            bounds=b;
        }
        bool AlignedAt(Rectangle b) {
            RC r;
            return IsWindowVisible(Handle) && GetWindowRect(Handle,out r) && Math.Abs(r.l-b.Left)<=1 &&
                Math.Abs(r.t-b.Top)<=1 && Math.Abs(r.r-b.Right)<=1 && Math.Abs(r.b-b.Bottom)<=1;
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x84) {m.Result=new IntPtr(-1);return;} // HTTRANSPARENT
            if(m.Msg==0x14) {m.Result=new IntPtr(1);return;}
            if(m.Msg==0x21) {m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }
        public void Dispose() {
            if(Handle!=Z&&IsWindow(Handle)) {
                SetWindowPos(Handle,Z,0,0,0,0,NoActivation|KeepZ|Hide|3);
                DestroyHandle();
            }
        }
    }

    sealed class Clock : IDisposable {
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly IntPtr timer;
        readonly IntPtr[] handles;
        public double Now {get{return watch.ElapsedTicks/(double)Stopwatch.Frequency;}}
        public Clock() {
            timer=CreateWaitableTimerEx(Z,null,2,0x1f0003);
            if(timer==Z) timer=CreateWaitableTimerEx(Z,null,0,0x1f0003);
            handles=new IntPtr[]{timer};
        }
        public void Wait(double seconds) {
            if(seconds<=0)return;
            long due=-(long)Math.Max(1,seconds*10000000.0);
            bool set=timer!=Z && SetWaitableTimer(timer,ref due,0,Z,Z,false);
            MsgWaitForMultipleObjectsEx(set?1u:0u,handles,(uint)Math.Ceiling(seconds*1000+1),0x04FF,4);
        }
        // A paused scene has no frame deadline. Wait on the message queue
        // without arming a high-resolution timer for each idle interval.
        public void Rest(double seconds){
            if(seconds<=0)return;
            MsgWaitForMultipleObjectsEx(0,null,(uint)Math.Ceiling(seconds*1000),0x04FF,4);
        }
        public void Dispose(){if(timer!=Z)CloseHandle(timer);}
    }

    sealed class View : Panel {
        public View() {SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint,true);Dock=DockStyle.Fill;}
        protected override void OnPaintBackground(PaintEventArgs e){}
    }

    sealed class Scrubber : Control {
        readonly Runner runner;
        int pointer=-1;
        public Scrubber(Runner r) {
            runner=r;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
            Dock=DockStyle.Bottom;Cursor=Cursors.Hand;BackColor=Teal;
            AccessibleName="五分钟循环进度";TabStop=false;
        }
        public void UpdateTime(double t) {
            int x=(int)Math.Round((Width-1)*t/300.0);
            if(x!=pointer){pointer=x;Invalidate();}
        }
        protected override void OnPaint(PaintEventArgs e) {
            int line=Math.Max(2,Height/4),y=Height/2-line/2;
            using(var track=new SolidBrush(Color.FromArgb(64,102,103)))
            using(var full=new SolidBrush(Mint))
            using(var point=new SolidBrush(Color.FromArgb(249,199,121))) {
                e.Graphics.FillRectangle(track,0,y,Width,line);
                e.Graphics.FillRectangle(full,0,y,Math.Max(0,pointer),line);
                for(int i=1;i<4;++i)e.Graphics.FillRectangle(point,i*Width/4,y-2,2,line+4);
                int d=Height-3;
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(full,pointer-d/2,1,d,d);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Left){Capture=true;MoveTo(e.X);}
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if(Capture&&e.Button==MouseButtons.Left)MoveTo(e.X);
        }
        void MoveTo(int x){runner.Seek(Math.Max(0,Math.Min(299.999,x*300.0/Math.Max(1,Width-1))));}
    }

    sealed class Player : Form {
        // The first five entries are reached with 5–9. Use the full meadow
        // clock here: the third butterfly visit is in the next railway lap.
        static readonly double[] SceneTimes={63.8,207.8,380.8,144,.5,32,93};
        static readonly string[] SceneNames={"兔兔打哈欠","兔兔甩头","兔兔起身抖毛","小龟上岸","一家三口","小龟爬上草地","小龟回到水里"};
        readonly ContextMenuStrip scenes=new ContextMenuStrip{ShowImageMargin=false};
        public readonly View surface=new View();
        readonly Label time=new Label();
        readonly Scrubber progress;
        readonly Button[] buttons=new Button[4];
        readonly Button play;
        readonly Runner run;
        readonly Font normal;
        int active=-2, stamp=-1;
        bool wasPaused;
        Button AddButton(FlowLayoutPanel line,string name,int width,Action click) {
            var btn=new Button{FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(39,75,76),ForeColor=Paper,
                Text=name,Margin=new Padding(0,0,6,0),Size=new Size(width,32),TabStop=false,Cursor=Cursors.Hand};
            btn.FlatAppearance.BorderSize=0;btn.FlatAppearance.MouseOverBackColor=Color.FromArgb(48,102,100);
            btn.Click+=delegate{click();surface.Focus();};
            line.Controls.Add(btn);return btn;
        }
        public Player(Runner owner) {
            run=owner;
            Text=Title+"   ·   预览     1–4 列车     5–7 兔兔     8 小龟     9 一家三口     右键选择场景";
            Icon=emblem;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Teal;
            KeyPreview=true;
            AutoScaleMode=AutoScaleMode.None;
            int dpi;
            using(Graphics g=CreateGraphics())dpi=(int)Math.Round(g.DpiX);
            float scale=Math.Max(1,dpi/96f);
            var desktop=Screen.PrimaryScreen.WorkingArea;
            scale=Math.Min(scale,Math.Max(.8f,(desktop.Width-60)/820f));
            normal=new Font("Microsoft YaHei UI",13*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            Font=normal;
            scenes.Font=normal;
            for(int i=0;i<SceneTimes.Length;i++) {
                int scene=i;
                if(i==5)scenes.Items.Add(new ToolStripSeparator());
                var item=new ToolStripMenuItem(SceneNames[i],null,delegate{run.SeekScene(SceneTimes[scene]);});
                item.ShortcutKeyDisplayString=i<5?(i+5).ToString():(i==5?"F8":"0");
                scenes.Items.Add(item);
            }
            surface.ContextMenuStrip=scenes;
            int w=Math.Min((int)(1450*scale),(int)(desktop.Width*.91));
            var line=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=46,BackColor=Teal,
                FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Padding=new Padding(10,4,10,10)};
            play=AddButton(line,"暂停",62,owner.Toggle);
            for(int i=0;i<4;i++) {
                int index=i;
                buttons[i]=AddButton(line,(i+1)+"  "+Trains[i],104,delegate{owner.Seek(Marks[index]);});
            }
            time.Size=new Size(114,32);time.Margin=new Padding(0,0,6,0);
            time.ForeColor=Mint;time.TextAlign=ContentAlignment.MiddleCenter;
            line.Controls.Add(time);
            var gap=new Label{Size=new Size(0,32),Margin=Padding.Empty,Padding=new Padding(0,0,20,0),ForeColor=Color.FromArgb(164,195,190),
                TextAlign=ContentAlignment.MiddleRight,AutoEllipsis=true};
            line.Controls.Add(gap);
            var apply=AddButton(line,"设为桌面",102,delegate{
                try {
                    using(Process p=Process.Start(new ProcessStartInfo(Application.ExecutablePath){
                        Arguments="--desktop"+(Renderer.EfficientGraphics?" --efficient":"")+(Renderer.UseBc7?" --bc7":""),UseShellExecute=false,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,
                        CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})) {}
                    Close();
                }catch(Exception ex){MessageBox.Show(this,ex.Message,Title);}
            });
            apply.BackColor=Color.FromArgb(249,199,121);apply.ForeColor=Teal;
            apply.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,216,153);
            apply.Margin=Padding.Empty;
            line.Scale(new SizeF(scale,scale));
            line.SizeChanged+=delegate{
                int free=line.ClientSize.Width-line.Padding.Horizontal;
                foreach(Control c in line.Controls)if(c!=gap)free-=c.Width+c.Margin.Horizontal;
                gap.Width=Math.Max(0,free);
                gap.Text=free>=320*scale?"空格暂停    ← → 前后 5 秒    拖动进度条":"";
            };
            progress=new Scrubber(owner){Height=(int)(12*scale)};
            MinimumSize=new Size((int)(786*scale),(int)(275*scale));
            ClientSize=new Size(w,(int)Math.Round(w*9.0/32)+line.Height+progress.Height);
            Controls.Add(surface); Controls.Add(progress); Controls.Add(line);
            surface.MouseDoubleClick+=delegate{run.Toggle();};
            surface.SizeChanged+=delegate{run.dirty=true;};
            Resize+=delegate{run.dirty=true;};
            FormClosed+=delegate{run.End();};
        }
        public void ShowTime(double t,bool paused) {
            progress.UpdateTime(t);
            int sec=(int)t,slot=sec/75;
            if(t-slot*75>(slot<2?16:6))slot=-1;
            if(sec!=stamp) {
                stamp=sec;
                time.Text=String.Format("{0:00}:{1:00} / 05:00",sec/60,sec%60);
            }
            if(paused!=wasPaused){play.Text=paused?"播放":"暂停";wasPaused=paused;}
            if(slot!=active) {
                active=slot;
                for(int i=0;i<4;i++){
                    buttons[i].BackColor=i==slot?Color.FromArgb(47,111,106):Color.FromArgb(39,75,76);
                    buttons[i].ForeColor=i==slot?Mint:Paper;
                }
            }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Space){run.Toggle();return true;}
            if(key==Keys.Escape){Close();return true;}
            if(key>=Keys.NumPad1&&key<=Keys.NumPad9)key=Keys.D1+((int)key-(int)Keys.NumPad1);
            if(key>=Keys.D1&&key<=Keys.D4){run.Seek(Marks[(int)key-(int)Keys.D1]);return true;}
            if(key>=Keys.D5&&key<=Keys.D9){run.SeekScene(SceneTimes[(int)key-(int)Keys.D5]);return true;}
            if(key==Keys.D0||key==Keys.NumPad0){run.SeekScene(SceneTimes[6]);return true;}
            if(key==Keys.F8){run.SeekScene(SceneTimes[5]);return true;}
            if(key==Keys.Left||key==Keys.Right){run.SeekScene(key==Keys.Left?-5:5,true);return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if(disposing){scenes.Dispose();if(normal!=null)normal.Dispose();}
        }
    }

    static string RateName(int v) { return v==0?"自动（跟随刷新率）":v+" 帧/秒"; }
    internal static bool Defer54(bool fullyCovered,bool checkApplications,bool held){
        return fullyCovered || (checkApplications && held);
    }
    internal static bool Protection67(int limit,bool timer,bool growth){
        return limit>0 || timer || growth;
    }
    internal static bool CheckApps67(bool pause,bool afterSaver,bool started,bool hasRenderer){
        return pause && (afterSaver || !started || !hasRenderer);
    }
    sealed class Runner : IDisposable {
        readonly Clock clock=new Clock();
        bool notified57;
        readonly AttachRetry66 attachRetry66=new AttachRetry66();
        EventWaitHandle ready57;
        void Ready57(){
            if(ready57!=null && !notified57){
                ready57.Set();notified57=true;
                if(Observe24 && recording==null)StartRecording66();
            }
        }
        readonly bool preview;
        public bool FromLogin;
        bool startupChecked;
        readonly EventWaitHandle stop,activate;
        readonly ApplicationContext app=new ApplicationContext();
        readonly ToolStripMenuItem[] rateItems=new ToolStripMenuItem[Rates.Length];
        ToolStripMenuItem pause,monitor,frameRate;
        NotifyIcon tray;
        ContextMenuStrip menu;
        Player win;
        Surface layer;
        Renderer renderer;
        readonly RendererChange replacement=new RendererChange();
        DesktopPower power;
        LoadGuard guard;
        // The saver runs on its own desktop. Give it sole use of the texture set.
        SaverLease desktopLease;
        double leasePoll,saverSleepUntil;
        IdleSignals60 idle60;
        readonly Switches62 switches62=new Switches62();
        bool pendingMenu60;
        bool Listening60 {get{return idle60!=null && idle60.Ready && power!=null && power.SaverSignalsReady26;}}
        bool Rest60(double seconds){
            if(idle60==null || !idle60.Ready)return false;
            // These waits only run while covered or yielding to the saver.
            // Do not arm a one-second logging timer on an otherwise idle PC.
            if(recording!=null && seconds>0){
                double now=clock.Now;
                if(CoveredPoll68.SampleBeforeWait69(now,samplePoll,seconds)){
                    PollPerformance69(now);
                    seconds-=clock.Now-now; // sampling must never push the deadline out
                }
            }
            if(seconds<=0)return true;
            uint result=idle60.Wait(seconds);
            if(result==IdleSignals60.Menu)pendingMenu60=true;
            if(result==IdleSignals60.Notice)leasePoll=0;
            if(result==IdleSignals60.Failed)leasePoll=0;
            return result!=IdleSignals60.Failed;
        }
        bool yielding;
        // Set only on a fresh, successful handoff. A failed attempt to
        // reacquire the lease must not put the desktop into a long wait.
        // A stopped renderer or empty desktop can release drawing
        // while the display or session remains hidden.
        // A parked surface can still own a swap chain. On return a
        // saver may have appeared while the drawing lease was free.
        bool parkedHandoff33;
        bool ParkedIdle33(){
            return renderer!=null && layer!=null && renderer.Parked &&
                   !renderer.PoolLoading && releaseAt==0 && !waking && !replacement.Pending;
        }
        bool darkIdle27;
        double sessionCheck27;
        bool HoldDark27(double now){
            if(!preview && desktopLease!=null && stop!=null && power!=null &&
               power.Hidden && power.SaverSignalsReady26 && !power.Changed &&
               ((renderer==null && layer==null) || ParkedIdle33()) && !waking && !replacement.Pending){
                if(!darkIdle27){
                    Suspend(true);
                    desktopLease.LeaveDrawing();
                    yielding=true;
                    saverMayRest26=false;
                    parkedHandoff33=layer!=null;
                    darkIdle27=true;
                    sessionCheck27=now+30;
                    // Mark the transition before the first 5 s dark wait.
                    // Otherwise the preceding visible/paused sample sees a
                    // false >3 s gap before the first sleep sample arrives.
                    if(recording!=null)PollPerformance69(clock.Now);
                }
                // The normal Step entry tests the manual-reset stop event.
                // WM_POWERBROADCAST and WTS notifications also interrupt this wait.
                if(!SaverRest26.WaitDark27(stop))clock.Rest(.25);
                return true;
            }
            if(darkIdle27){
                if(desktopLease==null){clock.Rest(.25);return true;}
                // Never restore based on the old ownership or poll deadline.
                // Force the ordinary TryDrawing handshake on this very step.
                darkIdle27=false;yielding=true;leasePoll=0;poll=0;windowPoll=0;
            }
            return false;
        }
        bool saverMayRest26;
        bool YieldToSaver(double now){
            saverMayRest26=false;
            if(desktopLease==null)return false;
            if(now>=leasePoll){
                leasePoll=now+.25;
                if(desktopLease.SaverPresent()){
                    afterSaver54=true;DropStill54();
                    if(!yielding || (parkedHandoff33 && layer!=null)){
                        Suspend(true);
                        LeaveForSaver();
                        parkedHandoff33=false;
                        yielding=true;
                        saverSleepUntil=0;
                    }
                    // A visible saver can reuse the detached device on exit.
                    // When the display stays off, retire the last device too.
                    if(renderer!=null){
                        if(power==null || !power.Hidden)saverSleepUntil=0;
                        else if(saverSleepUntil==0)saverSleepUntil=now+ParkDelay;
                        else if(now>=saverSleepUntil)Release();
                    }
                    if(!replacement.Busy){
                        desktopLease.LeaveDrawing();
                        saverMayRest26=true;
                        if(Listening60 && !power.Changed && !waking && !replacement.Pending){
                            leasePoll=now+2;
                            if(saverSleepUntil>now)leasePoll=Math.Min(leasePoll,saverSleepUntil);
                        }
                    }
                }else if(yielding && !replacement.Busy && desktopLease.TryDrawing()){
                    parkedHandoff33=false;
                    yielding=false;
                    poll=retry=0;
                    dirty=true;
                }
            }
            return yielding;
        }
        PerformanceLog recording;
        internal bool Observe24;
        bool StartRecording66(){
            string settings=DesktopPreferences.DefaultPath;
            if(String.IsNullOrEmpty(settings)){
                tray.ShowBalloonTip(4000,Title,"无法找到本地数据目录。",ToolTipIcon.Warning);
                return false;
            }
            recording=new PerformanceLog(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(settings),"performance.csv"),clock.Now);
            samplePoll=0;
            return true;
        }
        readonly WindowEvents43 events43=new WindowEvents43();
        readonly Renderer.FrameWatch38 operations51=new Renderer.FrameWatch38();
        readonly Cadence42 cadence42=new Cadence42();
        double samplePoll;
        void PollPerformance69(double now){
            SamplePerformance(now);
            samplePoll=now+1;
        }
        void SamplePerformance(double now){
            if(recording.Done66){
                recording=null;
                if(tray!=null)tray.ShowBalloonTip(5000,Title,"已完成本轮 24 小时记录，摘要已保存。请检查缺失时段。",ToolTipIcon.Info);
                return;
            }
            if(recording.Failed){
                recording=null;
                if(tray!=null)tray.ShowBalloonTip(4000,Title,"未能写入性能记录，已停止采样。",ToolTipIcon.Warning);
                return;
            }
            string state=darkIdle27?"sleep":yielding?"saver":power!=null && power.Hidden?"sleep":waking?"loading":paused?"paused":
                         covered?"covered":windowPaused?"window":renderer==null || layer==null?"loading":
                         renderer.Occluded?"occluded":mostlyCovered?"sliver":Protection67(guard.Effective55(now),renderer.Cooling35,renderer.Severe45)?"throttled":"visible";
            string mode=renderer==null?"none":renderer.Parked?(RetainingWake?"retained":releaseAt>0?"interrupted":"parked"):renderer.Software?"warp":
                        renderer.BackgroundGpu?"hardware-low":"hardware";
            if(renderer!=null && !renderer.Parked){
                if(renderer.UsesEfficientGraphics)mode+="-efficient";
                if(renderer.Bc7Textures>0)mode+="-bc7";
                if(renderer.Cooling35)mode+="-timer";
                if(renderer.Pressure36)mode+="-memory";

                if(renderer.Severe45)mode+="-growth";

            }
            int sync;
            double target=(state=="visible" || state=="sliver" || state=="throttled")?1/FramePeriod(now,out sync):0;
            recording.Detail42=operations51.Detail+(renderer==null?"":renderer.Stall38)+"-gaps"+cadence42.Gaps+"-missed"+cadence42.Missed+"-burst"+cadence42.Longest;
            recording.Poll(now,state,mode,width,height,target);
        }
        string target,preferred;
        double nextProbe,powerPoll;
        CoveredPoll68 coveredPoll68;
        bool covered,mostlyCovered,started;
        bool pauseOnWindow=true,windowPaused,needsStill;
        const double ParkDelay=30, PoolParkDelay=12, ReuseWindow=120;
        double parkAt,preferWarmUntil;
        bool earlyPark;
        // Shorten only a stable, automatic application-window pause. A
        // recent refill justifies a longer grace period on the next switch.
        double ParkAfter(double now){
            return windowPaused && !paused && (power==null || !power.Hidden) &&
                (renderer.Pooled || renderer.Pressure36) && now>=preferWarmUntil
                ? PoolParkDelay : ParkDelay;
        }
        bool waking;
        int firstParkHandles;
        bool keepWarm;
        // Some hardware stacks leave kernel handles behind even after every
        // D3D reference is released. Bound optional reloads on those systems.
        // Also check interrupted wakes. A parked renderer can survive many
        // complete decode attempts without reaching the next park deadline.
        double guardPoll67;
        bool recovering67;
        int ReadHandles67(){
            try{using(var p=Process.GetCurrentProcess())return p.HandleCount;}
            catch(Win32Exception){return -1;}
            catch(InvalidOperationException){return -1;}
            catch(UnauthorizedAccessException){return -1;}
        }
        // Never move the original baseline upwards. Read errors get a short
        // retry. Actual growth gets a longer cooldown and a lower exit threshold.
        bool ObserveHandles67(double now,int current){
            if(keepWarm && now<guardPoll67)return false;
            if(current>0 && firstParkHandles==0)firstParkHandles=current;
            long delta=(long)current-firstParkHandles;
            if(current<=0 || delta>=720 || (keepWarm && delta>360)){
                keepWarm=true;recovering67=false;
                guardPoll67=now+(current<=0?30:120);
                return false;
            }
            if(keepWarm && !recovering67){
                recovering67=true;guardPoll67=now+15;
                return false;
            }
            keepWarm=false;recovering67=false;guardPoll67=0;
            return true;
        }
        bool CanPark(){
            replacement.PreferTiles=true;
            return ObserveHandles67(clock.Now,ReadHandles67());
        }
        void RecheckGuard67(double now){
            if(!keepWarm || now<guardPoll67 || waking || renderer==null || layer==null)return;
            if(ObserveHandles67(now,ReadHandles67()) && renderer.Parked &&
               (renderer.PoolLoading || replacement.Pending))PauseReload();
        }
        bool RetainingWake {
            get{return keepWarm && !waking && renderer!=null && renderer.Parked &&
                (replacement.Pending || renderer.PoolLoading);}
        }
        // A returning app can interrupt uploads after the pool has already
        // been allocated. Cap reuse across a burst of interruptions.
        // Repeated polls while covered never extend the deadline.
        double releaseAt;
        void InterruptForWindow(double now){
            if(!waking || !suspended || !windowPaused || preview || paused || needsStill ||
               renderer==null || !renderer.Parked || !renderer.PoolLoading ||
               !renderer.MatchesSettings || keepWarm || !CanPark())return;
            if(!renderer.InterruptMapped())return;
            waking=false;
            releaseAt=switches62.Interrupted(now,Constrained62());
            if(releaseAt<=now){PauseReload();return;}
            replacement.CancelForPause();
        }
        void ExpireInterrupted(double now){
            if(releaseAt>0 && (now>=releaseAt || Constrained62()))PauseReload();
        }
        void PauseReload(){
            releaseAt=0;
            if(renderer!=null)renderer.CancelWindowDecode();
            bool parked=renderer!=null && renderer.Parked;
            if(waking && parked && !keepWarm)CanPark();
            waking=false;
            if(parked && !keepWarm && renderer.PoolLoading)renderer.DropPool();
            // A guarded wake may finish offscreen. Leave its single candidate
            // in the queue until we actually need a frame. During a reentrant
            // attach the queue is empty, so still interrupt the handoff.
            if(!RetainingWake)replacement.CancelForPause();
        }
        double windowPoll,resumeAfter,primeAfter;
        Rectangle workArea;
        int hz=60,cap=120,width,height,tries;
        bool evenCadence=true,adaptive,secondary;
        double refresh=60,scheduledPeriod,priorWake;
        double next,poll,baseTime,position,skyPosition,retry,attachedAt;
        IntPtr lastRequest;
        bool paused,suspended,ending,busy;
        public bool dirty=true;
        public Runner(bool isPreview,EventWaitHandle stopEvent,EventWaitHandle openEvent) {
            preview=isPreview;stop=stopEvent;activate=openEvent;
        }
        double Delta(double now){return paused||suspended?0:now-baseTime;}
        public double Current {get{return (position+Delta(clock.Now))%300;}}
        // Both clocks pause together. Seeking the railway never rewinds the weather.
        void FreezeAt(double now) {
            double dt=Delta(now);
            position=(position+dt)%Renderer.MeadowPeriod;
            skyPosition=(skyPosition+dt)%Renderer.SkyPeriod;
            baseTime=now;
        }
        public void Toggle() {
            FreezeAt(clock.Now); paused=!paused;dirty=true;cadence42.Break();
            guard.Reset();
            if(recording!=null)recording.Break();
            if(paused)PauseReload();
            if(tray!=null) {
                tray.Text=Title+(paused?"  ·  已暂停":"  ·  正在播放");
                pause.Text=paused?"继续播放":"暂停";
            }
        }
        public void Seek(double t) {
            FreezeAt(clock.Now);position=Math.Floor(position/300)*300+(t%300+300)%300;dirty=true;
            // A partial scan may have stopped before a fully covering window.
            // Check the entire stack before deciding to render the requested still.
            if(!preview){needsStill=true;windowPoll=0;}
        }
        public void SeekScene(double t,bool relative=false) {
            FreezeAt(clock.Now);
            if(relative)t+=position;
            position=(t%Renderer.MeadowPeriod+Renderer.MeadowPeriod)%Renderer.MeadowPeriod;
            dirty=true;
        }
        public void End(){if(!ending){ending=true;app.ExitThread();}}
        void ConfigureFirstRun() {
            if(preview||FromLogin||startupChecked)return;
            startupChecked=true;
#if !TEST
            try {
                var launch=AutoLaunch.CurrentUser();
                bool changed=launch.ConfigureDefault();
                if(launch.MarkerWarning!=null)
                    tray.ShowBalloonTip(6000,Title,launch.MarkerWarning,ToolTipIcon.Warning);
                else if(changed)
                    tray.ShowBalloonTip(3800,Title,"已开启登录后自动运行。可在托盘菜单中关闭。",ToolTipIcon.Info);
            }catch(Exception ex){
                tray.ShowBalloonTip(6000,Title,"动态桌面已启动，但未设置自动运行。"+ex.Message,ToolTipIcon.Warning);
            }
#endif
        }
        void Remember(){
            dirty=true;
            if(preview)return;
            var choice=new DesktopPreferences{Cap=cap,Monitor=preferred,Panorama=Renderer.Panorama};
            choice.EfficientGraphics=Renderer.EfficientGraphics;choice.LowMemory=Renderer.UseBc7;
            choice.EvenCadence=evenCadence;choice.Adaptive=adaptive;
            choice.PauseOnWindow=pauseOnWindow;
            if(!choice.Save(DesktopPreferences.DefaultPath) && tray!=null)
                tray.ShowBalloonTip(4000,Title,"本次更改已生效，未能保存到下次启动。",ToolTipIcon.Warning);
        }
        void BuildTray() {
            menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true};
            var logo=new ToolStripMenuItem(Title+"   ·   "+AutoLaunch.Release){Enabled=false};
            menu.Items.Add(logo);menu.Items.Add(new ToolStripSeparator());
            pause=new ToolStripMenuItem("暂停",null,delegate{Toggle();});
            menu.Items.Add(pause);
            var windowItem=new ToolStripMenuItem("本屏有应用窗口时暂停",null,delegate{
                pauseOnWindow=!pauseOnWindow;
                poll=windowPoll=0;
                Remember();
            });
            menu.Items.Add(windowItem);
            var trains=new ToolStripMenuItem("切换列车");
            for(int i=0;i<4;i++){
                int n=i;
                trains.DropDownItems.Add(Trains[n],null,delegate{Seek(Marks[n]);});
            }
            menu.Items.Add(trains);
            frameRate=new ToolStripMenuItem("帧率上限");
            for(int i=0;i<Rates.Length;i++){
                int n=i;
                rateItems[i]=new ToolStripMenuItem(RateName(Rates[i]),null,delegate{cap=Rates[n];Remember();});
                frameRate.DropDownItems.Add(rateItems[i]);
            }
            frameRate.DropDownItems.Add(new ToolStripSeparator());
            var even=new ToolStripMenuItem("均匀帧间隔（按刷新率整数分频）",null,delegate{
                evenCadence=!evenCadence;Remember();
            });
            var quiet=new ToolStripMenuItem("空闲时最多 60 帧（列车、甩头和起身除外）",null,delegate{
                adaptive=!adaptive;Remember();
            });
            frameRate.DropDownItems.Add(even);
            frameRate.DropDownItems.Add(quiet);
            var targetRate=new ToolStripMenuItem(){Enabled=false};
            frameRate.DropDownItems.Add(targetRate);
            menu.Items.Add(frameRate);
            var picture=new ToolStripMenuItem("画面");
            var fill=picture.DropDownItems.Add("铺满屏幕",null,delegate{Renderer.Panorama=false;Remember();}) as ToolStripMenuItem;
            var whole=picture.DropDownItems.Add("显示全景",null,delegate{Renderer.Panorama=true;Remember();}) as ToolStripMenuItem;
            picture.DropDownItems.Add(new ToolStripSeparator());
            var efficient=new ToolStripMenuItem("高效模式（天空缓存与图集裁剪）",null,delegate{
                Renderer.EfficientGraphics=!Renderer.EfficientGraphics;
                RefreshGraphics();Remember();
            });
            picture.DropDownItems.Add(efficient);
            var memory=new ToolStripMenuItem("低显存模式（有损 BC7）",null,delegate{
                Renderer.UseBc7=!Renderer.UseBc7;
                RefreshGraphics();Remember();
            });
            picture.DropDownItems.Add(memory);
            menu.Items.Add(picture);
            monitor=new ToolStripMenuItem("显示器");
            menu.Items.Add(monitor);
#if !TEST
            var login=new ToolStripMenuItem("登录后自动运行");
            login.Click+=delegate{
                try{
                    var launch=AutoLaunch.CurrentUser();
                    launch.Set(launch.Read()!=AutoLaunch.State.Current);
                    login.Checked=launch.Read()==AutoLaunch.State.Current;
                    if(launch.MarkerWarning!=null)
                        MessageBox.Show(launch.MarkerWarning,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }catch(Exception ex){
                    MessageBox.Show("未能更改登录启动设置。\n"+ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            };
            menu.Items.Add(login);
            menu.Items.Add("查看登录启动项",null,delegate{ShowStartupReport();});
#endif
            var log=new ToolStripMenuItem("记录性能及 24 小时摘要（仅本机）");
            log.Click+=delegate{
                if(recording!=null){recording=null;return;}
                if(StartRecording66())
                    tray.ShowBalloonTip(5000,Title,"每 30 秒记录一次，满 24 小时自动结束。摘要在 %LOCALAPPDATA%\\Mizube Desktop\\performance.24h.json。",ToolTipIcon.Info);
            };
            menu.Items.Add(log);
            menu.Opening+=delegate{
                log.Checked=recording!=null;
#if !TEST
                try{login.Checked=AutoLaunch.CurrentUser().Read()==AutoLaunch.State.Current;}
                catch{login.Checked=false;}
#endif
                for(int i=0;i<Rates.Length;i++)rateItems[i].Checked=cap==Rates[i];
                even.Checked=evenCadence;quiet.Checked=adaptive;
                windowItem.Checked=pauseOnWindow;
                int divisor;
                double planned=1/FramePeriod(clock.Now,out divisor);
                targetRate.Text=waking?"正在恢复画面":paused?"已手动暂停":covered?"桌面已被遮挡，自动暂停":
                    windowPaused?"本屏有应用窗口，自动暂停":suspended?"当前已暂停":
                    String.Format(mostlyCovered?"大部分画面被遮挡，最高 {0:0.##} 帧/秒":
                        guard.Effective55(clock.Now)>0?"暂时降负载，最高 {0:0.##} 帧/秒":"当前目标 {0:0.##} 帧/秒",planned);
                frameRate.Text=renderer!=null&&renderer.Software?"帧率上限（软件渲染，最高 30 帧）":"帧率上限（当前屏幕 "+hz+" Hz）";
                if(RetainingWake)targetRate.Text+="（句柄保护，保留恢复资源）";
                else if(releaseAt>0)targetRate.Text+="（短暂保留已加载的画面）";
                else if(!waking && renderer!=null && renderer.Parked)targetRate.Text+="（已释放场景纹理）";
                else if(keepWarm)targetRate.Text+="（句柄保护，保留纹理）";
                if(power!=null && power.Limit!=0 && renderer!=null && !renderer.Software)
                    frameRate.Text=power.Limit==30?"帧率上限（省电模式，最高 30 帧）":"帧率上限（电池供电，最高 60 帧）";
                memory.Checked=Renderer.UseBc7;
                memory.Text=renderer!=null && renderer.RequestedBc7!=Renderer.UseBc7?
                    (paused?"低显存模式（继续播放后生效）":"低显存模式（等待切换）"):
                    Renderer.UseBc7 && renderer!=null && renderer.Bc7Textures==0?
                    "低显存模式（当前回退至原纹理）":"低显存模式（有损 BC7）";
                efficient.Checked=Renderer.EfficientGraphics;
                efficient.Text=renderer!=null && renderer.UsesEfficientGraphics!=Renderer.EfficientGraphics?
                    (paused?"高效模式（继续播放后生效）":"高效模式（等待切换）"):"高效模式（天空缓存与图集裁剪）";
                fill.Checked=!Renderer.Panorama;whole.Checked=Renderer.Panorama;
                while(monitor.DropDownItems.Count>0) {
                    var first=monitor.DropDownItems[0];monitor.DropDownItems.RemoveAt(0);first.Dispose();
                }
                int n=1;
                foreach(Screen s in Screen.AllScreens) {
                    string device=s.DeviceName;
                    var item=new ToolStripMenuItem(String.Format("屏幕 {0}   {1} × {2}{3}",n++,s.Bounds.Width,s.Bounds.Height,s.Primary?"   主屏":""));
                    item.Checked=device==target;
                    item.Click+=delegate{preferred=device; poll=0;Remember();};
                    monitor.DropDownItems.Add(item);
                }
            };
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出，恢复原桌面",null,delegate{End();});
            tray=new NotifyIcon{Icon=emblem,Text=Title+"  ·  正在播放",ContextMenuStrip=menu,Visible=true};
            tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)ShowMenu();};
        }
        void ShowMenu(){if(menu!=null&&!menu.Visible)menu.Show(Cursor.Position);}
        void RefreshGraphics(){
            releaseAt=0;
            replacement.Invalidate(clock.Now,false);
            if(renderer!=null && renderer.PoolLoading)renderer.DropPool();
        }
        Surface still54;
        Thumbnail art54;
        bool afterSaver54;
        void DropStill54(){
            if(art54!=null){art54.Dispose();art54=null;}
            if(still54!=null){still54.Dispose();still54=null;}
        }
        // Only the embedded image, never a second scene or swap chain.
        void Still54(Desk desk,Rectangle bounds){
            if(still54!=null && still54.desk.parent==desk.parent && still54.Aligned(bounds))return;
            DropStill54();
            still54=new Surface(desk,bounds);
            try{
                art54=new Thumbnail(still54.Handle,bounds.Width,bounds.Height,true);
                still54.Place(bounds,true);
            }catch{DropStill54();throw;}
        }
        void ClearSwitches62(){switches62.Reset();primeAfter=0;}
        bool Constrained62(){return (renderer!=null && renderer.Pressure36) ||
            (power!=null && (power.Hidden || power.Limit>0));}
        void Release() {
            ClearSwitches62();
            DropStill54();
            releaseAt=0;
            waking=false;parkAt=0;
            replacement.Invalidate(clock.Now,true);
            if(renderer!=null) {
                var r=renderer; renderer=null;
                try{r.Dispose();}finally{width=height=0;}
            }
            if(layer!=null){layer.Dispose();layer=null;}
        }
        void LeaveForSaver(){
            ClearSwitches62();
            // A saver always takes priority over the ordinary handle guard.
            // No second copy of the scene may remain resident during handoff.
            if(!preview && renderer!=null && renderer.DetachForSaver()){
                waking=false;releaseAt=parkAt=0;
                replacement.Invalidate(clock.Now,true);
                width=height=0;
                if(layer!=null){layer.Dispose();layer=null;}
            }else Release();
        }
        // Restore while detached. Do not expose a blank surface or submit
        // any partially uploaded scene. A changed mode, device loss or an
        // incompatible size takes the same cold-load path as before.
        int restoreWidth,restoreHeight;
        double restorePoll;
        bool RestoreForSaver(int w,int h){
            if(renderer==null || !renderer.Parked)return true;
            if(!renderer.Pooled || !renderer.DeviceHealthy || !renderer.MatchesSettings ||
               renderer.NeedsFullChains(w,h)){
                Release();return true;
            }
            waking=true;
            if(!Refill51()){
                if(!renderer.Pooled){Release();return true;}
                return false;
            }
            waking=false;
            preferWarmUntil=clock.Now+ReuseWindow;
            return true;
        }
        bool Refill51(){
            operations51.Begin(8);
            try{return renderer.Refill();}finally{operations51.End();}
        }
        void Resize51(int w,int h){
            operations51.Begin(6);
            try{renderer.Resize(w,h);}finally{operations51.End();}
        }
        bool Probe51(){
            operations51.Begin(5);
            try{return renderer.ProbeVisibility();}finally{operations51.End();}
        }
        void Load(IntPtr hwnd,int w,int h) {
            operations51.Begin(renderer!=null?7:9);
            try{LoadCore51(hwnd,w,h);}finally{operations51.End();}
        }
        void LoadCore51(IntPtr hwnd,int w,int h) {
            parkAt=0;waking=false;
            if(renderer!=null){
                // A retained device has no back buffer after Explorer exits.
                try{renderer.AttachWindow(hwnd,w,h);}
                catch(InvalidOperationException){renderer.Dispose();renderer=null;}
            }
            // Only the desktop uses long-pause pooling. A preview keeps the ordinary path.
            replacement.PreferTiles=!preview;
            if(renderer==null)renderer=new Renderer(hwnd,w,h,false,null,!preview);
            replacement.Invalidate(clock.Now,renderer.MatchesSettings);
            width=w;height=h;dirty=true;next=0;
            needsStill=!preview;
        }
        void BeginDesk() {
            var prog=FindWindow("Progman",null);
            if(prog==Z)throw new InvalidOperationException("没有找到 Windows 资源管理器桌面。");
            var desk=Desk.Locate(prog);
            if((desk==null || !desk.Ready) && (lastRequest!=prog||tries==7)) {
                Desk.Request(prog);lastRequest=prog;desk=Desk.Locate(prog);
            }
            var s=Display(preferred);
            if(s==null) throw new InvalidOperationException("找不到显示器。");
            // At sign-in and after the saver, do not allocate the scene just to hold a still.
            if((renderer==null || renderer.Parked) && desk!=null && desk.Ready){
                bool any;
                bool partial=CheckApps67(pauseOnWindow,afterSaver54,started,renderer!=null);
                bool all=ScanWindows(desk.iconRoot,s.WorkingArea,partial,false,out mostlyCovered,out any);
                double checkedAt=clock.Now;
                if(partial)windowPaused=HoldForWindows(checkedAt,any || all,menu!=null && menu.Visible);
                if(Defer54(all,partial,windowPaused)){
                    Suspend(true);
                    if(all){
                        DropStill54();
                        if(ready57!=null && !notified57)HiddenSurface66(desk,s.Bounds);
                    }else Still54(desk,s.Bounds);
                    // Only prime a retained device during the final clear interval.
                    if(renderer!=null){
                        if(waking)PauseReload();
                        Prime67(checkedAt,s.Bounds,afterSaver54 && !all && !any);
                    }
                    Ready57();
                    if(!started)ConfigureFirstRun();
                    covered=true;
                    retry=PollDeadline32(checkedAt,checkedAt+WindowEvents43.Interval(pauseOnWindow,events43.Ready),
                                         resumeAfter,partial && windowPaused);
                    return;
                }
                covered=false;
            }
            if(renderer!=null && renderer.Parked && (desk==null || !desk.Ready))
                throw new InvalidOperationException("Desktop unavailable during restore");
            if(renderer!=null && renderer.Parked && desk!=null && desk.Ready){
                restoreWidth=s.Bounds.Width;restoreHeight=s.Bounds.Height;
                restorePoll=clock.Now+.20;
                if(!RestoreForSaver(restoreWidth,restoreHeight)){clock.Wait(.002);return;}
            }
            target=s.DeviceName;secondary=!s.Primary;pendingTiming=s;
            layer=new Surface(desk,s.Bounds);
            Load(layer.Handle,s.Bounds.Width,s.Bounds.Height);
            layer.Place(s.Bounds,true);
            afterSaver54=false;DropStill54();
            attachedAt=clock.Now;
            dirty=true;
            ConfigureFirstRun();
        }
        void Recover(Exception e) {
            Suspend(true);
            if(!preview && renderer!=null && !renderer.Parked && renderer.DeviceHealthy &&
               (layer==null || !layer.desk.Contains(layer.Handle) || FindWindow("Progman",null)!=layer.desk.prog)){
                if(layer!=null){
                    renderer.DetachWindow();
                    width=height=0;
                    layer.Dispose();layer=null;
                }
            }else Release();
            // Explorer may still be constructing the desktop at logon.
            // Keep pumping messages during the wait, including Stop requests.
            // During login Explorer can still be building its window tree.
            // Only a repeated access denial on the same initial host is terminal.
            var denial=e as LayerDenied66;
            if(attachRetry66.Repeat(denial==null?Z:denial.Parent) && !started && !notified57)throw denial;
            if(++tries>(FromLogin?46:14))throw new InvalidOperationException("动态桌面未能启动，原壁纸保持不变。\n请确认资源管理器正常运行，并从已解压的文件夹打开程序。\n\n"+e.Message,e);
            retry=clock.Now+(denial!=null && !started && !notified57?.5:FromLogin?2.0:tries<=3?.28:1.0);
        }
        double CoveredDelay60(double deadline){
            double t=clock.Now;
            if(releaseAt>0)deadline=Math.Min(deadline,releaseAt);
            if(parkAt>0 && !keepWarm && renderer!=null && !renderer.Parked)deadline=Math.Min(deadline,parkAt);
            if(power!=null)deadline=Math.Min(deadline,powerPoll);
            return Remaining32(t,events43.Next(deadline),layer==null?.8:coveredPoll68.Limit);
        }
        void Hold(double now,double wait){
            if(!preview && layer!=null && renderer!=null){
                if(waking)PauseReload();
                RecheckGuard67(now);
                if(!renderer.Parked && !keepWarm){
                    if(parkAt==0){
                        double delay=ParkAfter(now);
                        earlyPark=delay==PoolParkDelay;
                        parkAt=now+delay;
                    }else if(earlyPark && ParkAfter(now)==ParkDelay){
                        // Preserve the original pause start. A change of
                        // reason may extend the grace period only once.
                        earlyPark=false;
                        parkAt+=ParkDelay-PoolParkDelay;
                    }
                    if(now>=parkAt && CanPark()){
                        replacement.Invalidate(now,false);
                        renderer.Park();
                    }
                }
            }
            // WinEvent, power, saver, menu and stop can all preempt this deadline.
            if(!preview && (windowPaused || covered) && (covered || !needsStill) && wait==.25 &&
               Listening60 && events43.Ready && !power.Hidden && !power.Changed && !replacement.Pending &&
               Rest60(CoveredDelay60(Math.Min(poll,windowPoll))))return;
            // Preserve the next coverage deadline and let Stop wake a covered desktop.
            if(!preview && windowPaused && !needsStill && (power==null || !power.Hidden) && wait>0 && wait<=.25){
                // An early GUI wake must not restart the entire poll interval.
                if(layer!=null)wait=Remaining32(clock.Now,events43.Next(Math.Min(poll,windowPoll)),wait);
                if(wait<=0 || SaverRest26.WaitIdle31(stop,(uint)Math.Ceiling(wait*1000)))return;
            }
            clock.Rest(wait);
        }
        void Wake(){
            releaseAt=0;
            if(!waking)Suspend(true);
            waking=true;
            var size=layer.bounds.Size;
            // A parked desktop that moved to a smaller display needs full
            // mip chains. Skip decoding the old pool just to discard it.
            if(renderer.Pooled && renderer.MatchesSettings && !renderer.NeedsFullChains(size.Width,size.Height)){
                if(!Refill51()){clock.Wait(.002);return;}
                // Resize can synchronously interrupt a completed refill.
                preferWarmUntil=clock.Now+ReuseWindow;
                Resize51(size.Width,size.Height);
                renderer.SetOutput(secondary?target:null);
                if(!waking){
                    // Resize can dispatch a synchronous suspend. The refill
                    // is complete, but no new frame may be submitted yet.
                    width=size.Width;height=size.Height;parkAt=0;
                    replacement.Invalidate(clock.Now,renderer.MatchesSettings);
                    poll=0;dirty=needsStill=true;
                    return;
                }
                renderer.Draw(position,skyPosition,false);
            }else{
                if(renderer.PoolLoading)renderer.DropPool();
                Renderer fresh;
                operations51.Begin(7);
                try{fresh=replacement.TryWake(layer.Handle,size.Width,size.Height,
                                               secondary?target:null,position,skyPosition);}finally{operations51.End();}
                if(fresh==null){clock.Wait(.025);return;}
                var old=renderer;renderer=fresh;old.Dispose();
                preferWarmUntil=clock.Now+ReuseWindow;
            }
            ClearSwitches62();waking=false;parkAt=0;width=size.Width;height=size.Height;
            replacement.Invalidate(clock.Now,renderer.MatchesSettings);
            needsStill=renderer.Occluded && power!=null;dirty=false;
            if(renderer.Occluded)nextProbe=clock.Now+.25;
            // Keep both clocks frozen until the host rechecks visibility,
            // power, the saver and the manual pause on the next iteration.
            poll=0;
        }
        void Suspend(bool sleep) {
            if(sleep && (waking || !suspended))PauseReload();
            if(sleep==suspended)return;
            FreezeAt(clock.Now);suspended=sleep;dirty=true;cadence42.Break();
            guard.Reset();
            if(recording!=null)recording.Break();
            next=0;
        }
        void Survey() {
            // A paused surface has no Present calls to report a device reset.
            if((paused || suspended) && renderer!=null && !renderer.DeviceHealthy)
                throw new InvalidOperationException("暂停期间显卡设备已重置。");
            if(preview) {
                covered=win.WindowState==FormWindowState.Minimized;
                mostlyCovered=false;
                // Hidden test surfaces have no desktop z-order to inspect.
                if(!covered && win.Visible)
                    covered=Covered(win.Handle,win.surface.RectangleToScreen(win.surface.ClientRectangle),out mostlyCovered);
                if(clock.Now-attachedAt>10)tries=0;
                Screen display=Screen.FromControl(win);
                target=display.DeviceName;secondary=!display.Primary;refresh=RefreshRate(display);hz=(int)Math.Round(refresh);
            } else {
                Screen s=Display(preferred);
                if(s==null || layer==null || !layer.desk.Contains(layer.Handle) || FindWindow("Progman",null)!=layer.desk.prog)
                    throw new InvalidOperationException("资源管理器正在重建桌面图层。");
                secondary=!s.Primary;pendingTiming=s;
                if(target!=s.DeviceName || !layer.Aligned(s.Bounds)) {
                    target=s.DeviceName;
                    layer.Place(s.Bounds,true);
                    dirty=needsStill=true;
                }
                workArea=s.WorkingArea;
                if(clock.Now-attachedAt>10)tries=0;
            }
            renderer.SetOutput(secondary?target:null);
        }
        bool HoldForWindows(double now,bool active,bool menuOpen){
            // During window replacement one enumeration may briefly see
            // no applications. Confirm that the desktop stays clear.
            if(!pauseOnWindow || active || !windowPaused || menuOpen){
                resumeAfter=0;
                return pauseOnWindow && (active || (windowPaused && menuOpen));
            }
            if(resumeAfter==0)resumeAfter=now+.18;
            return now<resumeAfter;
        }
        static double PollDeadline32(double now,double pollAt,double confirm,bool held){
            return held && confirm>now ? Math.Min(pollAt,confirm):pollAt;
        }
        static double Remaining32(double now,double deadline,double wait){
            return Math.Min(wait,Math.Max(0,deadline-now));
        }
        void SurveyWindows(double now,bool surveyed){
            if(preview)return;
            bool event43=events43.Take(now);
            if(!surveyed && !event43 && now<windowPoll)return;
            windowPoll=now+WindowEvents43.Interval(pauseOnWindow,events43.Ready);
            bool any;
            bool menuOpen=menu!=null && menu.Visible;
            bool shortScan=CanStopAtApp(pauseOnWindow,needsStill,menuOpen,recording!=null);
            covered=ScanWindows(layer.desk.iconRoot,workArea,pauseOnWindow,shortScan,out mostlyCovered,out any);
            // Count from the first clear observation. A slow display survey or
            // enumeration must not consume the confirmation interval.
            if(windowPaused && !any && !menuOpen && resumeAfter==0){
                now=Math.Max(now,clock.Now);
                windowPoll=now+WindowEvents43.Interval(pauseOnWindow,events43.Ready);
            }
            windowPaused=HoldForWindows(now,any,menuOpen);
            windowPoll=PollDeadline32(now,windowPoll,resumeAfter,windowPaused);
        }
        void PrepareWindowResume(double now){
            if(renderer==null || layer==null)return;
            Prime67(now,layer.bounds,!covered && !needsStill);
        }
        void Prime67(double now,Rectangle bounds,bool clear){
            if(windowPaused && clear && resumeAfter>now &&
               !paused && !preview && !waking && !keepWarm && releaseAt==0 &&
               (power==null || (!power.Hidden && power.Limit==0 && !renderer.Occluded)) &&
               now>=primeAfter && renderer.Parked && renderer.Pooled && !renderer.Pressure36 && renderer.MatchesSettings &&
               !renderer.NeedsFullChains(bounds.Width,bounds.Height)){
                if(!renderer.WindowDecodePending)renderer.PrimeWindowDecode();
            }else if(renderer.WindowDecodePending){
                renderer.CancelWindowDecode();
                // A transient gap in a busy stack must not loop speculative decodes.
                primeAfter=switches62.Cancelled(now);
            }
        }
        static bool CanStopAtApp(bool enabled,bool still,bool menuOpen,bool logging){
            return enabled && !still && !menuOpen; // Logging must not force a full scan.
        }
        // Keep checking display placement and the active output while paused.
        // Coalesce refresh-rate queries until a frame or the menu needs one.
        Screen pendingTiming;
        double FramePeriod(double now,out int sync){
            if(pendingTiming!=null){
                Screen display=pendingTiming;
                pendingTiming=null;
                refresh=RefreshRate(display);hz=(int)Math.Round(refresh);
            }
            int limit=DesktopPower.EffectiveCap(cap,power==null?0:power.Limit);
            if(!preview && adaptive)limit=Renderer.QuietCap31(position+Delta(now),limit,renderer!=null && renderer.UsesEfficientGraphics,refresh);
            if(mostlyCovered)limit=DesktopPower.EffectiveCap(limit,30);
            limit=DesktopPower.EffectiveCap(limit,guard.Effective55(now));
            if(renderer!=null && (renderer.Cooling35 || renderer.Severe45))limit=DesktopPower.EffectiveCap(limit,60);
            bool software=renderer!=null && renderer.Software;
            double period=evenCadence ? Cadence(refresh,limit,software,out sync)
                                      : FixedCadence(refresh,limit,software,out sync);
            if(software){
                // Keep WARP below ~100 million output pixels/s (6 fps at
                // 7680x2160). Wait one refresh and let the host timer handle
                // the rest rather than blocking a secondary for >120 ms.
                const double pixelsPerSecond=1920*1080*48;
                period=Math.Max(period,(double)width*height/pixelsPerSecond);
                sync=1;
            }
            return period;
        }
        void Step() {
            double now=clock.Now;
            if(!preview) {
                if(stop.WaitOne(0)){End();return;}
                if(recording!=null && now>=samplePoll)PollPerformance69(now);
                if(idle60!=null && idle60.Changed())leasePoll=0;
                bool show=activate.WaitOne(0) || pendingMenu60;
                pendingMenu60=false;
                if(show && !yielding)ShowMenu();
            }
            // No periodic battery query is needed without a device on a
            // subscribed desktop. Never suppress a delivered state change.
            // Re-read session state only for a lingering lock/disconnect. This
            // cannot infer a display-on event from battery information.
            if(darkIdle27 && power!=null && power.Hidden && !power.Changed &&
               now>=sessionCheck27){
                sessionCheck27=now+30;
                power.RecheckSession27();
            }
            bool dormant26=yielding && !preview &&
                           ((layer==null && renderer==null) || (darkIdle27 && ParkedIdle33())) &&
                           power!=null && power.SaverSignalsReady26;
            bool surveyed26=false;
            if(power!=null && (power.Changed || (!dormant26 && now>=powerPoll))){
                if(power.Changed){
                    poll=0;
                    if(yielding)leasePoll=0;
                }
                power.Survey();powerPoll=now+.8;surveyed26=true;
            }
            if(!preview && power!=null)events43.Enable(!power.Hidden && !yielding && pauseOnWindow);
            if(power!=null && power.Hidden && still54!=null)DropStill54();
            if(HoldDark27(now))return;
            if(YieldToSaver(now)){
                if(leasePoll>now && Listening60 && !power.Changed && !replacement.Pending &&
                   Rest60(leasePoll-clock.Now))return;
                if(saverMayRest26 && !preview && renderer==null && layer==null &&
                   power!=null && power.Hidden && power.SaverSignalsReady26 &&
                   !power.Changed && !waking && !replacement.Pending &&
                   SaverRest26.Wait(stop))return;
                clock.Rest(.25);return;
            }
            // The saver just left. Refresh before any hidden/restore decision.
            if(dormant26 && !surveyed26){
                power.Survey();powerPoll=now+.8;
                if(power.Hidden && HoldDark27(now))return;
            }
            ExpireInterrupted(now);
            if(power!=null && power.Hidden){
                if(releaseAt>0 || (renderer!=null && renderer.WindowDecodePending))PauseReload();
                Suspend(true);Hold(now,.25);return;
            }
            if(!preview && layer==null) {
                // No animation deadline while waiting for the first uncovered
                // desktop. The message queue can still wake us immediately.
                if(covered && (renderer==null || renderer.Parked) && events43.Take(now))retry=now;
                if(now<retry && covered && (renderer==null || renderer.Parked) && !replacement.Busy){
                    if(Listening60 && events43.Ready && !power.Changed &&
                       Rest60(CoveredDelay60(retry)))return;
                    clock.Rest(Math.Min(.25,retry-now));return;
                }
                if(now<retry || replacement.Busy){clock.Wait(.10);return;}
                // Recheck the desktop before allocating the pool and every
                // 200 ms during upload, not on every two-millisecond slice.
                if(waking && renderer!=null && renderer.Parked && !renderer.CheckBeforeMap && !events43.Take(now) &&
                   now<restorePoll && !RestoreForSaver(restoreWidth,restoreHeight)){
                    clock.Wait(.002);return;
                }
                BeginDesk(); poll=0;
                if(layer==null)return;
                if(!started){Seek(0);started=true;}
                now=clock.Now;
            }
            if(preview && renderer==null){
                if(now<retry){clock.Wait(Math.Min(.10,retry-now));return;}
                Load(win.surface.Handle,Math.Max(1,win.surface.Width),Math.Max(1,win.surface.Height));
                attachedAt=clock.Now;poll=0;now=clock.Now;
            }
            bool surveyed=now>=poll;
            if(surveyed){Survey();poll=clock.Now+.8;}
            // The first decoded image is ready. Check for a newly opened
            // window once more before allocating the full scene pool.
            SurveyWindows(now,surveyed || (power!=null && waking && renderer.CheckBeforeMap));
            if(coveredPoll68.Active || (windowPaused && surveyed)){
                // Park() has already honored the 12/30 s grace period. No
                // extension at startup, during uploads or a gap between apps.
                bool quiet=!preview && pauseOnWindow && windowPaused && suspended &&
                    !paused && !needsStill && resumeAfter==0 && (menu==null || !menu.Visible) &&
                    Listening60 && events43.Ready && !power.Hidden && !power.Changed &&
                    renderer.Parked && !waking && !keepWarm && releaseAt==0 &&
                    !renderer.PoolLoading && !renderer.WindowDecodePending && !replacement.Pending;
                coveredPoll68.Update(now,quiet,surveyed,surveyed26,ref poll,ref windowPoll,ref powerPoll);
            }
            if(covered || (windowPaused && !needsStill)){
                InterruptForWindow(now);
                Suspend(true);
                PrepareWindowResume(now);
                Hold(now,.25);return;
            }
            // Hidden QA surfaces call Step without Start. Real windows get the
            // notification listener at Start, which also enables idle probing.
            if(power!=null && renderer.Occluded && !waking){
                renderer.CancelWindowDecode();
                Suspend(true);
                if(now<nextProbe){Hold(now,Math.Min(.25,nextProbe-now));return;}
                if(!Probe51()){nextProbe=clock.Now+.25;Hold(now,.25);return;}
            }
            if(renderer.Parked){
                if(paused && !needsStill){Hold(now,.25);return;}
                Wake();return;
            }
            Suspend(windowPaused);
            if(paused&&!dirty&&!needsStill){Hold(now,.25);return;}
            parkAt=0;
            var size=preview?win.surface.ClientSize:layer.bounds.Size;
            if(size.Width<1 || size.Height<1){clock.Wait(.05);return;}
            if(size.Width!=width || size.Height!=height) {
                Resize51(size.Width,size.Height);
                width=size.Width;height=size.Height; dirty=true;
            }
            // At login, after the saver or after reattachment there may be
            // no last frame. Fill only the new surface once with frozen time.
            if(windowPaused){
                renderer.Draw(position,skyPosition,false);
                if(!renderer.Occluded || power==null){needsStill=false;Ready57();}
                else nextProbe=clock.Now+.25;
                clock.Wait(.10);return;
            }
            int sync;
            double period=FramePeriod(clock.Now,out sync);
            renderer.SyncInterval=sync;
            now=clock.Now;
            // Absolute deadlines: Present may have already waited for the next
            // refresh. Only sleep for remaining time when the queue runs ahead.
            if(dirty || Math.Abs(scheduledPeriod-period)>.00005 || now-next>.65*period){
                next=now;priorWake=0;
            }
            scheduledPeriod=period;
            double remaining=next-now;
            if(remaining>Math.Min(.001,period*.12)) {clock.Wait(Math.Min(.10,remaining-.00015));return;}
            // Sample animation on this deadline, avoiding timer-wakeup jitter.
            double dt=Delta(next);
            double sample=(position+dt)%Renderer.MeadowPeriod;
            if(preview)win.ShowTime(sample%300,paused);
            dirty=false;next+=period;
            if(paused || ending)cadence42.Break();
            renderer.PlanWait(next-clock.Now,refresh);
            double drawStart=clock.Now;
            long priorPresents42=renderer.Presented38;
            Renderer fresh=null;
            if(!paused && !ending && (renderer.Software || !renderer.MatchesSettings)){
                operations51.Begin(7);
                try{fresh=replacement.TryFrame(renderer,now,
                    preview?win.surface.Handle:layer.Handle,width,height,sample,skyPosition+dt);}
                finally{operations51.End();}
            }
            // Attaching a replacement HWND can pump a synchronous suspend.
            if(fresh==null){
                if(suspended || ending)return;
                renderer.Draw(sample,skyPosition+dt,true);
            }else{
                var old=renderer;renderer=fresh;old.Dispose();
                dirty=true;
            }
            if(!renderer.Occluded || power==null){needsStill=false;Ready57();}
            bool submitted42=renderer.Presented38>(fresh==null?priorPresents42:0L);
            if(!renderer.Occluded && !paused && submitted42){
                cadence42.Frame(clock.Now,period);
                if(recording!=null)recording.Frame(clock.Now);
            }else if(renderer.Occluded || paused)cadence42.Break();
            if(!dirty && !paused && !renderer.Occluded && submitted42) {
                bool waited=secondary?renderer.OutputSynced:renderer.CompositorSynced;
                double wake=clock.Now;
                if(!renderer.Software)guard.Submitted(wake,period);
                next=AlignDeadline(next,period,wake,evenCadence,secondary,waited,renderer.CompositorWait,priorWake);
                if(renderer.Software)next=LoadGuard.SoftwareDeadline(next,drawStart,wake);
                priorWake=evenCadence && !secondary && waited && renderer.CompositorWait>=.03*period ? wake:0;
            }else priorWake=0;
            if(power!=null && renderer.Occluded){Suspend(true);nextProbe=clock.Now+.25;}
        }
        void Idle(object sender,EventArgs args) {
            if(busy||ending)return;
            busy=true;
            try{
                MSG msg;
                while(!ending&&!PeekMessage(out msg,Z,0,0,0)) {
                    try {Step();}
                    catch(Exception e) {
                        if(preview && renderer!=null && renderer.DeviceHealthy)throw;
                        Recover(e);
                    }
                }
            }catch(Exception ex){error=ex;End();}
            finally{busy=false;}
        }
        Exception error;
        void ApplyPreferences(DesktopPreferences prefs){
            cap=prefs.Cap;evenCadence=prefs.EvenCadence;
            if(preview)return;
            adaptive=prefs.Adaptive;preferred=prefs.Monitor;
            pauseOnWindow=prefs.PauseOnWindow;
            Renderer.Panorama=prefs.Panorama;
            Renderer.EfficientGraphics|=prefs.EfficientGraphics;
            Renderer.UseBc7|=prefs.LowMemory;
        }
        public int Start() {
            ApplyPreferences(DesktopPreferences.Load(DesktopPreferences.DefaultPath));
            desktopLease=new SaverLease(Key);
            yielding=!desktopLease.TryDrawing();
            if(yielding)Suspend(true);
            power=new DesktopPower();
            power.OnSuspend=delegate {
                if(releaseAt>0 || (renderer!=null && renderer.WindowDecodePending))PauseReload();
                Suspend(true);
            };
            if(preview) {
                win=new Player(this); win.Show(); win.PerformLayout();
                if(!yielding)Load(win.surface.Handle,Math.Max(1,win.surface.Width),Math.Max(1,win.surface.Height));
                Seek(5.0);
            }else{
                // Yield CPU time to interactive applications during WARP or texture loads.
                try{using(var process=Process.GetCurrentProcess())process.PriorityClass=ProcessPriorityClass.BelowNormal;}
                catch(Win32Exception){}catch(InvalidOperationException){}catch(UnauthorizedAccessException){}
                BuildTray();
                idle60=new IdleSignals60(Key,stop,activate);
                // Per-process readiness for an explicit version switch. A hidden
                // desktop can acknowledge the first successful coverage survey.
                using(var self=Process.GetCurrentProcess()){
                    ready57=new EventWaitHandle(false,EventResetMode.ManualReset,
                        Key+".ready."+AutoLaunch.Release+"."+self.Id);
                }
                events43.Enable(true);
            }
            Application.Idle+=Idle;
            try{Application.Run(app);}finally{Application.Idle-=Idle;}
            if(error!=null)throw error;
            return 0;
        }
        public void Dispose(){
            ending=true;
            if(idle60!=null)idle60.Dispose();
            if(ready57!=null)ready57.Dispose();
            operations51.Dispose();
            events43.Dispose();
            if(power!=null)power.Dispose();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            if(menu!=null)menu.Dispose();
            Release();
            if(desktopLease!=null)desktopLease.Dispose();
            if(win!=null)win.Dispose();
            app.Dispose();clock.Dispose();
        }
    }

    // A synthetic, non-interactive sibling tree exercises both shell layouts
    // without sending anything to Explorer or changing the actual wallpaper.
    sealed class MockWindow : NativeWindow,IDisposable {
        public MockWindow(IntPtr owner,bool layered) {
            bool top=owner==Z;
            CreateHandle(new CreateParams{Parent=owner,Style=(top?unchecked((int)0x80000000):Child)|Disabled,
                ExStyle=NoActivate|0x80|(layered?Layered:0),X=top?-26000:0,Y=top?-26000:0,Width=1024,Height=420});
            if(layered && !SetLayeredWindowAttributes(Handle,0,255,2))throw new Win32Exception();
            if(!SetWindowPos(Handle,Z,0,0,0,0,Show|NoActivation|3))throw new Win32Exception();
        }
        public void Dispose(){if(Handle!=Z)DestroyHandle();}
    }
    static int HostTest() {
        var retry66=new AttachRetry66();
        IntPtr p66=new IntPtr(10),q66=new IntPtr(20);
        if(retry66.Repeat(p66) || retry66.Repeat(q66) || retry66.Repeat(Z) ||
            retry66.Repeat(q66) || !retry66.Repeat(q66))throw new Exception("Access denial scope");
        foreach(bool raised in new[]{false,true}) {
            using(var root=new MockWindow(Z,false))
            using(var backing=new MockWindow(raised?root.Handle:Z,false))
            using(var view=new MockWindow(root.Handle,raised)){
                if(!raised&&!SetWindowPos(backing.Handle,root.Handle,0,0,0,0,NoActivation|3))throw new Win32Exception();
                var d=new Desk{prog=root.Handle,icons=view.Handle,iconRoot=root.Handle,
                    parent=raised?root.Handle:backing.Handle,backing=raised?backing.Handle:Z};
                RC pos; GetWindowRect(d.parent,out pos);
                var b=new Rectangle(pos.l+42,pos.t+20,768,216);
                HiddenSurface66(d,b);
                if(!d.Ready)throw new Exception("Preflight changed the shell");
                Console.WriteLine("PASS RC66 hidden preflight and release, raised="+raised);
                using(var s=new Surface(d,b)) {
                    using(var r=new Renderer(s.Handle,b.Width,b.Height)) {
                        s.Place(b,true);
                        if(!s.Aligned(b))throw new InvalidOperationException("test: placement");
                        r.Draw(9.1,false);
                        var next=new Rectangle(b.Left+1,b.Top+5,640,180);
                        s.Place(next,true); r.Resize(next.Width,next.Height);
                        r.Draw(153.45,false);
                        if(!s.Aligned(next))throw new InvalidOperationException("test: resize");
                        if((GetWindowLong(s.Handle,-20)&(NoActivate|Transparent))!=(NoActivate|Transparent))
                            throw new InvalidOperationException("test: mouse passthrough");
                    }
                    view.Dispose();
                    if(d.Contains(s.Handle))throw new InvalidOperationException("test: shell loss");
                }
                using(var replacement=new MockWindow(root.Handle,raised)) {
                    d.icons=replacement.Handle;
                    using(var s=new Surface(d,b)){
                        s.Place(b,true);
                        if(!s.Aligned(b))throw new InvalidOperationException("test: reattach");
                    }
                }
                Console.WriteLine("{0} simulated: child, stacking, input styles, draw, resize, loss & reattach OK",raised?"raised":"classic");
            }
        }
        return 0;
    }
    static bool Signal(string suffix) {
        try{using(var e=EventWaitHandle.OpenExisting(Key+suffix))return e.Set();}
        catch(WaitHandleCannotBeOpenedException){return false;}
    }
    static int Stop() {
        if(!Signal(".stop"))return 0;
        for(int i=0;i<80;i++) {
            try{using(var ev=EventWaitHandle.OpenExisting(Key+".stop")){}}
            catch(WaitHandleCannotBeOpenedException){return 0;}
            Thread.Sleep(100);
        }
        Console.Error.WriteLine("等待桌面退出超时。");
        return 1;
    }
    static int ShowStartupReport(){
        try{
            MessageBox.Show(AutoLaunch.CurrentUser().LoginReport(),Title+" · 登录启动项",
                            MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 0;
        }catch(Exception ex){
            MessageBox.Show("无法读取登录启动项。\r\n"+ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
    public static int Run(string[] args) {
        string mode=args.Length>0?args[0].ToLowerInvariant():"--desktop";
        try{
            if(mode=="--exit")return Stop();
#if !TEST
            if(mode=="--check-startup")return ShowStartupReport();
            if(mode=="--enable-startup"||mode=="--disable-startup"){
                bool on=mode=="--enable-startup";
                var config=AutoLaunch.CurrentUser();
                config.Set(on);
                string result=config.MarkerWarning??(on?"已设置登录启动快捷方式。":"已移除登录启动快捷方式。");
                MessageBox.Show(result+"\r\n\r\n"+config.LoginReport(),Title,MessageBoxButtons.OK,
                                config.MarkerWarning==null?MessageBoxIcon.Information:MessageBoxIcon.Warning);
                return 0;
            }
#endif
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            if(mode=="--check-attachment66")return Preflight66();
            if(mode=="--probe"){Desk.Probe();return 0;}
            if(mode=="--host-test")return HostTest();
            bool login=mode==AutoLaunch.Argument;
            if(login && !Restart67.AllowLogin())return 0;
            if(!login && (mode=="--desktop" || mode=="--apply")){
                var pending=new VersionSettings(AppDomain.CurrentDomain.BaseDirectory,AutoLaunch.CurrentUser(),Restart67.Read,Restart67.Choose);
                if(pending.HasRequest69()){
                    pending.Audit69("manual.blocked.deferred");
                    MessageBox.Show("已预约重启后应用。若需现在运行，请先在本版设置中取消预约。",Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
                    return 0;
                }
            }
            if(mode!="--preview"&&mode!="--desktop"&&mode!="--apply"&&!login)return 2;
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            emblem=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
            Renderer.UseBc7=Array.IndexOf(args,"--bc7")>=0;
            Renderer.EfficientGraphics=Array.IndexOf(args,"--efficient")>=0;
            Renderer.Panorama=mode=="--preview";
            if(mode=="--preview"){
                using(var player=new Runner(true,null,null))return player.Start();
            }
            bool first;
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Key+".stop",out first)) {
                if(!first){if(!login)Signal(".menu");return 0;}
                using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset,Key+".menu"))
                using(var host=new Runner(false,stop,menu)){
                    host.FromLogin=login;
                    host.Observe24=Array.IndexOf(args,"--observe24")>=0;
                    return host.Start();
                }
            }
        }catch(Exception e){
            if(mode=="--check-attachment66")return 1;
            if(mode==AutoLaunch.Argument && e is LayerDenied66){
                Console.Error.WriteLine("Mizube desktop: access denied creating desktop surface (Win32 error 5).");
                return 5;
            }
            if(mode=="--host-test"||mode=="--probe"||mode=="--exit"||mode==AutoLaunch.Argument)Console.Error.WriteLine(e.ToString());
            else MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }finally{if(emblem!=null && !Object.ReferenceEquals(emblem,SystemIcons.Application))emblem.Dispose();}
    }
}
// Mizube RC41
