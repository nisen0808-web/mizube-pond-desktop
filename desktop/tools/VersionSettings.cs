using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Principal;
using System.Windows.Forms;

// A portable, foreground-only settings window. The desktop, the .scr process,
// and the login code never invoke it. Update existing Mizube selections only.
internal sealed partial class VersionSettings {
    internal bool Current(){return Login.UpToDate() && Same(read().Path,Saver);}
    internal bool SaverCurrent69(){return Same(read().Path,Saver);}
    internal string SaverVersion69(){
        var s=read();
        if(s.Active!="1")return "未启用";
        try{return Same(Path.GetFileName(s.Path),"Mizube.scr")?Product(s.Path):"其他";}
        catch(Exception){return "未确认";}
    }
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
    internal Func<Func<Task<string>>,Task<string>> Prepare63(Func<Task> preflight=null,Func<bool> cancelled=null){
        EnsureFree69();
        Selection before=read();
        AutoLaunch.Update63 link=Review67(before);
        bool consumed=false;
        return async switchDesktop=>{
            Require(!consumed,"版本选择已失效，请重新核对。");
            consumed=true;
            using(var exe=File.OpenRead(Exe))
            using(var scr=File.OpenRead(Saver)){
                EnsureFree69();
                if(cancelled==null)Pair67(exe,scr);
                else await Task.Run(()=>Pair67(exe,scr));
                Require(cancelled==null || !cancelled(),"已取消校验，未更改设置。");
                if(switchDesktop!=null){
                    Require(preflight!=null,"缺少桌面图层检查，未切换。");
                    Require(before.Matches(read()),"原有选择已变化，请重新核对。");
                    await preflight();
                }
                Require(cancelled==null || !cancelled(),"已取消校验，未更改设置。");
                using(Gate69()){
                EnsureFree69();
                Require(CanUpgrade(Product(before.Path)) && CanUpgrade(Product(link.OldTarget)) &&
                        before.Matches(read()),"原有选择已变化，请重新核对。");
                bool change=!Same(before.Path,Saver);
                try {
                    Audit69(switchDesktop==null?"settings.config.begin":"settings.run.begin");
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
                    Audit69(switchDesktop==null?"settings.config.done":"settings.run.ready");
                    return result;
                }catch(Exception failure){
                    Audit69(switchDesktop==null?"settings.config.rollback":"settings.run.rollback");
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
            }
        };
    }
}

internal static class SettingsApp {
    // Application.Run owns a non-modal main window. DialogResult alone
    // does not close it. Esc shares the button and the update guard.
    internal static void BindClose67(Form window,Button close,Func<bool> changing){
        window.CancelButton=close;
        close.Click+=delegate{if(!changing())window.Close();};
        window.FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing && changing())e.Cancel=true;
        };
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
    static string Live69(){
        string key=Session66()+".ready.";
        foreach(var p in Process.GetProcessesByName("Mizube")){
            using(p){
                try{
                    var version=FileVersionInfo.GetVersionInfo(p.MainModule.FileName);
                    if(version.ProductName!="Mizube Desktop")continue;
                    EventWaitHandle ready;
                    if(!EventWaitHandle.TryOpenExisting(key+version.ProductVersion+"."+p.Id,out ready))continue;
                    using(ready)if(ready.WaitOne(0))return version.ProductVersion;
                }catch(Exception){ /* A process can exit between enumeration and inspection. */ }
            }
        }
        return "未检测到就绪的桌面";
    }
    internal static void Configure69(Form window,VersionSettings settings,Func<int> bootId,
            Func<string> user,Func<string> live,Func<Task> probe,Func<bool,Task<string>> start){
        window.SuspendLayout();
        window.Text="水边的电车  ·  版本设置";
        window.Font=new Font("Microsoft YaHei UI",10);
        window.ClientSize=new Size(792,552);
        window.AutoScaleDimensions=new SizeF(96,96);
        window.AutoScaleMode=AutoScaleMode.Dpi;
        window.MaximizeBox=false;
        window.FormBorderStyle=FormBorderStyle.FixedDialog;
        window.BackColor=Color.White;
        var title=new Label{Text="登录自启与屏幕保护    "+AutoLaunch.Release,AutoSize=true,
            Font=new Font(window.Font.FontFamily,14,FontStyle.Bold),Location=new Point(22,14)};
        var version=new Label{Name="versions",Bounds=new Rectangle(24,58,746,36),AutoEllipsis=true};
        var info=new TextBox{Name="info",Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,
            BackColor=Color.White,TabStop=false,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(26,96,740,218)};
        var notice=new Label{Name="notice",Bounds=new Rectangle(24,325,746,64),ForeColor=Color.FromArgb(27,79,92)};
        var run=new Button{Name="run",Text="更新并运行新版桌面",Bounds=new Rectangle(24,393,225,42)};
        var record=new CheckBox{Name="record",Text="记录 24 小时",Bounds=new Rectangle(260,393,165,42)};
        var apply=new Button{Name="apply",Text="仅更新自启和屏保",Bounds=new Rectangle(435,393,210,42)};
        var close=new Button{Name="close",Text="关闭",Bounds=new Rectangle(658,393,108,42),CausesValidation=false};
        var restart=new Button{Name="defer",Text="重启后应用",Bounds=new Rectangle(24,449,225,42)};
        var cancel=new Button{Name="cancel",Text="取消重启预约",Bounds=new Rectangle(435,449,210,42),Enabled=false};
        var clear=new Button{Name="clear",Text="仅清除预约记录",Bounds=new Rectangle(250,449,180,42),Visible=false};
        var hint=new Label{Text="预约只更新登录项。重启并登录后再更新屏保，电脑不会自动重启。",
            Bounds=new Rectangle(24,507,750,38)};
        window.Controls.AddRange(new Control[]{title,version,info,notice,run,record,apply,restart,cancel,clear,close,hint});
        window.ActiveControl=close;
        window.CancelButton=close;
        window.ResumeLayout(true);
        Func<Func<Task<string>>,Task<string>> update=null;
        Func<Task> queue=null;
        Action undo=null,discard=null;
        bool changing=false,closing=false;
        Action block=delegate{
            run.Enabled=apply.Enabled=restart.Enabled=record.Enabled=cancel.Enabled=false;
            update=null;queue=null;undo=null;
            clear.Visible=false;discard=null;
        };
        Action refresh=delegate{
            block();
            try{
                info.Text=settings.Report();
                version.Text="运行中  "+live()+"       屏保  "+settings.SaverVersion69()+"       登录目标  "+settings.Login.LoginVersion69();
                if(File.Exists(settings.Pending67)){
                    notice.Text="已预约重启后应用。要立即切换，请先取消预约。";
                    discard=settings.PrepareClear69();
                    clear.Visible=true;
                    try{
                        undo=settings.PrepareCancel69(user());
                        cancel.Enabled=true;
                        if(!settings.Waiting67(bootId(),user()))
                            notice.Text="预约尚未应用或配置已变化，可取消预约。仅清除记录会保留现有登录项。";
                    }catch(Exception error){notice.Text=error.Message+" 仅清除记录会保留现有登录项。";}
                    return;
                }
                update=settings.Prepare63(delegate{
                    notice.Text="正在检查桌面图层，尚未切换…";
                    return probe();
                },()=>closing);
                if(info.Text!=settings.Report())throw new IOException("设置已变化，请关闭后重新核对。");
                run.Enabled=record.Enabled=true;
                apply.Enabled=!settings.Current();
                notice.Text=apply.Enabled?"“仅更新自启和屏保”会立即更换屏保路径。记录性能仅适用于立即运行。":
                    "登录项和屏保已指向本版。记录性能默认关闭，仅本次运行有效。";
                if(apply.Enabled && !settings.SaverCurrent69()){
                    try{
                        queue=settings.Schedule69(bootId(),user(),()=>closing);
                        restart.Enabled=true;
                    }catch(Exception ex){notice.Text="无法预约。"+ex.Message;}
                }
            }catch(Exception ex){block();notice.Text=ex.Message;}
        };
        // A close request during hashing cancels before commit. If changes are
        // already committing, finish or roll back safely, then close once.
        BindClose67(window,close,delegate{
            if(!changing)return false;
            closing=true;
            close.Text="正在关闭";
            notice.Text="已收到关闭请求，正在安全结束本次操作…";
            return true;
        });
        Func<int,Task> execute=async action=>{
            if(changing || closing)return;
            var commit=update;var schedule=queue;var restore=undo;
            if(action==3?restore==null:action==2?schedule==null:commit==null)return;
            bool observe=record.Checked;
            changing=true;
            window.ActiveControl=close;
            block();
            try{
                string result;
                if(info.Text!=settings.Report())throw new IOException("设置已变化，请重新核对。");
                notice.Text="正在后台核对程序文件。现在关闭可取消本次校验。";
                if(action!=3){
                    await Task.Yield();
                    if(closing)return;
                }
                if(action==3){
                    restore();
                    result="预约已取消，当前桌面与屏保未变。请核对登录目标。";
                }else if(action==2){
                    await schedule();
                    if(!settings.Waiting67(bootId(),user()))throw new IOException("未确认重启预约，请重新核对。");
                    result="已预约重启后应用 "+AutoLaunch.Release+"。当前桌面与屏保保持不变。";
                }else if(action==1){
                    await commit(null);
                    result=settings.Login.MarkerWarning??"自启和屏保已更新。当前桌面未切换。";
                }else{
                    result=await commit(delegate{
                        notice.Text="正在切换动态桌面，关闭请求将在切换结束后生效。";
                        return start(observe);
                    });
                }
                refresh();
                if(action==0)run.Enabled=record.Enabled=false;
                if(action==2){
                    run.Enabled=apply.Enabled=restart.Enabled=record.Enabled=false;
                    if(!cancel.Enabled)return;
                }
                notice.Text=result;
            }catch(Exception ex){
                refresh();
                notice.Text="未完成操作。"+ex.Message;
            }finally{
                changing=false;
                if(closing)window.Close();
                else window.ActiveControl=close;
            }
        };
        clear.Click+=delegate{
            if(changing || discard==null)return;
            var remove=discard;
            if(MessageBox.Show(window,"清除本版预约记录和撤销备份？登录项将保持当前目标，下次登录可能直接运行该版本。当前桌面和屏保不会改变。",
                "仅清除预约记录",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{
                remove();refresh();
                notice.Text="预约记录已清除，登录项、屏保和当前桌面未改动。";
            }catch(Exception ex){refresh();notice.Text=ex.Message;}
        };
        run.Click+=async delegate{await execute(0);};
        apply.Click+=async delegate{await execute(1);};
        restart.Click+=async delegate{await execute(2);};
        cancel.Click+=async delegate{await execute(3);};
        refresh();
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        try{
            var dir=AppDomain.CurrentDomain.BaseDirectory;
            var login=new AutoLaunch(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Path.Combine(dir,"Mizube.exe"));
            var settings=new VersionSettings(dir,login,Restart67.Read,Restart67.Choose);
            using(var window=new Form{StartPosition=FormStartPosition.CenterScreen}){
                Configure69(window,settings,Restart67.BootId,Restart67.User,Live69,
                    ()=>Task.Run(()=>Preflight66(Session66(),()=>Probe66(settings.Exe))),
                    observe=>Task.Run(()=>Switch57(settings,observe)));
                Application.Run(window);
            }
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Mizube 版本设置",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
