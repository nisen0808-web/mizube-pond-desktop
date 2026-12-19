using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// A portable, foreground-only settings window. The desktop, the .scr process,
// and the login code never invoke it. Update existing Mizube selections only.
internal sealed class VersionSettings {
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
    internal bool Current(){return Login.UpToDate() && Same(read().Path,Saver);}
    internal string Report(){
        Selection s=read();
        return Login.LoginReport()+"\r\n\r\n屏幕保护  "+(s.Active=="1"?"启用":"未启用")+
            "    等待 "+s.Seconds+" 秒\r\n屏保路径  "+s.Path+
            "\r\n\r\n本版目录  "+Path.GetDirectoryName(Exe);
    }
    // Capture the selections displayed to the user. Refuse concurrent edits;
    // never repair a missing link or activate a disabled/foreign screen saver.
    internal Action Prepare(){
        var apply=Prepare63();
        return delegate{apply(null).GetAwaiter().GetResult();};
    }
    // On the UI thread, hold the checked binaries open through the optional
    // asynchronous desktop switch. All shell link work stays on the STA.
    internal Func<Func<Task<string>>,Task<string>> Prepare63(Func<Task> preflight=null){
        Selection before=read();
        Require(!before.Managed,"屏保由系统策略管理，已保留原设置。");
        Require(before.Active=="1" && Same(Path.GetFileName(before.Path),"Mizube.scr"),
                "仅更新已启用的 Mizube 屏保。请先在 Windows 选择本程序。");
        Require(CanUpgrade(Product(before.Path)),"屏保版本较新或无法识别，已保留原设置。");
        AutoLaunch.Update63 link=Login.PrepareUpdate();
        Require(Same(link.NewTarget,Path.GetFullPath(Exe)),"目标程序与屏保必须放在同一个版本目录。");
        Require(CanUpgrade(Product(link.OldTarget)),"原自启目标的版本较新或无法识别，已保留原设置。");
        bool consumed=false;
        return async switchDesktop=>{
            Require(!consumed,"版本选择已失效，请重新核对。");
            consumed=true;
            using(var exe=File.OpenRead(Exe))
            using(var scr=File.OpenRead(Saver)){
                Require(Product(Exe)==AutoLaunch.Release && Product(Saver)==AutoLaunch.Release &&
                        Digest(exe)==Digest(scr),"两个程序与本版不匹配，请重新完整解压。");
                if(switchDesktop!=null){
                    Require(preflight!=null,"缺少桌面图层检查，未切换。");
                    Require(before.Matches(read()),"原有选择已变化，请重新核对。");
                    await preflight();
                }
                Require(CanUpgrade(Product(before.Path)) && CanUpgrade(Product(link.OldTarget)) &&
                        before.Matches(read()),"原有选择已变化，请重新核对。");
                bool change=!Same(before.Path,Saver);
                try {
                    if(change)write(Saver);
                    Selection active=read();
                    Require(before.SameOptions(active) && Same(active.Path,Saver),"屏保设置核对失败。");
                    link.Commit();
                    Require(link.Current() && active.Matches(read()),"自启或屏保未能同时确认，未切换桌面。");
                    string result=null;
                    if(switchDesktop!=null){
                        result=await switchDesktop();
                        Require(link.Current() && active.Matches(read()),"切换期间自启或屏保已变化，请核对。");
                    }
                    return result;
                }catch(Exception failure){
                    // Attempt both independently. An edit or removal wins over
                    // this operation. Never restart the old or kill a new PID.
                    string pending="";
                    try{link.Undo();}catch(Exception){pending+="登录项 ";}
                    if(change){
                        try{
                            Selection now=read();
                            if(now.Path==Saver && !now.Managed){
                                write(before.Path);
                                Require(read().Path==before.Path,"原屏保路径未恢复。");
                            }
                        }catch(Exception){pending+="屏保 ";}
                    }
                    if(pending.Length>0)throw new IOException(failure.Message+" 请核对未确认恢复的设置 "+pending,failure);
                    throw;
                }
            }
        };
    }
}

internal static class SettingsApp {
    const string Desktop=@"Control Panel\Desktop",Key="SCRNSAVE.EXE";
    static VersionSettings.Selection Read(){
        using(var d=Registry.CurrentUser.OpenSubKey(Desktop))
        using(var policy=Registry.CurrentUser.OpenSubKey(@"Software\Policies\Microsoft\Windows\Control Panel\Desktop")){
            return new VersionSettings.Selection{
                Path=d.GetValue(Key,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string,
                Active=d.GetValue("ScreenSaveActive") as string,Seconds=d.GetValue("ScreenSaveTimeOut") as string,
                Secure=d.GetValue("ScreenSaverIsSecure") as string,
                Managed=policy!=null && (policy.GetValue(Key)!=null || policy.GetValue("ScreenSaveActive")!=null)
            };
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string data,uint flags,uint ms,out IntPtr result);
    static void Choose(string path){
        using(var key=Registry.CurrentUser.OpenSubKey(Desktop,true)){
            if(key.GetValueKind(Key)!=RegistryValueKind.String)throw new IOException("无法识别现有屏保路径类型。");
            key.SetValue(Key,path,RegistryValueKind.String);
        }
        IntPtr result;
        SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,Desktop,2,100,out result);
    }
    static string Session66(){
        using(var identity=WindowsIdentity.GetCurrent())
            return @"Local\Mizube.FourTrains."+identity.User.Value;
    }
    static void NoSaver66(string key){
        EventWaitHandle h;
        if(EventWaitHandle.TryOpenExisting(key+".saver",out h)){
            h.Dispose();throw new IOException("屏保正在运行，请退出屏保后再切换桌面。");
        }
    }
    // This mode creates only an invisible test surface and never owns the
    // desktop gate. Don't stack children on repeated clicks after a timeout.
    static Process pendingProbe66;
    internal static int Probe66(string exe){
        if(pendingProbe66!=null){
            if(!pendingProbe66.HasExited)return -1;
            pendingProbe66.Dispose();pendingProbe66=null;
        }
        pendingProbe66=Process.Start(new ProcessStartInfo(exe,"--check-attachment66"){
            WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
            WindowStyle=ProcessWindowStyle.Hidden
        });
        if(!pendingProbe66.WaitForExit(8000))return -1;
        int code=pendingProbe66.ExitCode;
        pendingProbe66.Dispose();pendingProbe66=null;
        return code;
    }
    internal static void Preflight66(string key,Func<int> probe){
        NoSaver66(key);
        int code=probe();
        if(code!=0){
            string reason=code==5?"Windows 拒绝创建桌面图层。":
                code==3?"资源管理器的桌面图层尚未就绪。":
                code==-1?"桌面图层检查超时。":"无法创建桌面图层，错误码 "+code+"。";
            throw new IOException(reason+"当前桌面和设置未改动，可稍后重试或仅更新自启和屏保。");
        }
        NoSaver66(key);
    }
    // Pin the one-desktop gate before inspecting this child's identity.
    // A subsequent desktop cannot acquire it while we hold this handle.
    internal static bool CancelStart65(string key,Process child){
        try{
            if(child.HasExited)return true;
            EventWaitHandle gate,identity;
            if(!EventWaitHandle.TryOpenExisting(key+".stop",out gate))return child.HasExited;
            using(gate){
                if(!EventWaitHandle.TryOpenExisting(key+".ready."+AutoLaunch.Release+"."+child.Id,out identity))
                    return child.HasExited;
                using(identity){
                    if(child.HasExited)return true;
                    if(!gate.Set())return false;
                }
            }
            return child.WaitForExit(5000);
        }catch(UnauthorizedAccessException){return false;}
        catch(WaitHandleCannotBeOpenedException){return false;}
        catch(System.ComponentModel.Win32Exception){return false;}
        catch(InvalidOperationException){return false;}
    }
    // Invoked exclusively by the foreground update button. Stop only
    // the desktop via its own normal exit protocol. Never terminate a PID.
    static string Switch57(VersionSettings settings,bool observe24){
        string key=Session66();
        string ready=key+".ready."+AutoLaunch.Release+".";
        EventWaitHandle h;
        NoSaver66(key);
        if(EventWaitHandle.TryOpenExisting(key+".stop",out h)){
            using(h)h.Set();
            int i=0;
            while(EventWaitHandle.TryOpenExisting(key+".stop",out h)){
                h.Dispose();
                if(++i>=100)throw new IOException("旧版还在退出，请稍后再次切换。");
                Thread.Sleep(100);
            }
        }
        NoSaver66(key);
        var start=new ProcessStartInfo(settings.Exe,AutoLaunch.Argument+(observe24?" --observe24":"")){
            WorkingDirectory=Path.GetDirectoryName(settings.Exe),UseShellExecute=false
        };
        using(var child=Process.Start(start)){
            try{
                var clock=Stopwatch.StartNew();
                while(clock.ElapsedMilliseconds<20000){
                    if(child.WaitForExit(100))throw new IOException("新版未持续运行，请核对当前桌面。");
                    if(!EventWaitHandle.TryOpenExisting(ready+child.Id,out h))continue;
                    bool ok;
                    using(h)ok=h.WaitOne(0);
                    if(ok && !child.WaitForExit(700))
                        return "桌面、自启和屏保已更新到 "+AutoLaunch.Release+"。桌面进程 "+child.Id+" 已就绪。";
                }
                throw new IOException("等待桌面就绪超时。");
            }catch(Exception error){
                if(!CancelStart65(key,child))
                    throw new IOException(error.Message+" 无法确认本次启动的进程已退出，请检查托盘。",error);
                throw new IOException(error.Message+" 本次启动的进程已退出。",error);
            }
        }
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        try {
            var dir=AppDomain.CurrentDomain.BaseDirectory;
            var login=new AutoLaunch(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Path.Combine(dir,"Mizube.exe"));
            var settings=new VersionSettings(dir,login,Read,Choose);
            using(var window=new Form{Text="水边的电车  ·  版本设置",StartPosition=FormStartPosition.CenterScreen,
                    ClientSize=new Size(730,428),MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
                    AutoScaleMode=AutoScaleMode.Dpi,BackColor=Color.White,Font=new Font("Microsoft YaHei UI",10)}){
                var title=new Label{Text="登录自启与屏幕保护    "+AutoLaunch.Release,AutoSize=true,
                    Font=new Font(window.Font.FontFamily,14,FontStyle.Bold),Location=new Point(22,16)};
                var info=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,
                    BackColor=Color.White,TabStop=false,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(26,60,680,247)};
                var notice=new Label{Bounds=new Rectangle(24,315,684,48),ForeColor=Color.FromArgb(27,79,92)};
                var run=new Button{Text="更新并运行新版桌面",Bounds=new Rectangle(25,370,215,38)};
                var record=new CheckBox{Text="记录 24 小时",Bounds=new Rectangle(248,370,135,38),Checked=false};
                var apply=new Button{Text="同时更新自启和屏保",Bounds=new Rectangle(386,370,195,38)};
                var close=new Button{Text="关闭",Bounds=new Rectangle(593,370,110,38),DialogResult=DialogResult.Cancel};
                window.Controls.AddRange(new Control[]{title,info,notice,run,record,apply,close});
                window.CancelButton=close;window.ActiveControl=close;
                Func<Func<Task<string>>,Task<string>> update=null;
                Action refresh=delegate{
                    run.Enabled=apply.Enabled=false;info.Text=settings.Report();
                    try{
                        update=settings.Prepare63(delegate{
                            notice.Text="正在检查能否创建桌面图层，尚未切换…";
                            return Task.Run(()=>Preflight66(Session66(),()=>Probe66(settings.Exe)));
                        });
                        if(info.Text!=settings.Report())throw new IOException("设置已变化，请关闭后重新核对。");
                        run.Enabled=true;apply.Enabled=!settings.Current();
                        notice.Text=apply.Enabled?"左侧按钮更新并运行。勾选后仅本次在本机记录性能。右侧只更新登录和屏保，保留等待时间和恢复登录选项。":
                            "登录和屏保已指向本版。可点左侧按钮重新运行，勾选后仅本次在本机记录性能。";
                    }catch(Exception ex){notice.Text=ex.Message;}
                };
                bool changing=false;
                window.FormClosing+=delegate(object sender,FormClosingEventArgs e){
                    if(changing && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
                };
                run.Click+=async delegate{
                    if(changing)return;
                    changing=true;
                    run.Enabled=apply.Enabled=close.Enabled=record.Enabled=false;
                    try{
                        string result=await update(delegate{
                            notice.Text="已核对自启与屏保，正在切换动态桌面…";
                            bool observe24=record.Checked;
                            return Task.Run(()=>Switch57(settings,observe24));
                        });
                        refresh();notice.Text=result;run.Enabled=false;
                    }catch(Exception ex){
                        try{refresh();}catch{run.Enabled=apply.Enabled=false;}
                        notice.Text="未完成切换。"+ex.Message;
                    }finally{changing=false;close.Enabled=record.Enabled=true;}
                };
                apply.Click+=async delegate{
                    if(changing)return;
                    changing=true;
                    run.Enabled=apply.Enabled=close.Enabled=record.Enabled=false;
                    try{
                        await update(null);
                        refresh();
                        if(login.MarkerWarning!=null)notice.Text=login.MarkerWarning;
                    }catch(Exception ex){
                        try{refresh();}catch{apply.Enabled=false;}
                        notice.Text="未完成更新。"+ex.Message;
                    }finally{changing=false;close.Enabled=record.Enabled=true;}
                };
                refresh();Application.Run(window);
            }
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Mizube 版本设置",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
