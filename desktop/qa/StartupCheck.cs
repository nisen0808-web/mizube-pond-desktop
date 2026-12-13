// Verify the actual shipping assembly with real Windows .lnk files in a private
// fixture folder. No access to the user's Startup folder is needed.
using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
class StartupCheck {
    const BindingFlags any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static Type type=typeof(Host).Assembly.GetType("AutoLaunch",true);
    static readonly string title="Mizube Desktop.lnk";
    static object Call(object o,string member,params object[] args){
        return o.GetType().GetMethod(member,any).Invoke(o,args);
    }
    static string Read(object o){return Call(o,"Read").ToString();}
    static object Fixture(string root,string exe){
        return Activator.CreateInstance(type,any,null,new object[]{Path.Combine(root,"启动 项"),Path.Combine(root,"偏好"),exe},null);
    }
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    static void Run(string root) {
        string exe=Path.Combine(root,"水边的电车 3.1","Mizube.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe));
        File.Copy(typeof(StartupCheck).Assembly.Location,exe);
        object unit=Fixture(root,exe);
        string lnk=Path.Combine(root,"启动 项",title);
        var app=typeof(Host).Assembly;
        var manifest=new System.Xml.XmlDocument();
        manifest.Load("app.manifest");
        var identity=(System.Xml.XmlElement)manifest.GetElementsByTagName("assemblyIdentity")[0];
        Check(app.GetName().Version.ToString()==identity.GetAttribute("version"),"release version matches manifest");
        Check(Read(unit)=="Missing","fresh profile");
        Check((bool)Call(unit,"ConfigureDefault")&&Read(unit)=="Current"&&File.Exists(lnk),"first successful setup, Unicode and spaces");
        DateTime stamp=File.GetLastWriteTimeUtc(lnk);
        Check(!(bool)Call(unit,"ConfigureDefault")&&stamp==File.GetLastWriteTimeUtc(lnk),"repeat without rewriting");
        string moved=Path.Combine(root,"另一目录","Mizube.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(moved));File.Copy(exe,moved);
        object upgrade=Fixture(root,moved);
        Check(Read(upgrade)=="Moved","moved program detected");
        Check((bool)Call(upgrade,"ConfigureDefault")&&Read(upgrade)=="Current"&&Directory.GetFiles(Path.GetDirectoryName(lnk)).Length==1,"path update, single shortcut");
        Call(upgrade,"Set",false);
        Check(!File.Exists(lnk)&&!(bool)Call(Fixture(root,moved),"ConfigureDefault"),"off stays off after next launch");
        Call(upgrade,"Set",true);
        Check(Read(upgrade)=="Current","manual opt in");
        File.Delete(lnk);
        Check(!(bool)Call(upgrade,"ConfigureDefault")&&!File.Exists(lnk),"external removal respected");
        File.WriteAllText(lnk,"unchanged");
        foreach(bool want in new[]{true,false}){
            bool rejected=false;
            try{Call(upgrade,"Set",want);}catch(TargetInvocationException){rejected=true;}
            Check(rejected&&File.ReadAllText(lnk)=="unchanged","unknown link preserved, request "+want);
        }
        string raw=Path.Combine(root,"ordinary-file");
        File.WriteAllText(raw,"preserved");
        object blocked=Activator.CreateInstance(type,any,null,new object[]{raw,root,exe},null);
        bool fail=false;
        try{Call(blocked,"Set",true);}catch(TargetInvocationException){fail=true;}
        Check(fail&&File.ReadAllText(raw)=="preserved","unavailable startup folder leaves data alone");
        string key=@"Local\Mizube.FourTrains."+WindowsIdentity.GetCurrent().User.Value;
        bool created;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,key+".stop",out created)){
            if(created)using(var menu=new EventWaitHandle(false,EventResetMode.AutoReset,key+".menu")){
                int rc=Host.Run(new[]{"--login"});
                Check(rc==0&&!menu.WaitOne(0)&&!stop.WaitOne(0),"second login silent, no menu or stop");
            }
        }
        var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        foreach(bool login in new[]{true,false}){
            using(var r=(IDisposable)Activator.CreateInstance(runner,any,null,new object[]{false,null,null},null)){
                runner.GetField("FromLogin",any).SetValue(r,login);
                int n=0;
                try{for(;n<50;n++)Call(r,"Recover",new Exception("no shell"));}
                catch(TargetInvocationException ex){if(!(ex.InnerException is InvalidOperationException))throw;}
                Check(n==(login?46:14),"bounded retry count "+n);
            }
        }
    }
    [STAThread]static int Main(){
        string root=Path.GetFullPath(Path.Combine("qa","login26-"+Guid.NewGuid().ToString("N")));
        try{Run(root);return 0;}
        catch(Exception ex){while(ex!=null){Console.Error.WriteLine(ex.GetType()+" "+ex.Message);ex=ex.InnerException;}return 1;}
        finally{if(Directory.Exists(root)&&Path.GetFileName(root).StartsWith("login26-")&&Path.GetDirectoryName(root)==Path.GetFullPath("qa"))Directory.Delete(root,true);}
    }
}
