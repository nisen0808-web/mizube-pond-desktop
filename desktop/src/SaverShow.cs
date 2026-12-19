using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

public static partial class Host {
    sealed class SaverWindow : Form {
        readonly Bitmap art;
        readonly Action exit;
        internal bool playing;
        internal SaverWindow(Rectangle bounds,Bitmap image,Action close){
            art=image;exit=close;Text=Title;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;
            BackColor=Color.Black;ShowInTaskbar=false;TopMost=true;
            Bounds=bounds;
        }
        protected override bool ShowWithoutActivation {get{return art==null;}}
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){
            if(art==null)e.Graphics.Clear(Color.Black);
            else if(!playing)PaintPoster(e.Graphics,ClientRectangle,art);
        }
        protected override void WndProc(ref Message m){
            // Activation can pump messages before Application.Run installs its filter.
            if(exit!=null && (ExitInput(m.Msg,Point.Empty,Point.Empty) ||
                m.Msg==0x7E || m.Msg==0x10 || (m.Msg==0x1C && m.WParam==IntPtr.Zero))){
                exit();return;
            }
            base.WndProc(ref m);
        }
    }

    // Keep the saver lease and still frame throughout recovery. Only one
    // Prepare may be outstanding. Retry at 2/10/60 s, then probe once per five minutes while visible.
    internal sealed class SaverRetry40 {
        int failures;
        bool hidden;
        double due,stable=-1,last=-1;
        internal void Visibility44(double now,bool dark){
            if(dark){hidden=true;Break();return;}
            if(hidden && failures>=4)due=Math.Min(due,now+2);
            hidden=false;
        }
        internal bool Allowed(double now){return !hidden && now>=due;}
        internal void Failed(double now){
            failures=Math.Min(4,failures+1);stable=-1;
            due=now+(failures==1?2:failures==2?10:failures==3?60:300);
        }
        internal void Presented(double now){
            if(stable<0 || now-last>2 || now<last)stable=now;
            last=now;
            if(now-stable>=60){failures=0;due=0;}
        }
        internal void Break(){stable=-1;}
        internal static double Period(int limit,bool pressure){return limit>0 || pressure?1.0/15:1.0/30;}
    }
    sealed class SaverShow : IDisposable,IMessageFilter {
        readonly SaverRetry40 retry40=new SaverRetry40();
        readonly SaverLease lease;
        readonly List<SaverWindow> masks=new List<SaverWindow>();
        readonly Clock clock=new Clock();
        readonly object gate=new object();
        readonly Bitmap poster=Poster();
        readonly ApplicationContext app=new ApplicationContext();
        SaverWindow main;
        Point origin;
        DesktopPower power;
        Renderer gpu,ready;
        bool quit,disposed,requested,failed;
        double poll,next,started;
        public SaverShow(SaverLease current){lease=current;}
        void Exit(){if(!quit){quit=true;app.ExitThread();}}
        public bool PreFilterMessage(ref Message m){
            if(!ExitInput(m.Msg,origin,m.Msg==0x200?Cursor.Position:origin))return false;
            Exit();return true;
        }
        public void Run(){
            try{using(var p=Process.GetCurrentProcess())p.PriorityClass=ProcessPriorityClass.BelowNormal;}
            catch(System.ComponentModel.Win32Exception){}catch(UnauthorizedAccessException){}
            var prefs=DesktopPreferences.Load(DesktopPreferences.DefaultPath);
            Renderer.Panorama=prefs.Panorama;
            Renderer.EfficientGraphics=prefs.EfficientGraphics;
            Renderer.UseBc7=prefs.LowMemory;
            Screen screen=Display(prefs.Monitor)??Screen.PrimaryScreen;
            if(screen==null)return;
            power=new DesktopPower();
            main=new SaverWindow(screen.Bounds,poster,Exit);
            foreach(var s in Screen.AllScreens)if(s.DeviceName!=screen.DeviceName)
                masks.Add(new SaverWindow(s.Bounds,null,Exit));
            origin=Cursor.Position;
            Application.AddMessageFilter(this);Cursor.Hide();
            try{
                foreach(var mask in masks)mask.Show();
                main.Show();
                if(quit)return;
                main.Update();
                if(quit)return;
                Application.Idle+=Idle;
                Application.Run(app);
            }finally{
                Application.Idle-=Idle;
                Application.RemoveMessageFilter(this);
                Cursor.Show();
            }
        }
        // Only a hardware renderer is created. If the adapter is unavailable
        // leave the still frame visible without falling back to CPU rendering.
        void Prepare(object state){
            Renderer r=null;
            try{r=new Renderer(IntPtr.Zero,4,4,true);}
            catch(Exception e){Trace.WriteLine("Saver device: "+e.Message);}
            lock(gate){
                if(!disposed){ready=r;failed=r==null;return;}
            }
            if(r!=null)r.Dispose();
        }
        void Idle(object sender,EventArgs args){
            MSG msg;
            while(!quit && !PeekMessage(out msg,Z,0,0,0))Step();
        }
        void Step(){
            double now=clock.Now;
            if(now>=poll || power.Changed){
                power.Survey();poll=now+.5;
                if(ExitInput(0x200,origin,Cursor.Position)){Exit();return;}
            }
            retry40.Visibility44(now,power.Hidden);
            if(power.Hidden){clock.Wait(.2);return;}
            if(gpu==null){
                if(!requested && retry40.Allowed(now) && !lease.DrawingPresent()){
                    requested=true;
                    try{if(!ThreadPool.QueueUserWorkItem(Prepare))failed=true;}
                    catch(NotSupportedException){failed=true;}
                }
                bool still;
                lock(gate){gpu=ready;ready=null;still=failed;failed=false;}
                if(still && gpu==null){requested=false;retry40.Failed(now);}
                if(gpu==null){clock.Wait(requested?.05:.5);return;}
                if(quit || disposed)return;
                try{
                    gpu.AttachWindow(main.Handle,main.ClientSize.Width,main.ClientSize.Height);
                    started=next=clock.Now;
                    if(quit || disposed || power.Hidden)return;
                }catch(Exception){Fallback();return;}
            }
            if(now<next){clock.Wait(Math.Min(.1,next-now));return;}
            try{
                if(gpu.Occluded && !gpu.ProbeVisibility()){retry40.Break();next=clock.Now+.25;return;}
                double t=now-started;
                gpu.Monitor36();
                long submitted40=gpu.Presented38;
                gpu.Draw(t%Renderer.MeadowPeriod,t%Renderer.SkyPeriod,false);
                main.playing=!gpu.Occluded;
                if(gpu.Presented38!=submitted40)retry40.Presented(clock.Now);else retry40.Break();
                double period=SaverRetry40.Period(power.Limit,gpu.Pressure36);
                next+=period;
                double wake=clock.Now;
                if(gpu.Occluded)next=wake+.25;
                else if(next<wake)next=wake+period;
            }catch(Exception){Fallback();}
        }
        void Fallback(){
            if(gpu!=null){gpu.Dispose();gpu=null;}
            requested=false;retry40.Failed(clock.Now);
            main.playing=false;main.Invalidate();
        }
        public void Dispose(){
            Renderer discard;
            lock(gate){disposed=true;discard=ready;ready=null;}
            if(discard!=null)discard.Dispose();
            if(gpu!=null)gpu.Dispose();
            if(power!=null)power.Dispose();
            if(main!=null)main.Dispose();
            foreach(var mask in masks)mask.Dispose();
            poster.Dispose();clock.Dispose();app.Dispose();
        }
    }
}
// Mizube RC41
