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
        VersionSettings settings=null;
        try{
            settings=new VersionSettings(AppDomain.CurrentDomain.BaseDirectory,AutoLaunch.CurrentUser(),Read,Choose);
            if(!File.Exists(settings.Pending67))return true;
            return settings.Resume67(BootId(),User());
        }catch(Exception ex){
            Trace.WriteLine("Mizube startup migration: "+ex.Message);
            // An unreadable request or boot counter is not consent to launch.
            // After a consumed request, a saver failure must not block login.
            if(settings==null)return false;
            settings.Audit69("login.check.failed");
            return !File.Exists(settings.Pending67);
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

    // The lock is shared by settings windows and login for this data directory.
    // No waiting on the UI thread. Closing the last handle removes a stale lock.
    string Folder69 {get{return Path.GetDirectoryName(Login.Marker);}}
    internal string Pending67 {get{return Path.Combine(Folder69,"restart-"+AutoLaunch.Release+".pending");}}
    internal FileStream Gate69(){
        Directory.CreateDirectory(Folder69);
        try{return new FileStream(Path.Combine(Folder69,"version-change.lock"),FileMode.CreateNew,
            FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);}
        catch(IOException){throw new IOException("另一个窗口正在更新，请稍后重新打开设置。");}
    }
    internal void EnsureFree69(){
        // An abandoned file for an unrelated release must not strand the
        // current installation. Only the current or selected target matters.
        if(!Directory.Exists(Folder69))return;
        string tag=Login.LoginVersion69();
        if(HasRequest69() || (AutoLaunch.ReleaseOrder(tag)!=null &&
            File.Exists(Path.Combine(Folder69,"restart-"+tag+".pending"))))
            throw new IOException("已有重启预约，请先在预约版本的设置中取消。");
    }
    // Recovery offered separately, only after explicit confirmation. Never
    // restore bytes from a damaged record or modify a shortcut in this path.
    internal Action PrepareClear69(){
        Func<string> snapshot=delegate{
            Require(File.Exists(Pending67) && (File.GetAttributes(Pending67)&FileAttributes.ReparsePoint)==0 &&
                new FileInfo(Pending67).Length<=2*1024*1024,"无法安全读取本版预约文件。");
            using(var f=File.OpenRead(Pending67))return Digest(f);
        };
        string token=snapshot();
        return delegate{
            using(Gate69()){
                Require(snapshot()==token,"预约已变化，请重新打开设置。");
                File.Delete(Pending67);
                Audit69("settings.clear-record.kept-configuration");
            }
        };
    }
    internal void Audit69(string action){
        // No names, paths, SIDs or error messages in this bounded, local history.
        try{
            Directory.CreateDirectory(Folder69);
            string file=Path.Combine(Folder69,"version-history.log");
            if(File.Exists(file)){
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return;
                if(new FileInfo(file).Length>=32768)File.Delete(file);
            }
            using(var f=new FileStream(file,FileMode.Append,FileAccess.Write,FileShare.Read))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))
                w.WriteLine(DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture)+" "+AutoLaunch.Release+" "+action);
        }catch(Exception ex){Trace.WriteLine(ex.Message);}
    }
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
    static string Hash69(byte[] b){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(b));
    }
    // User-bound backup of the exact prior link. Nothing obtained from it is
    // executed. Its entropy binds it to a unique, versioned request.
    static byte[] Entropy69(string[] f){
        return Encoding.UTF8.GetBytes(Fingerprint67(f[0],f[1],f[2],f[3],f[4],f[5],f[6]));
    }
    static string[] Parse67(string text){
        if(String.IsNullOrEmpty(text))return null;
        string[] f=text.Split('\n');
        int boot;
        if(f.Length!=9 || !Int32.TryParse(f[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out boot)
            || f[0]!=boot.ToString(CultureInfo.InvariantCulture) ||
            f[8]!=Fingerprint67(f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7]))return null;
        return f;
    }
    string PendingText67(){
        if(!File.Exists(Pending67))return null;
        Require((File.GetAttributes(Pending67)&FileAttributes.ReparsePoint)==0 &&
            new FileInfo(Pending67).Length<=2*1024*1024,"无法确认待更新记录。");
        string text=File.ReadAllText(Pending67);
        Require(Parse67(text)!=null,"待更新记录损坏，已停止自动切换。");
        return text;
    }
    internal bool HasRequest69(){return File.Exists(Pending67);}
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
        var schedule=Schedule69(boot,user,null);
        return delegate{schedule().GetAwaiter().GetResult();};
    }
    // 'cancel' is supplied only by WinForms. The continuations and shortcut
    // operations stay on its STA. CLI QA can use the same transaction inline.
    internal Func<System.Threading.Tasks.Task> Schedule69(int boot,string user,Func<bool> cancel){
        EnsureFree69();
        Selection before=read();
        AutoLaunch.Update63 link=Review67(before);
        Require(!Same(before.Path,Saver),"屏保已经指向本版。");
        string owner=Owner67(user);
        bool used=false;
        return async delegate{
            Require(!used,"本次安排已失效，请重新核对。");used=true;
            using(var exe=File.OpenRead(Exe))
            using(var scr=File.OpenRead(Saver))
            using(var old=File.OpenRead(before.Path)){
                Func<string[]> hash=()=>new[]{Digest(old),Pair67(exe,scr)};
                string[] hashes=cancel==null?hash():await System.Threading.Tasks.Task.Run(hash);
                Require(cancel==null || !cancel(),"已取消校验，未更改设置。");
                using(Gate69()){
                    EnsureFree69();
                    Require(before.Matches(read()) && CanUpgrade(Product(before.Path)) &&
                        CanUpgrade(Product(link.OldTarget)) && link.MatchesOriginal69(),
                        "原有选择已变化，请重新核对。");
                    string text=null, temp=Pending67+"."+Guid.NewGuid().ToString("N");
                    bool installed=false;
                    try{
                        link.Commit69(delegate(byte[] next){
                            string[] f={boot.ToString(CultureInfo.InvariantCulture),owner,Choice67(before),
                                hashes[0],hashes[1],Hash69(next),Guid.NewGuid().ToString("N"),null};
                            f[7]=Convert.ToBase64String(ProtectedData.Protect(link.Original69,Entropy69(f),
                                DataProtectionScope.CurrentUser));
                            text=String.Join("\n",f)+"\n"+Fingerprint67(f);
                            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                                byte[] data=Encoding.UTF8.GetBytes(text);
                                stream.Write(data,0,data.Length);
                                stream.Flush(true);
                            }
                            File.Move(temp,Pending67);
                            installed=true;
                        });
                        Require(installed && link.Current() && before.Matches(read()) && PendingText67()==text,
                            "无法确认更新安排，已停止切换。");
                        Audit69("settings.defer.confirmed");
                    }catch{
                        Audit69("settings.defer.failed");
                        link.Undo();
                        if(installed && PendingText67()==text && (!link.Installed69 || link.MatchesOriginal69()))
                            File.Delete(Pending67);
                        throw;
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                }
            }
        };
    }
    internal Action PrepareCancel69(string user){
        // An unconsumed request can still be undone after a skipped login.
        // Identity and the exact request, rather than boot age, authorize undo.
        string text=PendingText67();
        string[] f=Parse67(text);
        Require(f!=null && f[1]==Owner67(user),"预约来自其他版本目录，请重新核对。");
        return delegate{
            using(Gate69()){
                Require(PendingText67()==text,"预约已变化，请重新打开设置。");
                byte[] backup;
                try{backup=ProtectedData.Unprotect(Convert.FromBase64String(f[7]),Entropy69(f),DataProtectionScope.CurrentUser);}
                catch(Exception){throw new IOException("原登录项备份无法校验，已保留现状。");}
                Require(backup.Length>0 && backup.Length<=1048576,"无效的登录项备份。");
                // A deleted or redirected link belongs to the user. Discard
                // only our own request if startup no longer points here.
                var state=Login.Read();
                if(state==AutoLaunch.State.Current){
                    var link=Login.PrepareUpdate();
                    if(Hash69(link.Original69)==f[5]){
                        link.Restore69(backup,path=>{
                            Require(CanUpgrade(Product(path)) && PendingText67()==text,
                                "原版本或预约已变化。请保留原版本目录。");
                        });
                    }else Require(Hash69(link.Original69)==Hash69(backup),
                        "预约后登录快捷方式已被编辑，未覆盖你的修改。");
                }
                Require(PendingText67()==text,"预约已变化。");
                File.Delete(Pending67);
                Audit69(state==AutoLaunch.State.Current?"settings.cancel.restored":"settings.cancel.kept-user-choice");
            }
        };
    }
    internal bool Resume67(int boot,string user){
        using(Gate69()){
            string text=PendingText67();
            string[] f=Parse67(text);
            if(f==null)return true;
            if(f[1]!=Owner67(user)){Audit69("login.owner-mismatch");return false;}
            // No inference from the saver path. An edit in the same boot is
            // never consent to start a deferred version.
            if(f[0]==boot.ToString(CultureInfo.InvariantCulture)){Audit69("login.same-boot.deferred");return false;}
            Selection before=read();
            string reason="login.validation-failed";
            try{
                if(Choice67(before)!=f[2] || !Login.UpToDate()){reason="login.selection-changed";return true;}
                AutoLaunch.Update63 link=Review67(before);
                using(var exe=File.OpenRead(Exe))
                using(var scr=File.OpenRead(Saver))
                using(var old=File.OpenRead(before.Path)){
                    if(f[5]!=Hash69(link.Original69) || f[3]!=Digest(old) || f[4]!=Pair67(exe,scr) ||
                       PendingText67()!=text || !link.Current() || !before.Matches(read()))return true;
                    try{
                        write(Saver);
                        Selection now=read();
                        Require(before.SameOptions(now) && Same(now.Path,Saver) && link.Current(),"未确认屏保更新。");
                        reason="login.saver.updated";
                    }catch{
                        reason="login.saver.failed";
                        Selection now=read();
                        if(!now.Managed && now.Path==Saver)write(before.Path);
                        throw;
                    }
                }
            }finally{
                Audit69(reason);
                if(PendingText67()==text)File.Delete(Pending67);
            }
            return true;
        }
    }
}
