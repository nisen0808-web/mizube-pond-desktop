using System;
using System.IO;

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
    [STAThread] static int Main(){
        string root=Path.Combine(Path.GetTempPath(),"Mizube QA "+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(root);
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
            sync.Prepare()();
            Check(sync.Current() && state.Seconds=="600" && state.Active=="1" && state.Secure=="1",
                "both targets updated, timeout and wake preserved");
            int count=writes;sync.Prepare()();
            Check(writes==count && sync.Current(),"idempotent repeat");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
