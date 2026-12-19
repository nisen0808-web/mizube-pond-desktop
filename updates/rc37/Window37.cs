// Compiled only by Window37.cmd, never linked into Mizube.exe or Mizube.scr.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

public sealed unsafe partial class Renderer {
    static void Require37(bool ok,string message){
        if(!ok)throw new Exception(message);
    }
    static void Traces37(){
        FlushGuard35 g=new FlushGuard35();
        int calls=0;
        for(int frame=0;frame<72000;frame++){
            double now=frame/120.0;
            if(g.Cooling(now))continue;
            calls++;g.Record(now,0,1/120.0,false);
        }
        Require37(calls>=300 && calls<=305,"Unexpected retry cadence");
        Require37(g.Record(606,.008,1/120.0,true) && !g.Cooling(606),"Cooldown stuck");
        g.Record(607,.06,1/120.0,true);g.Record(608,.06,1/120.0,true);
        Require37(!g.Cooling(608.1),"Single spike triggered a cooldown");
        g.Record(609,.06,1/120.0,true);
        Require37(g.Cooling(609.1) && !g.Cooling(609.26),"Three slow waits");
        g.Record(610,.08,.04,true);
        Require37(!g.Cooling(610),"Long interval must allow normal waits");
        var m=new Budget36();
        long unit=1024L*1024;
        m.Observe(30,true,100*unit,30*unit);
        m.Observe(60,true,300*unit,86*unit);
        m.Observe(90,true,300*unit,86*unit);
        Require37(!m.Raised(90),"Short-lived memory pressure");
        m.Observe(120,true,300*unit,86*unit);
        Require37(m.Raised(120) && !m.Raised(195),"Missing or unbounded pressure");
        m.Observe(150,true,300*unit,85*unit);
        Require37(!m.Raised(150),"Pressure did not clear");
        for(int i=180;i<=240;i+=30)m.Observe(i,true,356*unit,30*unit);
        Require37(m.Raised(240),"Second pressure interval");
        m.Observe(270,false,0,0);
        Require37(!m.Raised(270),"Bad counter retained");
        m.Observe(300,true,long.MaxValue,1);
        m.Observe(330,true,0,0);m.Observe(360,true,500*unit,0);m.Observe(390,true,500*unit,0);
        m.Observe(480,true,500*unit,0);
        Require37(!m.Raised(480),"Stale samples accepted");
        Console.WriteLine("PASS RC37 simulated continuous flush failure 600s 120Hz 72000 frames, attempts={0}; spike/reset and memory traces",calls);
    }
    void Faults37(IntPtr hwnd){
        var real=submit;
        try{
            int calls=0;
            submit=delegate{return 0;};
            ResetTiming35();
            InjectFlush35=delegate{calls++;return -1;};
            long skipped=Skipped35;
            present(swap,1,0);present(swap,1,0);
            Require37(calls==1 && Skipped35==skipped+1 && !CompositorSynced && Cooling35,"Failed wait did not back off");
            ResetTiming35();calls=0;
            InjectFlush35=delegate{calls++;return 0;};
            using(var prior=new Renderer(IntPtr.Zero,160,90,false,null,false)){
                prior.SyncInterval=4;prior.PlanWait(-1,120);
                InheritPlan35(prior);
                Require37(SyncInterval==4 && lastWaitTick!=0 && lastWaitTick==prior.lastWaitTick && expected35==prior.expected35,"Lost device handoff plan");
            }
            present(swap,1,0);
            Require37(calls==1 && lastWaitTick==0 && CompositorSynced,"Expired deadline over-waited");
            submit=delegate{return StatusOccluded;};
            present(swap,1,0);
            Require37(Occluded && calls==1,"Occluded frame waited");
            submit=delegate{return unchecked((int)0x887A0005);};
            bool thrown=false;
            try{Draw(1,1,true);}
            catch(InvalidOperationException e){thrown=e.Message.Contains("887A0005");}
            Require37(thrown && calls==1,"Lost-device result did not propagate");
            submit=delegate{return 0;};
            present(swap,0,0);
            Require37(calls==1,"Unsynced draw waited");
            SetOutput("MIZUBE-NO-SUCH-OUTPUT-37");
            SyncInterval=2;PlanWait(.02,120);
            present(swap,1,0);
            var old=outputClock;
            Require37(old!=null && !OutputSynced && calls==1 && lastWaitTick==0,"Secondary fell through to primary");
            PlanWait(.02,120);
            DetachWindow();
            Require37(SelectedOutput==null && outputClock==null && lastWaitTick==0 && !Cooling35,"Stale output");
            Require37(SpinWait.SpinUntil(delegate{return old.Finished37;},5000),"Timing worker leaked");
            AttachWindow(hwnd,640,180);
            real=submit;
            Console.WriteLine("PASS RC37 injected failure, skipped retry, handoff, occlusion, lost-device propagation, missing secondary, worker exit and reattach");
        }finally{
            InjectFlush35=null;
            if(swap!=Nil)submit=real;
            SyncInterval=1;
        }
    }
    void Smoke37(Panel panel){
        Require37(Software,"Expected WARP");
        var texture=textures["fuji"];
        for(int i=0;i<8;i++){
            int w=i%2==0?608:640;
            Resize(w,180);
            PlanWait(1/60.0,60);
            Draw(i*.125,i*.125,true);
            Application.DoEvents();
            DetachWindow();
            AttachWindow(panel.Handle,w,180);
            Require37(DeviceHealthy && textures["fuji"]==texture && watch36==null,"Window reconnect");
        }
        PlanWait(1/60.0,60);Draw(1,1,true);
        Console.WriteLine("PASS RC37 real WARP HWND 9 frames, 8 reattachments, DwmFlush attempts={0}, failures={1}, skips={2}, occluded={3}",Attempts35,Failures35,Skipped35,Occluded);
        Faults37(panel.Handle);
        Draw(2,2,false);
        Require37(DeviceHealthy && textures["fuji"]==texture,"Post-fault rendering");
        Console.WriteLine("PASS RC37 post-fault native swap submission on same device");
    }
    void Long37(Form form,int hours){
        Require37(!Software && width==7680 && height==2160,"Requires hardware and native surface");
        var clock=Stopwatch.StartNew();
        double next=0,report=0,maxSubmit=0,maxWait=0;
        long frames=0,occluded=0;
        string name="Window37-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv";
        using(var output=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read)))
        using(var process=Process.GetCurrentProcess()){
            output.AutoFlush=true;
            output.WriteLine("seconds,frames,occludedProbes,flushCalls,flushFailures,flushSkips,maxSubmitMs,maxWaitMs,privateBytes,handles,pressure,deviceHealthy");
            while(clock.Elapsed.TotalSeconds<3600*hours){
                Application.DoEvents();
                if(form.IsDisposed || !form.Visible){Console.WriteLine("Stopped early");break;}
                double now=clock.Elapsed.TotalSeconds;
                if(now>=report){
                    process.Refresh();
                    output.WriteLine(String.Format(CultureInfo.InvariantCulture,"{0:F3},{1},{2},{3},{4},{5},{6:F3},{7:F3},{8},{9},{10},{11}",now,frames,occluded,Attempts35,Failures35,Skipped35,1000*maxSubmit,1000*maxWait,process.PrivateMemorySize64,process.HandleCount,Pressure36,DeviceHealthy));
                    maxSubmit=maxWait=0;report=now+30;
                }
                if(now<next){Thread.Sleep(1);continue;}
                if(!ProbeVisibility()){occluded++;next=now+.25;continue;}
                double period=Cooling35?1/60.0:1/120.0;
                next+=period;if(next<now)next=now+period;
                SyncInterval=1;
                PlanWait(next-now,120);
                Draw(now%MeadowPeriod,now,true);
                frames++;
                maxSubmit=Math.Max(maxSubmit,PresentSeconds35);maxWait=Math.Max(maxWait,CompositorWait);
            }
            Console.WriteLine("RC37 hardware test elapsed={0:F1}s frames={1} CSV={2}",clock.Elapsed.TotalSeconds,frames,name);
            Require37(clock.Elapsed.TotalSeconds>=3600*hours && DeviceHealthy && frames>0,"Incomplete hardware run");
        }
    }
    [STAThread] public static int Main(string[] args){
        if(args.Length!=1 || (args[0]!="smoke" && args[0]!="8" && args[0]!="24"))return 2;
        try{
            bool smoke=args[0]=="smoke";
            ForceSoftware=smoke;
            Traces37();
            using(var f=new Form())
            using(var panel=new Panel()){
                f.StartPosition=FormStartPosition.Manual;
                f.FormBorderStyle=FormBorderStyle.None;
                f.ShowInTaskbar=!smoke;
                f.Location=smoke?new Point(10,10):Screen.PrimaryScreen.Bounds.Location;
                f.ClientSize=smoke?new Size(640,180):new Size(7680,2160);
                f.KeyPreview=true;
                f.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)f.Close();};
                panel.Dock=DockStyle.Fill;f.Controls.Add(panel);
                f.Show();Application.DoEvents();
                if(!smoke)Require37(Screen.PrimaryScreen.Bounds.Size==f.ClientSize && panel.ClientSize==new Size(7680,2160),"Primary screen must be 7680x2160");
                using(var r=new Renderer(panel.Handle,panel.Width,panel.Height,!smoke,null,!smoke)){
                    if(smoke)r.Smoke37(panel);else r.Long37(f,int.Parse(args[0]));
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
