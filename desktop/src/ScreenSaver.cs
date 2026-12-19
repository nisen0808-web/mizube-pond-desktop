using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public static partial class Host {
    // The .scr entry point never runs the wallpaper, creates a login shortcut
    // or displays an exception dialog on the screen saver desktop.
    internal static char SaverCommand(string[] args,out IntPtr parent){
        parent=Z;
        if(args.Length==0)return 'c';
        string arg=args[0].Trim();
        if(arg.Length<2 || (arg[0]!='/' && arg[0]!='-') || args.Length>2)return '?';
        char mode=Char.ToLowerInvariant(arg[1]);
        if(mode=='s')return arg.Length==2 && args.Length==1?'s':'?';
        if(mode!='p' && mode!='c')return '?';
        string tail=arg.Substring(2);
        if(tail.Length>0 && tail[0]!=':' && tail[0]!=' ')return '?';
        tail=tail.TrimStart(':',' ');
        if(args.Length==2){
            if(tail.Length!=0)return '?';
            tail=args[1].Trim();
        }
        if(tail.Length==0)return mode=='c'?'c':'?';
        long value;
        if(!Int64.TryParse(tail,NumberStyles.None,CultureInfo.InvariantCulture,out value) ||
           value<0 || (value==0 && mode=='p'))return '?';
        parent=new IntPtr(value);
        return mode;
    }

    internal static int ScreenSaverMain(string[] args){
        try{
            IntPtr parent;
            char mode=SaverCommand(args,out parent);
            if(mode=='?')return 2;
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            if(mode=='c'){
                MessageBox.Show("水边的电车  ·  动态屏幕保护\n\n沿用动态桌面的显示器和构图，最高每秒 30 帧。\n移动鼠标、点击或按键可退出。\n\n等待时间和恢复时的登录选项由 Windows 屏幕保护程序设置管理。",
                    Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
                return 0;
            }
            if(mode=='p')return MiniPreview(parent);
            using(var lease=new SaverLease(Key)){
                if(!lease.TrySaver())return 0;
                using(var show=new SaverShow(lease))show.Run();
            }
            return 0;
        }catch(Exception e){Trace.WriteLine("Mizube screen saver: "+e.Message);return 1;}
    }
    static Bitmap Poster(){
        using(Stream s=typeof(Host).Assembly.GetManifestResourceStream("SaverPreview.png"))
        using(Bitmap original=new Bitmap(s))return new Bitmap(original);
    }
    static void PaintPoster(Graphics g,Rectangle box,Bitmap image,bool native=false){
        if(native && Poster67.Paint(g,box))return;
        g.Clear(Color.Black);
        double scale=Math.Min(box.Width/(double)image.Width,box.Height/(double)image.Height);
        int w=(int)Math.Round(image.Width*scale),h=(int)Math.Round(image.Height*scale);
        if(w>0 && h>0){
            g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.DrawImage(image,(box.Width-w)/2,(box.Height-h)/2,w,h);
        }
    }

    // Control Panel only needs a thumbnail. No second texture set, tray icon,
    // animation timer, keyboard hook or focus change for /p.
    sealed class Thumbnail : NativeWindow,IDisposable {
        readonly Bitmap art;
        public bool done;
        readonly bool native;
        internal Thumbnail(IntPtr parent,int w,int h,bool native=false){
            this.native=native;
            art=Poster();
            try{
                CreateHandle(new CreateParams{Parent=parent,Style=Child|Disabled|0x10000000,
                    ExStyle=NoActivate,Width=w,Height=h});
            }catch{art.Dispose();throw;}
        }
        [StructLayout(LayoutKind.Sequential)] struct Paint {
            public IntPtr dc; public int erase; public RC box;
            public int restore,update;
            public long reserved1,reserved2,reserved3,reserved4;
        }
        [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr window,out Paint ps);
        [DllImport("user32.dll")] static extern bool EndPaint(IntPtr window,ref Paint ps);
        protected override void WndProc(ref Message m){
            if(m.Msg==0x0F){
                Paint ps;IntPtr dc=BeginPaint(m.HWnd,out ps);
                try{
                    RC r;
                    if(dc!=Z && GetClientRect(m.HWnd,out r))
                        using(var g=Graphics.FromHdc(dc))PaintPoster(g,new Rectangle(0,0,r.r,r.b),art,native);
                }finally{EndPaint(m.HWnd,ref ps);}
                return;
            }
            if(m.Msg==0x14){m.Result=new IntPtr(1);return;}
            if(m.Msg==2 || m.Msg==0x82 || m.Msg==0x10)done=true;
            base.WndProc(ref m);
        }
        public void Dispose(){if(Handle!=Z && IsWindow(Handle))DestroyHandle();art.Dispose();}
    }
    static int MiniPreview(IntPtr parent){
        RC r;
        if(parent==Z || !IsWindow(parent) || !GetClientRect(parent,out r))return 2;
        int w=Math.Max(1,r.r),h=Math.Max(1,r.b);
        using(var view=new Thumbnail(parent,w,h))
        using(var timer=new Timer{Interval=250})
        using(var app=new ApplicationContext()){
            timer.Tick+=delegate{
                if(view.done || view.Handle==Z || !IsWindow(parent) || GetParent(view.Handle)!=parent ||
                   !GetClientRect(parent,out r)){app.ExitThread();return;}
                if(w!=r.r || h!=r.b){
                    w=r.r;h=r.b;
                    SetWindowPos(view.Handle,Z,0,0,w,h,NoActivation|KeepZ);
                }
            };
            timer.Start();Application.Run(app);
        }
        return 0;
    }

    internal static bool ExitInput(int msg,Point origin,Point current){
        switch(msg){
            case 0x100:case 0x104: // key, system key
            case 0x201:case 0x204:case 0x207:case 0x20A:case 0x20B:case 0x20E:
            case 0x240:case 0x246: // touch, pointer down
                return true;
            case 0x200:
                return Math.Abs((long)current.X-origin.X)>=3 || Math.Abs((long)current.Y-origin.Y)>=3;
            default:return false;
        }
    }
}
