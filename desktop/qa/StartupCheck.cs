// Verify the actual shipping assembly with real Windows .lnk files in a private
// fixture folder. No access to the user's Startup folder is needed.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Principal;
using System.Text;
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
    static string Warning(object o){return (string)type.GetProperty("MarkerWarning",any).GetValue(o,null);}
    static object Fixture(string root,string exe){
        return Activator.CreateInstance(type,any,null,new object[]{Path.Combine(root,"启动 项"),Path.Combine(root,"偏好"),exe},null);
    }
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    // Change only the identifying fields of an isolated shortcut to simulate
    // an earlier or later version. No installed copy of that version is needed.
    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink {}
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Link {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder s,int n,IntPtr data,uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder s,int n);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder s,int n);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder s,int n);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string value);
    }
    static string Description(string file,string set=null,string args=null){
        var link=(Link)new ShellLink();
        try{
            var store=(IPersistFile)link;
            store.Load(file,0);
            if(set!=null){
                link.SetDescription(set);
                link.SetArguments(args??"--login");
                store.Save(file,true);
            }
            var desc=new StringBuilder(512);
            link.GetDescription(desc,desc.Capacity);
            return desc.ToString();
        }finally{Marshal.FinalReleaseComObject(link);}
    }
    static string Bytes(string path){return Convert.ToBase64String(File.ReadAllBytes(path));}
    static void Unknown(object unit,string link,string test) {
        string before=Bytes(link);
        Check(Read(unit)=="Other","unknown "+test);
        int rejected=0;
        for(int i=0;i<3;i++){
            try{if(i==0)Call(unit,"ConfigureDefault");else Call(unit,"Set",i==1);}
            catch(TargetInvocationException e){if(!(e.InnerException is IOException))throw;++rejected;}
        }
        Check(rejected==3 && Bytes(link)==before,"preserved "+test);
    }
    static void Versions(string root,string link,object old,object current){
        const string legacy="Mizube Desktop | 水边的电车 | 登录后启动";
        const string prefix=legacy+" | v";
        var version=(AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
            typeof(Host).Assembly,typeof(AssemblyInformationalVersionAttribute));
        string owner=prefix+version.InformationalVersion;
        Check(Description(link)==owner,"versioned description blocks the exact legacy owner check");
        string backup=Path.Combine(root,"原始备份.lnk");
        Description(link,legacy);
        File.Copy(link,backup);
        string original=Bytes(backup);
        Check(Read(current)=="Current"&&(bool)Call(current,"ConfigureDefault")&&Description(link)==owner,
              "in-place update stamps legacy shortcut");
        Call(old,"SaveTo",link);
        Description(link,legacy);
        Check(Read(current)=="Moved"&&(bool)Call(current,"ConfigureDefault")&&Read(current)=="Current"&&
              Description(link)==owner,"legacy shortcut at another path migrated");
        File.Copy(backup,link,true);
        Check(Read(current)=="Current"&&(bool)Call(current,"ConfigureDefault")&&Description(link)==owner&&
              Bytes(backup)==original,"restored legacy shortcut upgraded, backup preserved");
        var order=type.GetMethod("ReleaseOrder",BindingFlags.Static|BindingFlags.NonPublic);
        Func<string,Version> rank=delegate(string v){return (Version)order.Invoke(null,new object[]{v});};
        Check(rank("3.1.0-rc.9")<rank("3.1.0-rc.10")&&rank("3.1.0-rc.10")<rank("3.1.0")&&
              rank("3.1.0")<rank("3.1.1-rc.1"),"numeric RC, final and next-patch ordering");
        Call(old,"SaveTo",link);
        Description(link,prefix+"2.0.0");
        Check((bool)Call(current,"ConfigureDefault")&&Read(current)=="Current","upgrade older versioned shortcut");
        foreach(object target in new[]{current,old}){
            Call(target,"SaveTo",link);
            Description(link,prefix+"99.0.0-rc.1");
            string before=Bytes(link);
            Check(((string)Call(current,"LoginReport")).Contains("99.0.0-rc.1") && Bytes(link)==before,
                  "read-only report shows recorded newer release, same path="+(target==current));
            Check(Read(current)=="Newer"&&!(bool)Call(current,"ConfigureDefault")&&Bytes(link)==before,
                  "newer link protected automatically, same path="+(target==current));
            Call(current,"Set",true);
            Check(Read(current)=="Current"&&Description(link)==owner,"explicit version selection");
        }
        Description(link,prefix+"99.0.0");
        Call(current,"Set",false);
        Check(!File.Exists(link)&&!(bool)Call(current,"ConfigureDefault"),"explicit disable of newer link stays off");
        Call(current,"Set",true);
        foreach(string suffix in new[]{"3.1.0-rc.0","3.1.0-rc.05","3.1.0-rc.6 test","unknown"}){
            Description(link,prefix+suffix);
            Unknown(current,link,"malformed version "+suffix);
        }
        Description(link,owner,"--preview");
        Unknown(current,link,"unexpected arguments");
        Description(link,"Another application");
        Unknown(current,link,"foreign description");
        Call(Fixture(root,typeof(StartupCheck).Assembly.Location),"SaveTo",link);
        Unknown(current,link,"foreign executable");
        Call(current,"SaveTo",link);
        Check(Directory.GetFiles(Path.GetDirectoryName(link)).Length==1,"one startup link after migrations");
    }
    static void MarkerFailure(string root,string exe,string moved) {
        string test=Path.Combine(root,"marker-test"),block=Path.Combine(test,"偏好");
        Directory.CreateDirectory(test);
        File.WriteAllText(block,"preserved");
        object unit=Fixture(test,exe),upgrade=Fixture(test,moved);
        string link=Path.Combine(test,"启动 项",title);
        Check((bool)Call(unit,"ConfigureDefault") && Read(unit)=="Current" &&
              Warning(unit)!=null,"first enable reports an independent marker warning");
        string first=Bytes(link);
        Check(!(bool)Call(unit,"ConfigureDefault") && Warning(unit)!=null &&
              Bytes(link)==first,"existing link stays intact on marker failure");
        Call(upgrade,"Set",true);
        Check(Read(upgrade)=="Current" && Warning(upgrade)!=null &&
              File.ReadAllText(block)=="preserved","manual migration succeeds with marker warning");
        string saved=Bytes(link);
        bool rejected=false;
        try{Call(upgrade,"Set",false);}catch(TargetInvocationException e){
            rejected=e.InnerException is IOException || e.InnerException is UnauthorizedAccessException;
        }
        Check(rejected && Warning(upgrade)==null && Bytes(link)==saved,
              "disable preserves shortcut when opt-out cannot be saved");
        File.Delete(block);
        Check(!(bool)Call(upgrade,"ConfigureDefault") && Warning(upgrade)==null &&
              Bytes(link)==saved,"marker repair clears warning without rewriting shortcut");
        File.Delete(link);
        Check(!(bool)Call(upgrade,"ConfigureDefault") && !File.Exists(link),
              "manual deletion respected after marker repair");
    }
    static void Run(string root,bool linksOnly) {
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
        Check(((string)Call(unit,"LoginReport")).Contains("未找到") && !File.Exists(lnk),
              "read-only check leaves a fresh profile alone");
        Check((bool)Call(unit,"ConfigureDefault")&&Read(unit)=="Current"&&File.Exists(lnk),"first successful setup, Unicode and spaces");
        DateTime stamp=File.GetLastWriteTimeUtc(lnk);
        Check(!(bool)Call(unit,"ConfigureDefault")&&stamp==File.GetLastWriteTimeUtc(lnk),"repeat without rewriting");
        string moved=Path.Combine(root,"另一目录","Mizube.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(moved));File.Copy(exe,moved);
        MarkerFailure(root,exe,moved);
        object upgrade=Fixture(root,moved);
        Check(Read(upgrade)=="Moved","moved program detected");
        string beforeCheck=Bytes(lnk);
        string here=(string)Call(unit,"LoginReport"),there=(string)Call(upgrade,"LoginReport");
        Check(here.Contains("指向当前程序") && there.Contains("指向其他目录") && there.Contains(exe) &&
              Bytes(lnk)==beforeCheck,"login report identifies other directory and preserves link bytes");
        Check((bool)Call(upgrade,"ConfigureDefault")&&Read(upgrade)=="Current"&&Directory.GetFiles(Path.GetDirectoryName(lnk)).Length==1,"path update, single shortcut");
        Versions(root,lnk,unit,upgrade);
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
        if(linksOnly)return;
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
    [STAThread]static int Main(string[] args){
        string root=Path.GetFullPath(Path.Combine("qa","login26-"+Guid.NewGuid().ToString("N")));
        try{Run(root,Array.IndexOf(args,"--links-only")>=0);return 0;}
        catch(Exception ex){while(ex!=null){Console.Error.WriteLine(ex.GetType()+" "+ex.Message);ex=ex.InnerException;}return 1;}
        finally{if(Directory.Exists(root)&&Path.GetFileName(root).StartsWith("login26-")&&Path.GetDirectoryName(root)==Path.GetFullPath("qa"))Directory.Delete(root,true);}
    }
}
