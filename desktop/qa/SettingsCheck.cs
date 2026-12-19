using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Exercise real shortcuts in an isolated directory. No real registry calls.
// The test assembly's own Main is the only entry point.
internal static class SettingsCheck {
    static void Check(bool value,string name){
        if(!value)throw new Exception("FAIL "+name);
        Console.WriteLine("PASS "+name);
    }
    static void Block(Action action,string name){
        try{action();}catch(IOException){Console.WriteLine("PASS "+name);return;}
        throw new Exception("FAIL "+name);
    }
    // Use a unique namespace with no access to user desktop events.
    static int Pending65(string key){
        if(!key.StartsWith(@"Local\Mizube.QA65.",StringComparison.Ordinal))return 3;
        using(var self=Process.GetCurrentProcess())
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,key+".stop"))
        using(var marker=new EventWaitHandle(false,EventResetMode.ManualReset,key+".ready."+AutoLaunch.Release+"."+self.Id))
        using(var started=EventWaitHandle.OpenExisting(key+".test")){
            started.Set();
            return stop.WaitOne(15000)?0:4;
        }
    }
    sealed class CloseWindow67 : Form {
        protected override bool ShowWithoutActivation {get{return true;}}
        internal void Escape(){ProcessDialogKey(Keys.Escape);}
    }
    // Exercise a modeless WinForms window, never the user's settings or desktop.
    static void CheckClose67(int route){
        using(var form=new CloseWindow67{ShowInTaskbar=false,Opacity=0,StartPosition=FormStartPosition.Manual,
                Left=-30000,Top=-30000}){
            var close=new Button{Text="关闭",CausesValidation=false};
            form.Controls.Add(close);
            bool changing=true;
            int closed=0;
            form.FormClosed+=delegate{closed++;};
            SettingsApp.BindClose67(form,close,()=>changing);
            form.Show();
            close.Enabled=false;
            close.PerformClick();form.Escape();form.Close();
            Check(!form.IsDisposed && form.Visible && closed==0,"settings protected during update");
            changing=false;close.Enabled=true;
            if(route==0)close.PerformClick();
            else if(route==1)form.Escape();
            else form.Close();
            Check(form.IsDisposed && closed==1,"RC67 settings close once by "+new[]{"button","Esc","window"}[route]);
        }
    }
    static void CheckTimeout65(){
        string key=@"Local\Mizube.QA65."+Guid.NewGuid().ToString("N");
        using(var self=Process.GetCurrentProcess())
        using(var started=new EventWaitHandle(false,EventResetMode.ManualReset,key+".test"))
        using(var child=Process.Start(new ProcessStartInfo(self.MainModule.FileName,"--pending65 "+key){
            UseShellExecute=false,CreateNoWindow=true})){
            Check(started.WaitOne(6000),"RC65 pending isolated child established");
            try{
                Check(!SettingsApp.CancelStart65(key,self) && !child.WaitForExit(150),
                    "RC65 mismatched PID cannot stop another instance");
                Check(SettingsApp.CancelStart65(key,child) && child.HasExited && child.ExitCode==0,
                    "RC65 timed-out child stopped normally before rollback");
                Check(SettingsApp.CancelStart65(key,child),"RC65 exited child handled");
            }finally{
                if(!child.HasExited)using(var stop=EventWaitHandle.OpenExisting(key+".stop"))stop.Set();
            }
        }
    }
    static void Preflight66(VersionSettings sync,Func<int> count,Action edit,Action reset){
        string key=@"Local\Mizube.QA66."+Guid.NewGuid().ToString("N");
        string saved=Convert.ToBase64String(File.ReadAllBytes(sync.Login.Shortcut));
        int before=count(),switches=0,probes=0;
        Func<Task<string>> launch=delegate{switches++;return Task.FromResult("unexpected");};
        using(var gate=new EventWaitHandle(false,EventResetMode.ManualReset,key+".stop")){
            using(var self=Process.GetCurrentProcess()){
                SettingsApp.Preflight66(key,()=>SettingsApp.Probe66(self.MainModule.FileName));
                Check(!gate.WaitOne(0),"RC66 isolated child probe preserves existing gate");
            }
            Block(()=>sync.Prepare63()(launch).GetAwaiter().GetResult(),"RC66 missing preflight");
            foreach(int code in new[]{3,5,1,-1}){
                var attempt=sync.Prepare63(delegate{
                    SettingsApp.Preflight66(key,()=>code);
                    return Task.FromResult(true);
                });
                Block(()=>attempt(launch).GetAwaiter().GetResult(),"RC66 probe stopped switch code "+code);
            }
            using(var saver=new EventWaitHandle(false,EventResetMode.ManualReset,key+".saver"))
                Block(()=>SettingsApp.Preflight66(key,()=>{probes++;return 0;}),"RC66 saver prevents probe");
            Check(probes==0,"RC66 no child started under saver");
            EventWaitHandle entered=null;
            try{
                Block(()=>SettingsApp.Preflight66(key,delegate{
                    entered=new EventWaitHandle(false,EventResetMode.ManualReset,key+".saver");
                    return 0;
                }),"RC66 saver entered during probe");
            }finally{if(entered!=null)entered.Dispose();}
            var changed=sync.Prepare63(delegate{edit();return Task.FromResult(true);});
            Block(()=>changed(launch).GetAwaiter().GetResult(),"RC66 concurrent change during probe");
            reset();
            Check(!gate.WaitOne(0) && count()==before && switches==0 &&
                Convert.ToBase64String(File.ReadAllBytes(sync.Login.Shortcut))==saved,
                "RC66 preflight failures preserve original link and saver without stopping desktop");
        }
    }
    // All programs, real .lnk files and state files here are isolated
    // copies. Counter values, current user and registry selection are fake.
    static void RestartChecks67(string root,string baseDir){
        string oldDir=Path.Combine(root,"prev"),next=Path.Combine(root,"next");
        foreach(string dir in new[]{oldDir,next}){
            Directory.CreateDirectory(dir);
            foreach(string file in new[]{"Mizube.exe","Mizube.scr"})
                File.Copy(Path.Combine(baseDir,"MizubeSettings.exe"),Path.Combine(dir,file));
        }
        string prior=Path.Combine(oldDir,"Mizube.scr");
        var old=new AutoLaunch(oldDir,oldDir,Path.Combine(oldDir,"Mizube.exe"));
        var login=new AutoLaunch(oldDir,oldDir,Path.Combine(next,"Mizube.exe"));
        int writes=0;
        var state=new VersionSettings.Selection{Path=prior,Active="1",Seconds="900",Secure="1"};
        Func<VersionSettings.Selection> read=()=>new VersionSettings.Selection{Path=state.Path,Active=state.Active,
            Seconds=state.Seconds,Secure=state.Secure,Managed=state.Managed};
        Action<string> write=delegate(string path){state.Path=path;writes++;};
        var settings=new VersionSettings(next,login,read,write);
        old.Set(true);
        var queue=settings.PrepareRestart67(10,"a");
        state.Seconds="240";Block(queue,"RC67 edit before scheduling");state.Seconds="900";
        Check(old.UpToDate() && !File.Exists(settings.Pending67) && writes==0,"RC67 no partial schedule");
        var changed=settings.PrepareRestart67(10,"a");
        old.Set(false);Block(changed,"RC67 removed login stays removed");
        Check(!File.Exists(login.Shortcut) && !File.Exists(settings.Pending67) && writes==0,
            "RC67 failed staging rolls request back");
        old.Set(true);
        Action stage=delegate{settings.PrepareRestart67(10,"a")();};
        stage();
        Check(settings.Waiting67(10,"a") && login.UpToDate() && state.Path==prior && writes==0 &&
            Directory.GetFiles(oldDir,"*.lnk").Length==1,"RC67 commit only existing .lnk, original saver unchanged");
        Check(!settings.Resume67(10,"a") && writes==0 && settings.Waiting67(10,"a"),
            "RC67 same boot never activates either new target");
        Check(settings.Resume67(11,"b") && writes==0 && settings.Waiting67(10,"a"),
            "RC67 wrong user cannot migrate");
        Check(settings.Resume67(11,"a") && writes==1 && settings.Current() && !File.Exists(settings.Pending67) &&
            state.Seconds=="900" && state.Secure=="1" && state.Active=="1",
            "RC67 new boot migrates saver once, retains options");
        Check(settings.Resume67(11,"a") && writes==1,"RC67 no further login writes");
        state.Path=prior;
        foreach(string change in new[]{"active","path","managed","secure","timeout","shortcut","old hash","new hash","pair"}){
            stage();
            if(change=="active")state.Active="0";
            if(change=="path")state.Path="other.scr";
            if(change=="managed")state.Managed=true;
            if(change=="secure")state.Secure="0";
            if(change=="timeout")state.Seconds="60";
            if(change=="shortcut")old.Set(true);
            if(change=="old hash")File.AppendAllText(prior,"change");
            if(change=="new hash"){
                File.AppendAllText(settings.Exe,"change");File.AppendAllText(settings.Saver,"change");
            }
            if(change=="pair")File.AppendAllText(settings.Saver,"different");
            var edited=read();
            if(change=="pair")Block(()=>settings.Resume67(11,"a"),"RC67 different program and saver");
            else if(!settings.Resume67(11,"a"))throw new Exception("desktop suppressed after reboot");
            Check(edited.Matches(read()) && writes==1 && !File.Exists(settings.Pending67),
                "RC67 no pending reapply after "+change);
            state.Path=prior;state.Managed=false;state.Active="1";state.Secure="1";state.Seconds="900";
            foreach(string f in new[]{prior,settings.Exe,settings.Saver})
                File.Copy(Path.Combine(baseDir,"MizubeSettings.exe"),f,true);
        }
        stage();
        var conflict=new VersionSettings(next,login,read,delegate(string p){state.Path="user.scr";});
        Block(()=>conflict.Resume67(11,"a"),"RC67 concurrent saver change");
        Check(state.Path=="user.scr" && !File.Exists(settings.Pending67),"RC67 user choice wins");
        state.Path=prior;stage();
        var failure=new VersionSettings(next,login,read,delegate(string p){state.Path=p;if(p!=prior)throw new IOException("interrupted");});
        Block(()=>failure.Resume67(11,"a"),"RC67 interrupted saver update");
        Check(state.Path==prior && !File.Exists(settings.Pending67),"RC67 rollback restores only our write");
        stage();settings.Prepare()();
        Check(settings.Resume67(10,"a") && settings.Current() && !File.Exists(settings.Pending67),
            "RC67 deliberate immediate update overrides pending");
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1 && args[0]=="--check-attachment66")return 0;
        if(args.Length==2 && args[0]=="--pending65")return Pending65(args[1]);
        string root=Path.Combine(Path.GetTempPath(),"Mizube QA "+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(root);
            for(int route=0;route<3;route++)CheckClose67(route);
            CheckTimeout65();
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            var old=new AutoLaunch(root,root,Path.Combine(root,"Mizube.exe"));
            var login=new AutoLaunch(root,root,Path.Combine(dir,"Mizube.exe"));
            string original=Path.Combine(root,"Mizube.scr");
            File.Copy(Path.Combine(dir,"MizubeSettings.exe"),original);
            File.Copy(original,Path.Combine(root,"Mizube.exe"));
            int writes=0;
            var state=new VersionSettings.Selection{Path=original,Active="1",Seconds="600",Secure="1"};
            Func<VersionSettings.Selection> get=()=>new VersionSettings.Selection{Path=state.Path,
                Active=state.Active,Seconds=state.Seconds,Secure=state.Secure,Managed=state.Managed};
            Action<string> put=delegate(string path){state.Path=path;writes++;};
            var sync=new VersionSettings(dir,login,get,put);
            Check(VersionSettings.CanUpgrade("3.1.0-rc.7") && !VersionSettings.CanUpgrade("3.1.0-rc.99") &&
                !VersionSettings.CanUpgrade("3.1.0") && !VersionSettings.CanUpgrade("invalid"),"numeric downgrade fence");
            Block(()=>sync.Prepare(),"missing startup left alone");
            old.Set(true);
            Check(login.Read()==AutoLaunch.State.Moved,"real .lnk in isolated folder");
            Preflight66(sync,()=>writes,()=>state.Seconds="240",()=>state.Seconds="600");
            Func<Task> okProbe=()=>Task.FromResult(true);
            state.Active="0";Block(()=>sync.Prepare(),"disabled saver");state.Active="1";
            state.Managed=true;Block(()=>sync.Prepare(),"managed saver");state.Managed=false;
            state.Path="other.scr";Block(()=>sync.Prepare(),"foreign saver");state.Path=original;
            var change=sync.Prepare();
            state.Seconds="300";Block(change,"changed timeout");state.Seconds="600";
            change=sync.Prepare();state.Secure="0";Block(change,"changed wake option");state.Secure="1";
            Check(writes==0 && old.UpToDate(),"preflight never writes");
            change=sync.Prepare();old.Set(false);
            Block(change,"removed link during update");
            Check(writes==2 && state.Path==original && !File.Exists(login.Shortcut),"path rolled back, opt-out retained");
            old.Set(true);
            var conflict=new VersionSettings(dir,login,get,delegate(string p){state.Path="user.scr";});
            Block(conflict.Prepare(),"concurrent saver selection");
            Check(state.Path=="user.scr" && old.UpToDate(),"other selection preserved");
            state.Path=original;
            var denied=new VersionSettings(dir,login,get,delegate(string p){throw new IOException("denied");});
            Block(denied.Prepare(),"denied saver write");
            Check(old.UpToDate() && state.Path==original,"denied write keeps old settings");
            var split=new VersionSettings(root,login,get,put);
            Block(()=>split.Prepare(),"RC63 split destination directories rejected");
            Func<string> linkBytes=()=>Convert.ToBase64String(File.ReadAllBytes(login.Shortcut));
            string backup=linkBytes();
            foreach(string fault in new[]{"stop timeout","launch failure","no ready event"}){
                var attempt=sync.Prepare63(okProbe);
                Block(()=>attempt(delegate{
                    if(!sync.Current())throw new InvalidOperationException("Not staged");
                    if(fault=="launch failure")throw new IOException(fault);
                    var result=new TaskCompletionSource<string>();
                    result.SetException(new IOException(fault));
                    return result.Task;
                }).GetAwaiter().GetResult(),"RC63 simulated "+fault);
                Check(linkBytes()==backup && old.UpToDate() && state.Path==original &&
                    state.Seconds=="600" && state.Secure=="1","RC63 exact rollback "+fault);
            }
            var changedOptions=sync.Prepare63(okProbe);
            Block(()=>changedOptions(delegate{
                state.Seconds="900";state.Secure="0";return Task.FromResult("ready");
            }).GetAwaiter().GetResult(),"RC63 final option check failed");
            Check(linkBytes()==backup && state.Path==original && state.Seconds=="900" &&
                state.Secure=="0","RC63 restored both paths while keeping edited options");
            state.Seconds="600";state.Secure="1";
            var editedSaver=sync.Prepare63(okProbe);
            Block(()=>editedSaver(delegate{
                state.Path="user.scr";return Task.FromResult("ready");
            }).GetAwaiter().GetResult(),"RC63 user selected a different saver");
            Check(linkBytes()==backup && state.Path=="user.scr","RC63 user saver preserved, shortcut restored");
            state.Path=original;
            var removedLink=sync.Prepare63(okProbe);
            Block(()=>removedLink(delegate{
                File.Delete(login.Shortcut);return Task.FromResult("ready");
            }).GetAwaiter().GetResult(),"RC63 user removed shortcut during switch");
            Check(!File.Exists(login.Shortcut) && state.Path==original,"RC63 opt-out preserved, saver restored");
            old.Set(true);
            sync.Prepare()();
            Check(sync.Current() && state.Seconds=="600" && state.Active=="1" && state.Secure=="1",
                "both targets updated, timeout and wake preserved");
            int count=writes;sync.Prepare()();
            Check(writes==count && sync.Current(),"idempotent repeat");
            string current=linkBytes();
            var noChange=sync.Prepare63(okProbe);
            Block(()=>noChange(delegate{throw new IOException("switch failed");}).GetAwaiter().GetResult(),
                "RC63 pre-existing current pair");
            Check(count==writes && current==linkBytes() && sync.Current(),"RC63 no undo of unchanged pair");
            old.Set(true);state.Path=original;
            int passed=0;
            var last=sync.Prepare63(delegate{
                Check(old.UpToDate() && state.Path==original,"RC66 probe precedes configuration writes");
                passed++;return Task.FromResult(true);
            });
            Check(last(()=>Task.FromResult("ready")).GetAwaiter().GetResult()=="ready" && sync.Current(),
                "RC63 successful switch simulation commits both destinations");
            Check(passed==1,"RC66 probe exactly once on a successful switch");
            sync.Prepare63(delegate{throw new Exception("unexpected config-only probe");})(null).GetAwaiter().GetResult();
            Check(sync.Current(),"RC66 config-only mode skips desktop inspection");
            RestartChecks67(root,dir);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
