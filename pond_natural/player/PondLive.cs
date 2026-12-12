using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Native, per-user desktop layer. Closing our child reveals the pre-existing wallpaper.
internal static class PondLive {
    static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string State=Path.Combine(Dir,".pond-live-status.txt");
    static readonly string StopRequest=Path.Combine(Dir,".pond-live-stop.txt");
    const int Child=0x40000000, ClipSiblings=0x04000000, ClipChildren=0x02000000;
    const int NoActivate=0x08000000, Transparent=0x00000020, ToolWindow=0x00000080;
    const int ShowNoActivate=4;
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;

    [StructLayout(LayoutKind.Sequential)] struct Pnt{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] struct Box{public int Left,Top,Right,Bottom;}
    delegate bool EnumCB(IntPtr w,IntPtr state);
    [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")]static extern int GetSystemMetrics(int metric);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")]static extern bool EnumWindows(EnumCB cb,IntPtr state);
    [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,EnumCB cb,IntPtr state);
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr window,uint message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")]static extern bool MapWindowPoints(IntPtr from,IntPtr to,ref Pnt at,uint count);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Box r);
    [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr child);
    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint flag);
    [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int show);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr param);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder text,int length);

    sealed class Layer {
        public IntPtr Parent,Above,Below;
        public bool Raised,Test;
        public int W,H,X,Y;
    }
    sealed class VideoSurface : FrameworkElement {
        public MediaPlayer Media;
        protected override void OnRender(DrawingContext dc) {
            if(ActualWidth<=0||ActualHeight<=0)return;
            var box=new Rect(0,0,ActualWidth,ActualHeight);
            dc.DrawRectangle(Brushes.Black,null,box);
            if(Media==null||Media.NaturalVideoWidth==0||Media.NaturalVideoHeight==0)return;
            double scale=Math.Max(ActualWidth/Media.NaturalVideoWidth,ActualHeight/Media.NaturalVideoHeight);
            double w=Media.NaturalVideoWidth*scale,h=Media.NaturalVideoHeight*scale;
            dc.PushClip(new RectangleGeometry(box));
            dc.DrawVideo(Media,new Rect((ActualWidth-w)/2,(ActualHeight-h)/2,w,h));
            dc.Pop();
        }
    }
    static string Class(IntPtr h){var s=new StringBuilder(150);GetClassName(h,s,s.Capacity);return s.ToString();}
    static bool InOrder(IntPtr target,IntPtr expected,uint direction) {
        if(expected==IntPtr.Zero)return true;
        for(int i=0;i<120;i++){target=GetWindow(target,direction);if(target==expected)return true;if(target==IntPtr.Zero)break;}
        return false;
    }
    static bool IsAttached(IntPtr h,Layer l) {
        if(h==IntPtr.Zero||!IsWindow(h)||GetParent(h)!=l.Parent||!IsWindow(l.Parent)
            ||(l.Raised&&(!InOrder(h,l.Above,3)||!InOrder(h,l.Below,2))))return false;
        bool above=true;
        EnumChildWindows(l.Parent,delegate(IntPtr window,IntPtr ignored){
            if(GetParent(window)==l.Parent&&IsWindowVisible(window)&&Class(window).StartsWith("WPEDesktop",StringComparison.OrdinalIgnoreCase))
                above=above&&InOrder(h,window,2);
            return above;
        },IntPtr.Zero);
        return above;
    }
    static Layer FindLayer(bool test) {
        if(test) {
            int w=GetSystemMetrics(0),h=GetSystemMetrics(1);
            var l=new Layer{Parent=CreateWindowEx(0,"STATIC","Pond off-screen verification",unchecked((int)0x80000000),0,0,w,h,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero),W=w,H=h,Raised=true,Test=true};
            if(l.Parent==IntPtr.Zero)throw new InvalidOperationException("Off-screen test host could not be created.");
            l.Below=CreateWindowEx(0,"STATIC","Backdrop",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            l.Above=CreateWindowEx(0,"STATIC","Icons",Child,0,0,1,1,l.Parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            SetWindowPos(l.Above,IntPtr.Zero,0,0,1,1,0x0010);
            return l;
        }
        if(GetSystemMetrics(80)!=1)throw new InvalidOperationException("This native entry targets one connected display. Use Wallpaper Engine to choose among multiple monitors.");
        var result=new Layer{W=GetSystemMetrics(0),H=GetSystemMetrics(1)};
        var progman=FindWindow("Progman",null);
        if(progman==IntPtr.Zero)throw new InvalidOperationException("Windows Explorer desktop was not found.");
        for(int attempt=0;attempt<2;attempt++) {
            IntPtr icons=FindWindowEx(progman,IntPtr.Zero,"SHELLDLL_DefView",null);
            IntPtr backing=FindWindowEx(progman,IntPtr.Zero,"WorkerW",null);
            if(icons!=IntPtr.Zero&&backing!=IntPtr.Zero) {
                result.Parent=progman;result.Above=icons;result.Below=backing;result.Raised=true;break;
            }
            EnumWindows(delegate(IntPtr top,IntPtr ignore) {
                if(FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero) {
                    var behind=FindWindowEx(IntPtr.Zero,top,"WorkerW",null);
                    if(behind!=IntPtr.Zero) {result.Parent=behind;return false;}
                }
                return true;
            },IntPtr.Zero);
            if(result.Parent!=IntPtr.Zero)break;
            if(attempt==0){IntPtr reply;SendMessageTimeout(progman,0x052C,new IntPtr(0xD),new IntPtr(1),2,1000,out reply);}
        }
        if(result.Parent==IntPtr.Zero)throw new InvalidOperationException("Windows Explorer did not provide a desktop layer behind the icons.");
        var origin=new Pnt();MapWindowPoints(IntPtr.Zero,result.Parent,ref origin,1);result.X=origin.X;result.Y=origin.Y;
        return result;
    }
    static HwndSource Attach(Layer target,VideoSurface picture,Action<int> hotkey) {
        var param=new HwndSourceParameters("Pond Nature Desktop") {
            ParentWindow=target.Parent, WindowStyle=Child|ClipChildren|ClipSiblings,
            ExtendedWindowStyle=NoActivate|Transparent|ToolWindow,UsesPerPixelTransparency=target.Raised,
            PositionX=target.X,PositionY=target.Y,Width=target.W,Height=target.H
        };
        HwndSource source;
        try{source=new HwndSource(param);}
        catch(System.ComponentModel.Win32Exception ex){
            throw new InvalidOperationException("Windows declined creation of the playback child under "+Class(target.Parent)+" (Win32 "+ex.NativeErrorCode+").",ex);
        }
        source.CompositionTarget.BackgroundColor=target.Raised?Colors.Transparent:Colors.Black;
        source.RootVisual=picture;source.SizeToContent=SizeToContent.Manual;
        source.AddHook(delegate(IntPtr h,int m,IntPtr w,IntPtr l,ref bool done) {
            if(m==0x84){done=true;return new IntPtr(-1);} // Let Explorer's icon layer receive input.
            if(m==0x0312){done=true;hotkey(w.ToInt32());return IntPtr.Zero;}
            return IntPtr.Zero;
        });
        var positioned=SetWindowPos(source.Handle,target.Above,target.X,target.Y,target.W,target.H,0x0010|0x0040);
        if(!positioned||!IsAttached(source.Handle,target)){
            string detail=target.Test?String.Format(" position={0}, parent={1}/{2}, above={3} previous={4}, below={5} next={6}.",positioned,GetParent(source.Handle),target.Parent,target.Above,GetWindow(source.Handle,3),target.Below,GetWindow(source.Handle,2)):"";
            source.Dispose();throw new InvalidOperationException("Windows did not place the playback surface behind the desktop icons."+detail);
        }
        if(!target.Test)ShowWindow(source.Handle,ShowNoActivate);
        return source;
    }
    static void Atomic(string path,string[] content) {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(temp,content,Encoding.UTF8);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    static string[] Read(string path){try{return File.ReadAllLines(path,Encoding.UTF8);}catch(IOException){return new string[0];}}
    static string Q(string v){return "\""+v.Replace("\"","\\\"")+"\"";}
    static int NonUniformPixels(MediaPlayer media) {
        var dv=new DrawingVisual();using(var dc=dv.RenderOpen())dc.DrawVideo(media,new Rect(0,0,120,34));
        var img=new RenderTargetBitmap(120,34,96,96,PixelFormats.Pbgra32);img.Render(dv);byte[] pixels=new byte[120*34*4];img.CopyPixels(pixels,120*4,0);
        int count=0;for(int i=0;i<pixels.Length;i+=4)if(pixels[i]!=pixels[0]||pixels[i+1]!=pixels[1]||pixels[i+2]!=pixels[2])count++;
        return count;
    }
    static string Scene(string path) {
        string name=Path.GetFileName(path);
        return String.Equals(name,"Pond.mp4",StringComparison.OrdinalIgnoreCase)?"pond":
            String.Equals(name,"Forest.mp4",StringComparison.OrdinalIgnoreCase)?"forest":"other";
    }
    sealed class Playback {
        public MediaPlayer Media,Next;
        public string PathNow="",PathNext="",AckNext,Problem,NextError;
        public bool Paused,NextOpened;
        public DateTime LoadAt;
        public readonly VideoSurface Picture=new VideoSurface{IsHitTestVisible=false};
        public void FinishAck(string ack,bool ok,string message) {
            if(ack!=null)Atomic(ack,new[]{ok?"ok":"error",message});
        }
        public void Open(string path,string ack) {
            if(!File.Exists(path)){FinishAck(ack,false,"Scene file is missing.");return;}
            if(String.Equals(PathNow,path,StringComparison.OrdinalIgnoreCase)&&Next==null){FinishAck(ack,true,"Already showing "+Scene(path));return;}
            if(Next!=null){var old=Next;Next=null;old.Close();FinishAck(AckNext,false,"A newer scene selection replaced this request.");}
            var p=new MediaPlayer{IsMuted=true};
            Next=p;NextOpened=false;NextError=null;PathNext=path;AckNext=ack;LoadAt=DateTime.UtcNow;
            p.MediaOpened+=delegate{if(Next==p){if(p.NaturalVideoWidth<1)NextError="Windows could not decode the video.";else{NextOpened=true;p.Play();}}};
            p.MediaEnded+=delegate{if(p==Media||p==Next){p.Position=TimeSpan.Zero;if(p==Next||!Paused)p.Play();}};
            p.MediaFailed+=delegate(object s,ExceptionEventArgs e){if(Next==p)NextError=e.ErrorException.Message;else if(Media==p)Problem=e.ErrorException.Message;};
            p.Open(new Uri(path));
        }
        public void Update() {
            if(Problem!=null)throw new InvalidOperationException(Problem);
            if(Next==null)return;
            var age=(DateTime.UtcNow-LoadAt).TotalSeconds;
            if(age>15&&NextError==null)NextError="Media decoding did not start in time.";
            if(NextError!=null){
                string reason=NextError;var bad=Next;Next=null;bad.Close();
                FinishAck(AckNext,false,reason);AckNext=null;
                if(Media==null)throw new InvalidOperationException(reason);
                return;
            }
            if(!NextOpened||Next.Position.TotalMilliseconds<65)return;
            if(NonUniformPixels(Next)<30){if(age>10)NextError="No visible decoded frame was found.";return;}
            var previous=Media;Media=Next;Next=null;PathNow=PathNext;
            if(Paused)Media.Pause();Picture.Media=Media;Picture.InvalidateVisual();
            if(previous!=null)previous.Close();
            FinishAck(AckNext,true,"Playing "+Scene(PathNow));AckNext=null;
        }
        public void Command(string cmd,string sceneRoot,string ack) {
            if(cmd=="pond"||cmd=="forest"){Open(Path.Combine(sceneRoot,cmd=="pond"?"Pond.mp4":"Forest.mp4"),ack);return;}
            if(cmd!="pause"&&cmd!="resume"&&cmd!="toggle"){FinishAck(ack,false,"Unknown command.");return;}
            Paused=cmd=="toggle"?!Paused:cmd=="pause";
            if(Media!=null){if(Paused)Media.Pause();else Media.Play();}
            FinishAck(ack,true,Paused?"Paused":"Playing");
        }
        public void Close(){var a=Media;var b=Next;Media=null;Next=null;if(a!=null)a.Close();if(b!=null)b.Close();}
    }
    static int Host(string file,string ticket,bool test,bool testActions=false) {
        if(!File.Exists(file))throw new FileNotFoundException("Media file is missing.",file);
        Layer layer=null;HwndSource surface=null;var playback=new Playback();
        bool confirmed=false;string error=null;int samples=0,keys=0,testStage=0;double pausedAt=0;
        string sceneRoot=Path.GetDirectoryName(file);
        string lastPublishedScene=null;bool lastPublishedPause=false;DateTime lastPublished=DateTime.MinValue;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(360)};
        try {
            timer.Tick+=delegate{
                try{
                    if(!test&&Read(StopRequest).FirstOrDefault()==ticket){Dispatcher.ExitAllFrames();return;}
                    if(!test)foreach(string request in Directory.GetFiles(Dir,".pond-request-"+ticket+"-*.txt").OrderBy(p=>p,StringComparer.Ordinal)) {
                        string cmd=Read(request).FirstOrDefault();if(cmd==null)continue;
                        File.Delete(request);playback.Command(cmd,sceneRoot,request+".ack");
                    }
                    playback.Update();if(playback.Media==null)return;
                    if(surface==null){
                        layer=FindLayer(test);
                        surface=Attach(layer,playback.Picture,delegate(int id){if(id>=1&&id<=3)playback.Command(id==1?"pond":id==2?"forest":"toggle",sceneRoot,null);});
                        if(!test){uint[] codes={0x31,0x32,0x50};for(int i=0;i<codes.Length;i++)if(RegisterHotKey(surface.Handle,i+1,0x4003,codes[i]))keys|=1<<i;}
                        playback.Picture.InvalidateVisual();
                    }
                    if(!IsAttached(surface.Handle,layer))throw new InvalidOperationException("Windows Explorer's desktop layer changed. Run Set-Desktop.cmd to reattach.");
                    Box r;GetWindowRect(surface.Handle,out r);
                    string geometry=(r.Right-r.Left)+"x"+(r.Bottom-r.Top);
                    if(r.Right-r.Left!=layer.W||r.Bottom-r.Top!=layer.H)throw new InvalidOperationException("The desktop surface is not the requested monitor size.");
                    if(!test&&!IsWindowVisible(surface.Handle))throw new InvalidOperationException("Windows did not show the desktop playback surface.");
                    confirmed=true;double pos=playback.Media.Position.TotalSeconds;
                    if(test){
                        Console.WriteLine("Verified hidden parent/z-order "+geometry+", media "+playback.Media.NaturalVideoWidth+"x"+playback.Media.NaturalVideoHeight+", "+Scene(playback.PathNow)+", paused="+playback.Paused+", position "+pos.ToString("0.00",Invariant));
                        if(!testActions){if(++samples>=3)Dispatcher.ExitAllFrames();}
                        else if(testStage==0){PostMessage(surface.Handle,0x0312,new IntPtr(3),IntPtr.Zero);testStage++;}
                        else if(testStage==1&&playback.Paused){pausedAt=pos;testStage++;}
                        else if(testStage==2&&Math.Abs(pos-pausedAt)<.02){PostMessage(surface.Handle,0x0312,new IntPtr(2),IntPtr.Zero);testStage++;}
                        else if(testStage==3&&Scene(playback.PathNow)=="forest"&&playback.Paused){PostMessage(surface.Handle,0x0312,new IntPtr(3),IntPtr.Zero);testStage++;}
                        else if(testStage==4&&Scene(playback.PathNow)=="forest"&&!playback.Paused&&pos>.35){PostMessage(surface.Handle,0x0312,new IntPtr(1),IntPtr.Zero);testStage++;}
                        else if(testStage==5&&Scene(playback.PathNow)=="pond"&&!playback.Paused){Console.WriteLine("Hotkey pause, switch while paused, resume, and return to pond verified.");Dispatcher.ExitAllFrames();}
                        if(testActions&&++samples>50)throw new InvalidOperationException("Self-test timed out waiting for hotkeys or scene playback.");
                    }else if(lastPublishedScene!=playback.PathNow||lastPublishedPause!=playback.Paused||(DateTime.UtcNow-lastPublished).TotalSeconds>=2) {
                        Atomic(State,new[]{ticket,"active",playback.PathNow,geometry,Class(layer.Parent),layer.Raised?"under-icon-view/above-backdrop-and-wallpaper-engine":"worker-behind-icons/above-wallpaper-engine",pos.ToString("0.000",Invariant),DateTime.UtcNow.Ticks.ToString(),surface.Handle.ToInt64().ToString(),playback.Paused?"paused":"playing",keys.ToString()});
                        lastPublished=DateTime.UtcNow;lastPublishedScene=playback.PathNow;lastPublishedPause=playback.Paused;
                    }
                }catch(Exception ex){error=test?ex.ToString():ex.Message;Dispatcher.ExitAllFrames();}
            };
            playback.Open(file,null);timer.Start();Dispatcher.Run();
        }finally{
            timer.Stop();playback.Close();if(surface!=null){if(!test)for(int i=1;i<=3;i++)UnregisterHotKey(surface.Handle,i);surface.Dispose();}
            if(test&&layer!=null&&layer.Parent!=IntPtr.Zero)DestroyWindow(layer.Parent);
            if(!test)Atomic(State,new[]{ticket,error==null?"stopped":"error",file,error??"Playback layer closed.",DateTime.UtcNow.Ticks.ToString()});
        }
        if(error!=null)throw new InvalidOperationException(error);
        return confirmed?0:1;
    }
    static bool Active(string[] state) {
        long stamp,hwnd;
        return state.Length>=9&&state[1]=="active"&&long.TryParse(state[7],out stamp)&&long.TryParse(state[8],out hwnd)
            &&DateTime.UtcNow.Ticks-stamp<TimeSpan.FromSeconds(15).Ticks&&IsWindow(new IntPtr(hwnd));
    }
    static int Start(string file) {
        file=Path.GetFullPath(file);
        if(!File.Exists(file))throw new FileNotFoundException("Media file is missing.",file);
        var current=Read(State);
        if(Active(current)) {
            if(String.Equals(current[2],file,StringComparison.OrdinalIgnoreCase)){Console.WriteLine("Already playing on the desktop.");return 0;}
            if(Scene(file)!="other"&&String.Equals(Path.GetDirectoryName(current[2]),Path.GetDirectoryName(file),StringComparison.OrdinalIgnoreCase))return Command(Scene(file));
            throw new InvalidOperationException("Stop the other pond playback before switching this package to a different video.");
        }
        string ticket=Guid.NewGuid().ToString("N");
        var info=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"host "+Q(file)+" "+ticket) {
            WorkingDirectory=Dir,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
        };
        using(Process p=Process.Start(info)) {
            for(int i=0;i<75;i++){
                Thread.Sleep(240);var state=Read(State);
                if(state.FirstOrDefault()==ticket&&Active(state)){Console.WriteLine("Verified desktop playback: "+state[3]+", "+state[4]+", "+state[5]+", video position "+state[6]+"s.");return 0;}
                if(state.Length>=4&&state[0]==ticket&&state[1]=="error")throw new InvalidOperationException(state[3]);
                if(p.HasExited)throw new InvalidOperationException("The desktop player exited before a render frame could be confirmed.");
            }
            Atomic(StopRequest,new[]{ticket});throw new InvalidOperationException("Playback was not confirmed in time.");
        }
    }
    static int Stop() {
        var state=Read(State);
        if(!Active(state)){Console.WriteLine("No running pond desktop was found.");return 0;}
        Atomic(StopRequest,new[]{state[0]});
        for(int i=0;i<20;i++){Thread.Sleep(200);if(!Active(Read(State))){Console.WriteLine("Playback stopped. The underlying desktop is visible.");return 0;}}
        throw new InvalidOperationException("Could not confirm that the native playback window closed.");
    }
    static int Command(string cmd) {
        var state=Read(State);
        if(!Active(state)){
            if(cmd=="pond"||cmd=="forest")return Start(Path.Combine(Dir,cmd=="pond"?"Pond.mp4":"Forest.mp4"));
            throw new InvalidOperationException("The pond desktop is not running.");
        }
        if((cmd=="pond"||cmd=="forest")&&!File.Exists(Path.Combine(Path.GetDirectoryName(state[2]),cmd=="pond"?"Pond.mp4":"Forest.mp4")))
            throw new FileNotFoundException("The selected scene video is missing.");
        string request=Path.Combine(Dir,".pond-request-"+state[0]+"-"+DateTime.UtcNow.Ticks+"-"+Guid.NewGuid().ToString("N")+".txt");
        Atomic(request,new[]{cmd});
        for(int i=0;i<95;i++){
            Thread.Sleep(180);var ack=Read(request+".ack");if(ack.Length<2)continue;
            File.Delete(request+".ack");if(ack[0]!="ok")throw new InvalidOperationException(ack[1]);
            Console.WriteLine(ack[1]);return 0;
        }
        if(File.Exists(request))File.Delete(request);
        throw new InvalidOperationException("The desktop did not acknowledge the request within the time limit.");
    }
    static string Bool(bool value){return value?"true":"false";}
    static int Status(bool json) {
        var s=Read(State);bool active=Active(s),paused=active&&s.Length>9&&s[9]=="paused";int keys=0;
        if(active&&s.Length>10)Int32.TryParse(s[10],out keys);
        string[] size=active?s[3].Split('x'):new[]{"0","0"};
        double pos=0;if(active)double.TryParse(s[6],NumberStyles.Float,Invariant,out pos);
        if(json)Console.WriteLine("{\"active\":"+Bool(active)+",\"scene\":\""+(active?Scene(s[2]):"other")+"\",\"paused\":"+Bool(paused)+",\"width\":"+size[0]+",\"height\":"+size[1]+",\"position\":"+pos.ToString("0.000",Invariant)+",\"hotkeys\":{\"pond\":"+Bool((keys&1)!=0)+",\"forest\":"+Bool((keys&2)!=0)+",\"pause\":"+Bool((keys&4)!=0)+"}}");
        else Console.WriteLine(active?"Desktop active: "+s[3]+" "+s[4]+" "+s[5]+" position="+s[6]:"No active pond desktop.");
        return json||active?0:2;
    }
    [STAThread] static int Main(string[] args) {
        try{
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            string cmd=args.Length==0?"status":args[0].ToLowerInvariant();
            if(cmd=="status")return Status(args.Contains("--json"));
            if(cmd=="start"&&args.Length==2)return Start(args[1]);
            if(cmd=="host"&&args.Length==3)return Host(Path.GetFullPath(args[1]),args[2],false);
            if(cmd=="selftest"&&args.Length==2)return Host(Path.GetFullPath(args[1]),"",true);
            if(cmd=="selftest-actions"&&args.Length==2)return Host(Path.GetFullPath(args[1]),"",true,true);
            if(cmd=="switch"&&args.Length==2&&(args[1]=="pond"||args[1]=="forest"))return Command(args[1]);
            if(cmd=="pause"||cmd=="resume"||cmd=="toggle")return Command(cmd);
            if(cmd=="stop")return Stop();
            throw new ArgumentException("Usage: PondLive start video.mp4 | switch pond|forest | pause | resume | toggle | status --json | stop.");
        }catch(Exception ex){Console.Error.WriteLine(args.Length>0&&args[0]=="selftest"?ex.ToString():ex.Message);return 1;}
    }
}
