using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Only a foreground user action can stage an update. No service, extra
// startup entry, command or program location is taken from the pending file.
internal static class Restart67 {
    const string Desktop=@"Control Panel\Desktop",Key="SCRNSAVE.EXE";
    internal static VersionSettings.Selection Read(){
        using(var d=Registry.CurrentUser.OpenSubKey(Desktop))
        using(var machine=Registry.LocalMachine.OpenSubKey(@"Software\Policies\Microsoft\Windows\Control Panel\Desktop"))
        using(var policy=Registry.CurrentUser.OpenSubKey(@"Software\Policies\Microsoft\Windows\Control Panel\Desktop")){
            return new VersionSettings.Selection{
                Path=d.GetValue(Key,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string,
                Active=d.GetValue("ScreenSaveActive") as string,Seconds=d.GetValue("ScreenSaveTimeOut") as string,
                Secure=d.GetValue("ScreenSaverIsSecure") as string,
                Managed=Managed(policy) || Managed(machine)
            };
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string data,uint flags,uint ms,out IntPtr result);
    internal static void Choose(string path){
        using(var key=Registry.CurrentUser.OpenSubKey(Desktop,true)){
            if(key.GetValueKind(Key)!=RegistryValueKind.String)throw new IOException("无法识别现有屏保路径类型。");
            key.SetValue(Key,path,RegistryValueKind.String);
        }
        IntPtr result;
        SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,Desktop,2,100,out result);
    }
    static bool Managed(RegistryKey policy){
        return policy!=null && (policy.GetValue(Key)!=null || policy.GetValue("ScreenSaveActive")!=null ||
            policy.GetValue("ScreenSaveTimeOut")!=null || policy.GetValue("ScreenSaverIsSecure")!=null);
    }
    internal static int BootId(){
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters")){
            object value=k==null?null:k.GetValue("BootId");
            if(!(value is int))throw new IOException("无法确认系统启动编号。");
            return (int)value;
        }
    }
    internal static string User(){
        using(var identity=WindowsIdentity.GetCurrent())return identity.User.Value;
    }
    internal static bool AllowLogin(){
        try{
            var settings=new VersionSettings(AppDomain.CurrentDomain.BaseDirectory,AutoLaunch.CurrentUser(),Read,Choose);
            if(!File.Exists(settings.Pending67))return true;
            return settings.Resume67(BootId(),User());
        }catch(Exception ex){
            // A failed migration must not prevent normal desktop startup.
            Trace.WriteLine("Mizube startup migration: "+ex.Message);
            return true;
        }
    }
}

internal sealed partial class VersionSettings {
    internal sealed class Selection {
        internal string Path,Active,Seconds,Secure;
        internal bool Managed;
        internal bool SameOptions(Selection s) {
            return s!=null && Active==s.Active && Seconds==s.Seconds && Secure==s.Secure && Managed==s.Managed;
        }
        internal bool Matches(Selection s){return SameOptions(s) && Path==s.Path;}
    }
    internal readonly string Exe,Saver;
    internal readonly AutoLaunch Login;
    readonly Func<Selection> read;
    readonly Action<string> write;
    internal VersionSettings(string folder,AutoLaunch login,Func<Selection> get,Action<string> put) {
        Exe=Path.Combine(folder,"Mizube.exe");Saver=Path.Combine(folder,"Mizube.scr");
        Login=login;read=get;write=put;
    }
    static void Require(bool ok,string message){if(!ok)throw new IOException(message);}
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static string Product(string path){
        Require(!String.IsNullOrEmpty(path) && path.Length>3 && path[1]==':' && path[2]=='\\' &&
                new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed &&
                File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,
                "请确认文件在本机固定目录中，且不是链接。");
        FileVersionInfo f=FileVersionInfo.GetVersionInfo(path);
        Require(f.ProductName=="Mizube Desktop" && !String.IsNullOrEmpty(f.ProductVersion),
                "无法确认文件属于 Mizube。");
        return f.ProductVersion;
    }
    internal static bool CanUpgrade(string from){
        if(String.IsNullOrEmpty(from))return false;
        Version old=AutoLaunch.ReleaseOrder(from),current=AutoLaunch.ReleaseOrder(AutoLaunch.Release);
        return old!=null && current!=null && old<=current;
    }
    static string Digest(FileStream file){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(file));
    }
    AutoLaunch.Update63 Review67(Selection before){
        Require(!before.Managed,"屏保由系统策略管理，已保留原设置。");
        Require(before.Active=="1" && Same(Path.GetFileName(before.Path),"Mizube.scr"),
                "仅更新已启用的 Mizube 屏保。请先在 Windows 选择本程序。");
        Require(CanUpgrade(Product(before.Path)),"屏保版本较新或无法识别，已保留原设置。");
        AutoLaunch.Update63 link=Login.PrepareUpdate();
        Require(Same(link.NewTarget,Path.GetFullPath(Exe)),"目标程序与屏保必须放在同一个版本目录。");
        Require(CanUpgrade(Product(link.OldTarget)),"原自启目标的版本较新或无法识别，已保留原设置。");
        return link;
    }

    internal string Pending67 {get{return Path.Combine(Path.GetDirectoryName(Login.Marker),
        "restart-"+AutoLaunch.Release+".pending");}}
    static string Fingerprint67(params string[] fields){
        using(var bytes=new MemoryStream()){
            var writer=new BinaryWriter(bytes,Encoding.UTF8);
            foreach(string field in fields){writer.Write(field!=null);if(field!=null)writer.Write(field);}
            writer.Flush();
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(bytes.ToArray()));
        }
    }
    string Owner67(string user){
        return Fingerprint67(user,AutoLaunch.Release,Path.GetFullPath(Exe).ToUpperInvariant());
    }
    static string Choice67(Selection s){
        return Fingerprint67(s.Path,s.Active,s.Seconds,s.Secure,s.Managed.ToString());
    }
    static string[] Parse67(string text){
        if(String.IsNullOrEmpty(text))return null;
        string[] f=text.Split('\n');
        int boot;
        if(f.Length!=6 || !Int32.TryParse(f[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out boot)
            || f[0]!=boot.ToString(CultureInfo.InvariantCulture) ||
            f[5]!=Fingerprint67(f[0],f[1],f[2],f[3],f[4]))return null;
        return f;
    }
    string PendingText67(){
        if(!File.Exists(Pending67))return null;
        Require((File.GetAttributes(Pending67)&FileAttributes.ReparsePoint)==0 &&
            new FileInfo(Pending67).Length<=4096,"无法确认待更新记录。");
        string text=File.ReadAllText(Pending67);
        Require(Parse67(text)!=null,"待更新记录无效。");
        return text;
    }
    internal bool Waiting67(int boot,string user){
        string[] f=Parse67(PendingText67());
        return f!=null && f[0]==boot.ToString(CultureInfo.InvariantCulture) &&
            f[1]==Owner67(user) && Login.UpToDate() && f[2]==Choice67(read());
    }
    string Pair67(FileStream exe,FileStream scr){
        string hash=Digest(exe);
        Require(Product(Exe)==AutoLaunch.Release && Product(Saver)==AutoLaunch.Release &&
            Digest(scr)==hash,"两个程序与本版不匹配，请重新完整解压。");
        return hash;
    }
    internal Action PrepareRestart67(int boot,string user){
        Selection before=read();
        AutoLaunch.Update63 link=Review67(before);
        Require(!Same(before.Path,Saver),"屏保已经指向本版。");
        string prior=PendingText67();
        string owner=Owner67(user);
        bool used=false;
        return delegate{
            Require(!used,"本次安排已失效，请重新核对。");used=true;
            Directory.CreateDirectory(Path.GetDirectoryName(Pending67));
            using(var exe=File.OpenRead(Exe))
            using(var scr=File.OpenRead(Saver))
            using(var old=File.OpenRead(before.Path)){
                string[] fields={boot.ToString(CultureInfo.InvariantCulture),owner,Choice67(before),Digest(old),Pair67(exe,scr)};
                string text=String.Join("\n",fields)+"\n"+Fingerprint67(fields);
                string temp=Pending67+"."+Guid.NewGuid().ToString("N"),backup=temp+".old";
                bool installed=false;
                try{
                    File.WriteAllText(temp,text,new UTF8Encoding(false));
                    Require(before.Matches(read()) && CanUpgrade(Product(before.Path)) &&
                        CanUpgrade(Product(link.OldTarget)) && PendingText67()==prior,
                        "原有选择已变化，请重新核对。");
                    if(prior==null)File.Move(temp,Pending67);
                    else File.Replace(temp,Pending67,backup);
                    installed=true;
                    link.Commit();
                    Require(link.Current() && before.Matches(read()) && PendingText67()==text,
                        "无法确认更新安排，已停止切换。");
                }catch{
                    try{link.Undo();}
                    finally{
                        if(installed && PendingText67()==text){
                            if(prior==null)File.Delete(Pending67);
                            else File.Replace(backup,Pending67,null);
                        }
                    }
                    throw;
                }finally{
                    if(File.Exists(temp))File.Delete(temp);
                }
                if(File.Exists(backup))File.Delete(backup);
            }
        };
    }
    // A same-boot login must not activate the new desktop. A deliberate
    // immediate switch already chose the new saver and overrides deferral.
    internal bool Resume67(int boot,string user){
        string text=PendingText67();
        string[] f=Parse67(text);
        if(f==null || f[1]!=Owner67(user))return true;
        Selection before=read();
        if(f[0]==boot.ToString(CultureInfo.InvariantCulture) && !Same(before.Path,Saver))return false;
        try{
            if(Choice67(before)!=f[2] || !Login.UpToDate())return true;
            AutoLaunch.Update63 link=Review67(before);
            using(var exe=File.OpenRead(Exe))
            using(var scr=File.OpenRead(Saver))
            using(var old=File.OpenRead(before.Path)){
                if(f[3]!=Digest(old) || f[4]!=Pair67(exe,scr) || PendingText67()!=text ||
                   !link.Current() || !before.Matches(read()))return true;
                try{
                    write(Saver);
                    Selection now=read();
                    Require(before.SameOptions(now) && Same(now.Path,Saver) && link.Current(),"未确认屏保更新。");
                }catch{
                    Selection now=read();
                    if(!now.Managed && now.Path==Saver)write(before.Path);
                    throw;
                }
            }
        }finally{
            // Consume once. A user edit, removal, policy or failed validation
            // must not be silently retried at a future login.
            if(PendingText67()==text)File.Delete(Pending67);
        }
        return true;
    }
}
