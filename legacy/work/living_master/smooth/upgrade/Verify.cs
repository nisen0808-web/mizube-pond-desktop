using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

internal static class Verify {
    static string root,stub,oldPrefix,newPrefix,me;
    static readonly List<KeyValuePair<Process,string>> owned=new List<KeyValuePair<Process,string>>();
    static void Assert(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);}
    static string Setup(string copy,string sub,bool foreign) {
        string dir=Directory.CreateDirectory(Path.Combine(root,copy,sub)).FullName;
        string exe=Path.Combine(dir,"MizubeDesktop.exe");
        File.Copy(stub,exe,true);
        if(foreign)using(var f=new FileStream(exe,FileMode.Append))f.WriteByte(233);
        return exe;
    }
    static Process Play(string exe,string prefix,bool slow) {
        string channel=SceneUpgrade.Channel(Path.GetDirectoryName(exe),prefix);
        var p=Process.Start(new ProcessStartInfo(exe,prefix+(slow?" stubborn":"")) {UseShellExecute=false,CreateNoWindow=true});
        owned.Add(new KeyValuePair<Process,string>(p,channel));
        for(int n=0;n<200&&!SceneUpgrade.Ready(channel);n++) {
            if(p.HasExited)throw new Exception("fixture exited before ready");
            Thread.Sleep(12);
        }
        if(!SceneUpgrade.Ready(channel))throw new Exception("fixture startup timeout");
        return p;
    }
    static void Retire(string exe,string prefix) {
        string ch=SceneUpgrade.Channel(Path.GetDirectoryName(exe),prefix);
        try {using(var ev=EventWaitHandle.OpenExisting(ch+"-fixture-cleanup"))ev.Set();}
        catch(WaitHandleCannotBeOpenedException){}
    }
    static bool Stopped(Process p,string exe) {
        return p.WaitForExit(1500)&&File.Exists(Path.Combine(Path.GetDirectoryName(exe),"graceful.txt"));
    }
    static int Main(string[] args) {
        root=Directory.CreateDirectory(Path.Combine(args[0],"case-"+Guid.NewGuid().ToString("N"))).FullName;
        stub=args[1]; oldPrefix=@"Local\Mizube-Test-"+Guid.NewGuid().ToString("N")+"-old-";
        newPrefix=oldPrefix+"new-";
        try {
            me=Setup("current",SceneUpgrade.NewFolder,false);
            var target=new SceneUpgrade(me,SceneUpgrade.Digest(stub),oldPrefix,newPrefix);
            int count=0;
            Assert(target.Switch("apply",delegate {count++;return 0;},delegate {return false;},1200)==0&&count==1,
                   "fresh-install invokes activation once");
            string oldA=Setup("current","host",false),oldB=Setup("unrelated-folder-name","host",false);
            string otherNew=Setup("other-smooth-copy",SceneUpgrade.NewFolder,false);
            string outsider=Setup("foreign-hash","host",true),wrongLayout=Setup("other-program","bin",false);
            Process a=Play(oldA,oldPrefix,false),b=Play(oldB,oldPrefix,false),c=Play(otherNew,newPrefix,false);
            Process ignored=Play(outsider,oldPrefix,false),other=Play(wrongLayout,oldPrefix,false);
            Assert(target.Switch("apply",delegate{return 7;},delegate{return false;},1000)==7&&!a.HasExited&&!b.HasExited&&!c.HasExited,
                   "failed replacement readiness leaves every old renderer running");
            Process current=null;
            int rc=target.Switch("apply",delegate {
                if(a.HasExited||b.HasExited||c.HasExited)throw new Exception("old stopped before readiness");
                current=Play(me,newPrefix,false);return 0;
            },delegate {return false;},2000);
            Assert(rc==0&&Stopped(a,oldA)&&Stopped(b,oldB)&&Stopped(c,otherNew)&&!current.HasExited,
                   "ready replacement precedes graceful retirement of in-place, moved and prior smooth copies");
            Assert(!ignored.HasExited&&!other.HasExited,"untrusted same-name binary and unknown layout stay running");
            Assert(target.Switch("apply",delegate{return 0;},delegate{return false;},1200)==0&&!current.HasExited,
                   "repeat Apply preserves the already-playing instance");
            Process resetA=Play(oldA,oldPrefix,false),resetB=Play(oldB,oldPrefix,false);
            rc=target.Switch("restore",delegate {Retire(me,newPrefix);return current.WaitForExit(1500)?0:2;},delegate{return false;},1500);
            Assert(rc==0&&Stopped(resetA,oldA)&&!resetB.HasExited,"Restore relinquishes this package only");
            Retire(oldB,oldPrefix);resetB.WaitForExit(1500);
            string blocked=Setup("unresponsive-old","host",false);
            Process hung=Play(blocked,oldPrefix,true),replacement=null;
            bool threw=false,rolledBack=false;
            try {
                target.Switch("apply",delegate{replacement=Play(me,newPrefix,false);return 0;},delegate {
                    rolledBack=true;Retire(me,newPrefix);return replacement.WaitForExit(1500);
                },260);
            } catch(IOException) {threw=true;}
            Assert(threw&&rolledBack&&replacement.HasExited&&!hung.HasExited,"no forced kill; newly launched renderer rolls back on stop timeout");
            return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally {
            foreach(var entry in owned) {
                try{using(var ev=EventWaitHandle.OpenExisting(entry.Value+"-fixture-cleanup"))ev.Set();}
                catch(WaitHandleCannotBeOpenedException){}
            }
            foreach(var entry in owned){entry.Key.WaitForExit(1500);entry.Key.Dispose();}
        }
    }
}
