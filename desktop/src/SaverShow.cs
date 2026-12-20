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
            else if(!playing)PaintPoster(e.Graphics,ClientRectangle,art,true);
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
    // The scratch surface is 4x4. Choose the texture layout from the real
    // target instead, even on adapters that fall back to ordinary textures.
    internal static bool NativeSaver52(Size target){
        return target.Width==7680 && target.Height==2160;
    }
    internal static bool TiledSaver52(Size target,bool efficient,bool bc7){
        return NativeSaver52(target) && !efficient && !bc7;
    }
    internal sealed class SaverIdle53 {
        double deadline=-1,previous=-1,elapsed;
        bool released;
        internal void Freeze(){previous=-1;}
        internal double Sample(double now){
            if(previous>=0 && now>previous)elapsed+=now-previous;
            previous=now;
            return elapsed;
        }
        internal bool ReleaseDue(double now,bool hidden){
            if(!hidden){deadline=-1;released=false;return false;}
            Freeze();
            if(deadline<0)deadline=now+30;
            if(released || now<deadline)return false;
            released=true;
            return true;
        }
        internal double Delay(double now,bool subscribed){
            double fallback=subscribed?30:.5;
            return released?fallback:Math.Max(0,Math.Min(fallback,deadline-now));
        }
    }
    // All but Current() run inside the publication lock. Invalidating work
    // prevents publication but does not release the worker slot until cleanup.
    internal sealed class SaverWork53 {
        volatile int generation;
        bool busy;
        internal bool Start(out int ticket){
            ticket=generation;
            if(busy)return false;
            busy=true;return true;
        }
        internal bool Current(int ticket){return ticket==generation;}
        internal void Cancel(){generation++;}
        internal void Finish(){busy=false;}
    }
    sealed class SaverShow : IDisposable,IMessageFilter {
        readonly SaverRetry40 retry40=new SaverRetry40();
        readonly SaverIdle53 idle53=new SaverIdle53();
        readonly SaverWork53 work53=new SaverWork53();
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
        Size preparedSize;
        double poll,next,sessionCheck;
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
            power.OnSuspend=delegate{idle53.Freeze();retry40.Break();};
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
        void Request(Size size){
            lock(gate){
                int ticket;
                if(quit || disposed || requested || !work53.Start(out ticket))return;
                requested=true;
                try{
                    if(ThreadPool.QueueUserWorkItem(delegate(object unused){Prepare(size,ticket);}))return;
                }catch(NotSupportedException){}
                work53.Finish();failed=true;
            }
        }
        void Prepare(Size size,int ticket){
            Renderer r=null;
            try{
                if(!work53.Current(ticket))return;
                try{
                    bool tiled=TiledSaver52(size,Renderer.EfficientGraphics,Renderer.UseBc7);
                    r=new Renderer(IntPtr.Zero,4,4,true,()=>!work53.Current(ticket),tiled,NativeSaver52(size));
                }catch(Exception e){Trace.WriteLine("Saver device: "+e.Message);}
                lock(gate){
                    if(!disposed && work53.Current(ticket)){
                        ready=r;failed=r==null;preparedSize=size;r=null;
                    }
                }
            }finally{
                try{if(r!=null)r.Dispose();}
                finally{
                    lock(gate){
                        work53.Finish();
                        // Wake even after a cancellation. A new request may
                        // have been waiting for the worker slot to be freed.
                        if(!disposed && lease!=null)lease.Prepared68();
                    }
                }
            }
        }
        void ReleaseGraphics(bool close){
            Renderer discard;
            lock(gate){
                if(close)disposed=true;
                work53.Cancel();discard=ready;ready=null;requested=failed=false;
            }
            if(discard!=null)discard.Dispose();
            if(gpu!=null){gpu.Dispose();gpu=null;}
            idle53.Freeze();
            if(!close){main.playing=false;main.Invalidate();}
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
            if(!power.Hidden)sessionCheck=0;
            else if(sessionCheck==0)sessionCheck=now+30;
            else if(now>=sessionCheck){sessionCheck=now+30;power.RecheckSession27();}
            retry40.Visibility44(now,power.Hidden);
            if(idle53.ReleaseDue(now,power.Hidden))ReleaseGraphics(false);
            if(power.Hidden){
                // Input and power notifications interrupt this wait. No frame
                // timer is armed while invisible. Retain the saver lease.
                clock.Rest(idle53.Delay(clock.Now,power.SaverSignalsReady26));return;
            }
            if(gpu==null){
                if(!requested && retry40.Allowed(now) && !lease.DrawingPresent())Request(main.ClientSize);
                bool still;
                lock(gate){gpu=ready;ready=null;still=failed;failed=false;}
                if(still && gpu==null){requested=false;retry40.Failed(now);}
                if(gpu==null){
                    // Keep the cursor/power survey deadline. Input messages,
                    // desktop handoff and worker completion can all wake us.
                    double wait=Math.Max(0,Math.Min(.5,poll-clock.Now));
                    if(wait>0 && !lease.Wait68((uint)Math.Ceiling(wait*1000)))
                        clock.Rest(Math.Min(wait,requested?.05:.5));
                    return;
                }
                if(quit || disposed)return;
                // Never expand a native-only layout synchronously in Attach.
                if(preparedSize!=main.ClientSize){ReleaseGraphics(false);return;}
                try{
                    gpu.AttachWindow(main.Handle,main.ClientSize.Width,main.ClientSize.Height);
                    now=next=clock.Now;
                    if(quit || disposed || power.Hidden)return;
                }catch(Exception){Fallback();return;}
            }
            if(now<next){
                if(gpu.Occluded)clock.Rest(Math.Min(.25,next-now));
                else clock.Wait(Math.Min(.1,next-now));
                return;
            }
            try{
                if(gpu.Occluded && !gpu.ProbeVisibility()){retry40.Break();idle53.Freeze();next=clock.Now+.25;return;}
                if(quit || power.Hidden)return;
                double t=idle53.Sample(now);
                gpu.Monitor36();
                long submitted40=gpu.Presented38;
                gpu.Draw(t%Renderer.MeadowPeriod,t%Renderer.SkyPeriod,false);
                main.playing=!gpu.Occluded;
                if(gpu.Presented38!=submitted40)retry40.Presented(clock.Now);else retry40.Break();
                double period=SaverRetry40.Period(power.Limit,gpu.Pressure36);
                next+=period;
                double wake=clock.Now;
                if(gpu.Occluded){idle53.Freeze();next=wake+.25;}
                else if(next<wake)next=wake+period;
            }catch(Exception){Fallback();}
        }
        void Fallback(){
            ReleaseGraphics(false);retry40.Failed(clock.Now);
        }
        public void Dispose(){
            ReleaseGraphics(true);
            if(power!=null)power.Dispose();
            if(main!=null)main.Dispose();
            foreach(var mask in masks)mask.Dispose();
            poster.Dispose();clock.Dispose();app.Dispose();
        }
    }
}
