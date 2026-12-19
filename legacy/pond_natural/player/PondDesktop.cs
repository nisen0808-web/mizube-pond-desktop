using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

internal static class PondDesktop {
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr awareness);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int id);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int length);
    delegate bool WindowCallback(IntPtr h, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback action, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, WindowCallback action, IntPtr data);
    static readonly StringComparer PathCmp=StringComparer.OrdinalIgnoreCase;
    static string app=AppDomain.CurrentDomain.BaseDirectory;

    static string WindowClass(IntPtr h) {
        StringBuilder name=new StringBuilder(200); GetClassName(h,name,name.Capacity); return name.ToString();
    }
    static int DesktopRendererCount() {
        int count=0;
        EnumWindows(delegate(IntPtr top,IntPtr arg) {
            string parent=WindowClass(top);
            if(parent=="Progman"||parent=="WorkerW") {
                EnumChildWindows(top,delegate(IntPtr child,IntPtr empty) {
                    string cls=WindowClass(child);
                    if(IsWindowVisible(child)&&(cls.IndexOf("wallpaper",StringComparison.OrdinalIgnoreCase)>=0||cls.StartsWith("Chrome_WidgetWin_",StringComparison.OrdinalIgnoreCase)||cls.StartsWith("WPE",StringComparison.OrdinalIgnoreCase)))count++;
                    return true;
                },IntPtr.Zero);
            }
            return true;
        },IntPtr.Zero);
        return count;
    }
    static string FindEngine() {
        List<string> roots=new List<string>();
        foreach(string exe in new[]{"wallpaper64","wallpaper32"}) {
            foreach(Process p in Process.GetProcessesByName(exe)) {
                using(p) try {string file=p.MainModule.FileName;if(File.Exists(file))return file;} catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {}
            }
        }
        string steam="";
        try {steam=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",""));}
        catch(System.Security.SecurityException){} catch(UnauthorizedAccessException){}
        if(!String.IsNullOrWhiteSpace(steam))roots.Add(steam);
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(string r in roots.ToArray()) {
            string libs=Path.Combine(r,@"steamapps\libraryfolders.vdf");
            if(!File.Exists(libs))continue;
            foreach(Match m in Regex.Matches(File.ReadAllText(libs),"\"path\"\\s*\"([^\"]+)\""))roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
        }
        foreach(string r in roots.Distinct(PathCmp))foreach(string bin in new[]{"wallpaper64.exe","wallpaper32.exe"}) {
            string file=Path.Combine(r,@"steamapps\common\wallpaper_engine",bin);
            if(File.Exists(file))return Path.GetFullPath(file);
        }
        throw new InvalidOperationException("Wallpaper Engine was not found. This desktop entry uses its installed Windows player.");
    }
    static string Quote(string value) {return "\""+value.Replace("\"","\\\"")+"\"";}
    static string Control(string engine,string args,int timeout=4500) {
        var info=new ProcessStartInfo(engine,"-control "+args);
        info.WorkingDirectory=Path.GetDirectoryName(engine);info.UseShellExecute=false;info.CreateNoWindow=true;
        info.WindowStyle=ProcessWindowStyle.Hidden;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
        using(Process p=Process.Start(info)) {
            var output=p.StandardOutput.ReadToEndAsync();
            var errors=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(timeout)) {
                // This PID is the short-lived control invocation we own, never the earlier desktop host.
                try{p.Kill();p.WaitForExit(800);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                throw new InvalidOperationException("Wallpaper Engine did not acknowledge the control request.");
            }
            if(!output.Wait(1200)||!errors.Wait(1200))throw new InvalidOperationException("Wallpaper Engine did not complete the control request.");
            if(p.ExitCode!=0)throw new InvalidOperationException("Wallpaper Engine control returned "+p.ExitCode+".");
            return output.Result.Trim('\0','\uFEFF','\r','\n',' ','"');
        }
    }
    static string Current(string engine,int monitor) {
        string raw=Control(engine,"getWallpaper -monitor "+monitor,1200);
        if(String.IsNullOrWhiteSpace(raw))return "";
        foreach(string line in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Reverse()) {
            string value=line.Trim('\0','\uFEFF',' ','"');
            if(value.Length>0 && Path.IsPathRooted(value))return Path.GetFullPath(value);
        }
        throw new InvalidOperationException("Wallpaper Engine did not report a verifiable current wallpaper.");
    }
    static bool Matches(string a,string b) {
        if(String.IsNullOrEmpty(a)||String.IsNullOrEmpty(b))return a==b;
        if(PathCmp.Equals(Path.GetFullPath(a),Path.GetFullPath(b)))return true;
        // Host builds can return the local project manifest instead of its entry file.
        if(!PathCmp.Equals(Path.GetDirectoryName(a),Path.GetDirectoryName(b))) return false;
        string manifest=PathCmp.Equals(Path.GetFileName(a),"project.json")?a:PathCmp.Equals(Path.GetFileName(b),"project.json")?b:null;
        if(manifest==null||!File.Exists(manifest))return false;
        string media=PathCmp.Equals(manifest,a)?b:a;
        Match entry=Regex.Match(File.ReadAllText(manifest),"\"file\"\\s*:\\s*\"([^\"]+)\"",RegexOptions.IgnoreCase);
        return entry.Success&&PathCmp.Equals(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest),entry.Groups[1].Value.Replace('/',Path.DirectorySeparatorChar))),Path.GetFullPath(media));
    }
    static bool WaitFor(string engine,string target,int monitor) {
        var elapsed=Stopwatch.StartNew();
        while(elapsed.Elapsed.TotalSeconds<6) {
            Thread.Sleep(200);
            try {if(Matches(Current(engine,monitor),target))return true;}catch(InvalidOperationException){}
        }
        return false;
    }
    static bool HasEngine() {
        return Process.GetProcessesByName("wallpaper64").Length>0||Process.GetProcessesByName("wallpaper32").Length>0||DesktopRendererCount()>0;
    }
    static string GetPrevious(string engine,int monitor,out bool startedHere) {
        startedHere=false;
        if(!HasEngine()) {
            string initial=null;
            try {initial=Current(engine,monitor);}catch(InvalidOperationException){}
            if(!String.IsNullOrEmpty(initial))return initial;
            var launch=new ProcessStartInfo(engine){WorkingDirectory=Path.GetDirectoryName(engine),UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            using(Process p=Process.Start(launch)){}
            startedHere=true;
            Thread.Sleep(2200);
        }
        Exception failure=null;
        var elapsed=Stopwatch.StartNew();
        while(elapsed.Elapsed.TotalSeconds<4) {
            try {return Current(engine,monitor);} catch(InvalidOperationException ex) {failure=ex;Thread.Sleep(400);}
        }
        throw failure??new InvalidOperationException("The wallpaper host is unavailable.");
    }
    static string Note(int monitor){return Path.Combine(app,".previous-monitor-"+monitor+".txt");}
    static void SaveNote(int monitor,string previous,string target,bool startedHere) {
        string path=Note(monitor),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(temp,new[]{previous,target,startedHere?"initially-stopped":"initially-running"},Encoding.UTF8);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    static void Apply(string engine,string file,int monitor) {
        file=Path.GetFullPath(file);
        if(!File.Exists(file))throw new FileNotFoundException("The wallpaper file is missing.",file);
        bool startedHere;
        var before=GetPrevious(engine,monitor,out startedHere);
        if(Matches(before,file)){Console.WriteLine("Wallpaper Engine already has the requested desktop selected.");return;}
        string path=Note(monitor);
        string original=before;
        if(File.Exists(path)) {
            string[] note=File.ReadAllLines(path,Encoding.UTF8);
            if(note.Length>=2&&Matches(before,note[1])){original=note[0];startedHere=note.Length==3&&note[2]=="initially-stopped";}
        }
        SaveNote(monitor,original,file,startedHere);
        Control(engine,"openWallpaper -file "+Quote(file)+" -monitor "+monitor);
        if(!WaitFor(engine,file,monitor))throw new InvalidOperationException("The requested desktop was not confirmed. Reverse with Restore-Desktop.cmd if needed.");
        Console.WriteLine("CONFIRMED: Wallpaper Engine selected this file on desktop monitor "+monitor+".");
        Console.WriteLine("Desktop-layer windows detected: "+DesktopRendererCount());
    }
    static void Restore(string engine,int monitor) {
        string path=Note(monitor);
        if(!File.Exists(path)){Console.WriteLine("This package has no saved desktop to restore.");return;}
        var note=File.ReadAllLines(path,Encoding.UTF8);
        if(note.Length!=2&&note.Length!=3)throw new InvalidOperationException("The saved desktop record is incomplete.");
        string current=Current(engine,monitor);
        if(!Matches(current,note[1])){Console.WriteLine("The desktop was changed elsewhere. It has been left as currently selected.");return;}
        if(note[0].Length>0&&!File.Exists(note[0]))throw new FileNotFoundException("The previous wallpaper file is no longer available.",note[0]);
        Control(engine,note[0].Length==0?"removeWallpaper -monitor "+monitor:"openWallpaper -file "+Quote(note[0])+" -monitor "+monitor);
        if(!WaitFor(engine,note[0],monitor))throw new InvalidOperationException("Restore not yet confirmed by Wallpaper Engine; the restore record was retained.");
        if(note.Length==3&&note[2]=="initially-stopped"&&GetSystemMetrics(80)==1&&note[0].Length>0)Control(engine,"stop");
        File.Delete(path);Console.WriteLine("Previous desktop restored.");
    }
    static int Main(string[] args) {
        try{
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            string command=args.Length>0?args[0].ToLowerInvariant():"check";
            var engine=FindEngine();
            int displays=GetSystemMetrics(80),monitor=0;
            bool explicitMonitor=args.Length>1&&args[args.Length-1].StartsWith("--monitor=");
            if(explicitMonitor)monitor=Int32.Parse(args[args.Length-1].Substring(10));
            if(monitor<0||monitor>=displays)throw new ArgumentException("Invalid Wallpaper Engine monitor index.");
            if(command=="check"){Console.WriteLine("Host: "+engine+"\nPhysical primary: "+GetSystemMetrics(0)+" x "+GetSystemMetrics(1)+"; monitors: "+displays+"; desktop shell: "+(GetShellWindow()!=IntPtr.Zero));Console.WriteLine("Desktop-layer windows detected: "+DesktopRendererCount());return 0;}
            if(command=="current"){Console.WriteLine(Current(engine,monitor));return 0;}
            if(displays>1&&!explicitMonitor)throw new ArgumentException("Multiple displays detected. Run PondDesktop with --monitor=N for the intended Wallpaper Engine display (index starts at 0).");
            if(command=="restore")Restore(engine,monitor);
            else if(command=="apply"&&args.Length>=2)Apply(engine,args[1],monitor);
            else throw new ArgumentException("Usage: PondDesktop check | current | apply <media> | restore [--monitor=N].");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
}
