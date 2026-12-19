param([ValidateSet('apply','restore')][string]$Action='apply',[ValidateRange(0,63)][int]$Monitor=0)
$ErrorActionPreference='Stop'
try {
$pondSource=@'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public static class PondDesktop {
    static JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16*1024*1024 };
    static StringComparer paths = StringComparer.OrdinalIgnoreCase;
    static string engine, config, record, target, monitor;
    public class Previous { public string Original {get;set;} public string Pond {get;set;} }

    static string FindRunning() {
        int session = Process.GetCurrentProcess().SessionId;
        foreach (string exe in new[]{"wallpaper64","wallpaper32"})
            foreach(Process p in Process.GetProcessesByName(exe)) using(p) try {
                if(p.SessionId==session && File.Exists(p.MainModule.FileName)) return p.MainModule.FileName;
            } catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
        throw new Exception("请先从开始菜单打开 Wallpaper Engine，再设置或还原桌面。");
    }
    static string Control(string args,int timeout) {
        var info=new ProcessStartInfo(engine,"-control "+args+" -monitor "+monitor) {
            WorkingDirectory=Path.GetDirectoryName(engine),UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true};
        using(Process p=Process.Start(info)) {
            var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(timeout)) {
                try{p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                return null;
            }
            return p.ExitCode==0 && stdout.Wait(500) && stderr.Wait(500)? stdout.Result.Trim('\0','\uFEFF','\r','\n',' ','"'):null;
        }
    }
    static object Field(object obj,string name) {
        var map=obj as IDictionary<string,object>;object value;
        return map!=null && map.TryGetValue(name,out value)?value:null;
    }
    static string Saved() {
        try {
            var all=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(config));
            var accounts=all.Where(k=>Field(Field(k.Value,"general"),"wallpaperconfig")!=null).ToArray();
            var mine=accounts.Where(k=>paths.Equals(k.Key,Environment.UserName)).ToArray();
            if(mine.Length>0)accounts=mine;
            if(accounts.Length!=1)return null;
            var state=Field(Field(accounts[0].Value,"general"),"wallpaperconfig");
            var picks=Field(state,"selectedwallpapers") as IDictionary<string,object>;
            if(picks==null)return null;
            if(picks.Count==0 && monitor=="0")return "";
            var file=Field(Field(picks,"Monitor"+monitor),"file") as string;
            return !String.IsNullOrEmpty(file)&&Path.IsPathRooted(file)?Path.GetFullPath(file):null;
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
    }
    static string Current() {
        var reply=Control("getWallpaper",1600);
        if(!String.IsNullOrEmpty(reply))foreach(string line in reply.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Reverse()) {
            string value=line.Trim().Trim('"');
            if(Path.IsPathRooted(value))return Path.GetFullPath(value);
        }
        return Saved();
    }
    static bool Same(string a,string b) {
        if(a==null||b==null)return false;
        if(a.Length==0||b.Length==0)return a==b;
        a=Path.GetFullPath(a);b=Path.GetFullPath(b);
        if(paths.Equals(a,b))return true;
        if(!paths.Equals(Path.GetDirectoryName(a),Path.GetDirectoryName(b)))return false;
        string manifest=paths.Equals(Path.GetFileName(a),"project.json")?a:paths.Equals(Path.GetFileName(b),"project.json")?b:null;
        if(manifest==null||!File.Exists(manifest))return false;
        var entry=Field(json.DeserializeObject(File.ReadAllText(manifest)),"file") as string;
        return entry!=null && paths.Equals(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest),entry)),paths.Equals(manifest,a)?b:a);
    }
    static void Select(string file) {
        Control(file==""?"removeWallpaper":"openWallpaper -file \""+file+"\"",4000);
        var clock=Stopwatch.StartNew();
        do{if(Same(Current(),file))return;Thread.Sleep(240);}while(clock.ElapsedMilliseconds<5500);
        throw new Exception("Wallpaper Engine 尚未确认更换。原壁纸记录已保留，可在托盘中检查。");
    }
    static void Change(string cmd) {
        Previous old=File.Exists(record)?json.Deserialize<Previous>(File.ReadAllText(record)):null;
        if(old!=null && (old.Original==null||String.IsNullOrEmpty(old.Pond))) throw new Exception("原壁纸记录无效，请在 Wallpaper Engine 内选择壁纸。");
        string current=Current();if(current==null)throw new Exception("无法读取原壁纸，本次没有切换。可从 Wallpaper Engine 编辑器手动导入 index.html。");
        if(cmd=="restore"){
            if(old==null)return;
            if(!Same(current,old.Pond)){if(Same(current,old.Original))File.Delete(record);return;}
            if(old.Original!="" && !File.Exists(old.Original))throw new Exception("原壁纸文件已移动，请在 Wallpaper Engine 中重新选择。");
            Select(old.Original); File.Delete(record); return;
        }
        if(Same(current,target))return;
        string previous=old!=null&&Same(current,old.Pond)?old.Original:current;
        if(previous!=""&&!File.Exists(previous))throw new Exception("原壁纸文件不可用，已保留当前选择。");
        string temp=record+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,json.Serialize(new Previous{Original=previous,Pond=target}),new UTF8Encoding(false));
        if(File.Exists(record))File.Replace(temp,record,null);else File.Move(temp,record);
        Select(target);
    }
    public static int Run(string[] args) {
        try {
            if(args.Length<2 || args[0]!="apply"&&args[0]!="restore")throw new Exception("Usage: apply|restore project-folder [monitor]");
            int display=0;
            if(args.Length>2&&args[2]!=""&&(!Int32.TryParse(args[2],out display)||display<0||display>63))throw new Exception("显示器编号应从 0 开始。");
            monitor=display.ToString();
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MizubeBiyori");
            record=Path.Combine(dir,"previous-"+monitor+".json");
            if(args[0]=="restore"&&!File.Exists(record)){Console.WriteLine("无需还原。");return 0;}
            target=Path.Combine(Path.GetFullPath(args[1]),"project.json");
            if(!File.Exists(target)||!File.Exists(Path.Combine(Path.GetDirectoryName(target),"index.html")))throw new Exception("请先完整解压 ZIP。");
            engine=FindRunning();config=Path.Combine(Path.GetDirectoryName(engine),"config.json");
            Directory.CreateDirectory(dir);
            using(File.Open(record+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))Change(args[0]);
            Console.WriteLine(args[0]=="apply"?"水边日和已选中。":"桌面已退出水边日和。");return 0;
        }catch(Exception error){Console.Error.WriteLine(error.Message);return 1;}
    }
}

'@
Add-Type -Language CSharp -TypeDefinition $pondSource -ReferencedAssemblies @('System.dll','System.Core.dll','System.Web.Extensions.dll')
exit [PondDesktop]::Run([string[]]@($Action,$PSScriptRoot,[string]$Monitor))
} catch { Write-Error $_; exit 1 }
