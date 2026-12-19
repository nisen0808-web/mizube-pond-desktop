using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;

// A single, visible Windows shortcut for the signed-in user. The executable
// stays where the user extracted it. No service, task, third-party shell or
// machine configuration is required.
internal sealed class AutoLaunch
{
    internal const string Argument="--login";
    internal const string FileTitle="Mizube Desktop.lnk";
    // RC2–RC4 compare the whole description. A versioned description keeps
    // their automatic path repair from taking back a newer login shortcut.
    const string LegacyOwner="Mizube Desktop | 水边的电车 | 登录后启动";
    const string Prefix=LegacyOwner+" | v";
    internal static readonly string Release=((AssemblyInformationalVersionAttribute)
        Attribute.GetCustomAttribute(typeof(AutoLaunch).Assembly,typeof(AssemblyInformationalVersionAttribute))).InformationalVersion;
    static readonly string Owner=Prefix+Release;
    internal enum State { Missing, Current, Moved, Other, Newer }
    struct Entry {
        public State state;
        public string owner,target;
        public bool Matches(Entry other) {
            return state==other.state && owner==other.owner && target==other.target;
        }
    }
    internal readonly string Shortcut,Marker;
    internal string MarkerWarning {get;private set;}
    readonly string path;
    internal static AutoLaunch CurrentUser() {
        return new AutoLaunch(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Application.ExecutablePath);
    }
    internal AutoLaunch(string folder,string data,string exe) {
        if(String.IsNullOrWhiteSpace(folder)||String.IsNullOrWhiteSpace(data)||
           !Path.IsPathRooted(folder)||!Path.IsPathRooted(data)||!Path.IsPathRooted(exe))
            throw new IOException("无法定位当前用户的启动文件夹。");
        Shortcut=Path.Combine(folder,FileTitle);
        // The presence of the marker means the first-run choice has already
        // been made. Removing a shortcut manually is also a lasting opt-out.
        Marker=Path.Combine(data,"Mizube Desktop","login-configured.v1");
        path=Path.GetFullPath(exe);
    }

    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink {}
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Link {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count,IntPtr data,uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string value);
        void GetHotkey(out short value);
        void SetHotkey(short value);
        void GetShowCmd(out int value);
        void SetShowCmd(int value);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string value,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string value,uint reserved);
        void Resolve(IntPtr window,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)]string value);
    }
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    // A final release follows every RC of the same major.minor.patch.
    // Reject unrecognised formats rather than guessing who owns the link.
    internal static Version ReleaseOrder(string value) {
        int cut=value.IndexOf("-rc.",StringComparison.Ordinal);
        string core=cut<0?value:value.Substring(0,cut);
        Version v;
        if(!Version.TryParse(core,out v)||v.Build<0||v.Revision>=0||v.ToString()!=core)return null;
        int revision=Int32.MaxValue;
        if(cut>=0) {
            string suffix=value.Substring(cut+4);
            if(!Int32.TryParse(suffix,NumberStyles.None,CultureInfo.InvariantCulture,out revision)||
               revision<1||revision==Int32.MaxValue||revision.ToString(CultureInfo.InvariantCulture)!=suffix)return null;
        }
        return new Version(v.Major,v.Minor,v.Build,revision);
    }
    Entry Inspect(string file) {
        if(!File.Exists(file))return new Entry{state=State.Missing};
        var unknown=new Entry{state=State.Other};
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return unknown;
        var link=(Link)new ShellLink();
        try {
            ((IPersistFile)link).Load(file,0);
            var desc=new StringBuilder(512);
            var args=new StringBuilder(1024);
            var target=new StringBuilder(32768);
            link.GetDescription(desc,desc.Capacity);
            link.GetArguments(args,args.Capacity);
            link.GetPath(target,target.Capacity,IntPtr.Zero,4);
            string description=desc.ToString(),exe=target.ToString();
            if(args.ToString()!=Argument || String.IsNullOrEmpty(exe) ||
               (!Same(exe,path)&&!Same(Path.GetFileName(exe),"Mizube.exe")))return unknown;
            var found=new Entry{owner=description,target=exe,state=Same(exe,path)?State.Current:State.Moved};
            if(description==LegacyOwner || description==Owner)return found;
            if(!description.StartsWith(Prefix,StringComparison.Ordinal))return unknown;
            Version installed=ReleaseOrder(description.Substring(Prefix.Length)),current=ReleaseOrder(Release);
            if(installed==null || current==null)return unknown;
            if(installed>current)found.state=State.Newer;
            return found;
        } finally {Marshal.FinalReleaseComObject(link);}
    }
    internal State Read(){return Inspect(Shortcut).state;}
    internal bool UpToDate() {
        Entry link=Inspect(Shortcut);
        return link.state==State.Current && link.owner==Owner;
    }
    // The paired settings window may upgrade an existing link only. A user
    // who removed the shortcut while that window was open has opted out.
    internal Action PrepareUpdate(){
        Entry observed=Inspect(Shortcut);
        if(observed.state!=State.Current && observed.state!=State.Moved)
            throw new IOException("仅能更新已有的同版或旧版 Mizube 登录快捷方式。");
        return delegate{Apply(true,true,observed);};
    }
    // Inspect the owned link only. Never resolve, execute or query a target
    // on a different drive just to display the version recorded on the link.
    internal string LoginReport(){
        Entry item=Inspect(Shortcut);
        string heading="本程序版本  "+Release+"\r\n";
        if(item.state==State.Missing)return heading+"未找到本程序的登录快捷方式。";
        if(item.state==State.Other)return heading+"无法识别同名启动项，未确认目标版本。";
        string tag=item.owner==LegacyOwner?"旧版未标记版本":item.owner.Substring(Prefix.Length);
        string location=Same(item.target,path)?"指向当前程序":"指向其他目录";
        return heading+"登录快捷方式"+location+"\r\n快捷方式记录的版本  "+tag+
            "\r\n目标路径  "+item.target+"\r\n\r\n请保留目标文件夹。Windows 启动应用中的禁用设置仍然有效。";
    }
    void Remember() {
        if(File.Exists(Marker))return;
        Directory.CreateDirectory(Path.GetDirectoryName(Marker));
        using(var f=new FileStream(Marker,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)){}
    }
    // The link has already been verified. A failed preference write cannot
    // undo it. Disabling still requires a durable opt-out before deletion.
    void RememberEnabled() {
        try{Remember();}
        catch(Exception e){
            if(!(e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException))throw;
            MarkerWarning="登录快捷方式已设置，但未能保存本地偏好。直接删除快捷方式后，程序可能再次创建它。";
        }
    }
    void SaveTo(string file){
        var link=(Link)new ShellLink();
        try{
            link.SetPath(path);
            link.SetWorkingDirectory(Path.GetDirectoryName(path));
            link.SetDescription(Owner);
            link.SetArguments(Argument);
            link.SetIconLocation(path,0);
            link.SetShowCmd(1);
            ((IPersistFile)link).Save(file,true);
        }finally{Marshal.FinalReleaseComObject(link);}
    }
    internal bool ConfigureDefault(){return Apply(true,true);}
    internal void Set(bool enabled){Apply(enabled,false);}
    bool Apply(bool enabled,bool automatic,Entry? expected=null) {
        MarkerWarning=null;
        Entry before=Inspect(Shortcut);
        if(expected.HasValue && !expected.Value.Matches(before))
            throw new IOException("登录项已变化，请重新核对。");
        if(automatic && (before.state==State.Newer ||
            (before.state==State.Missing && File.Exists(Marker))))return false;
        if(before.state==State.Other)throw new IOException("启动文件夹中已有同名的其他快捷方式，已保留原文件。");
        if(!enabled) {
            Remember();
            if(before.state!=State.Missing && before.Matches(Inspect(Shortcut)))File.Delete(Shortcut);
            if(Read()!=State.Missing)throw new IOException("未能关闭登录自启动。");
            return false;
        }
        if(!File.Exists(path))throw new FileNotFoundException("请先将程序解压到固定文件夹。",path);
        // Migrate even a legacy shortcut already pointing to this path.
        // This also covers an in-place update of the portable executable.
        if(before.state==State.Current && before.owner==Owner){RememberEnabled();return false;}
        string folder=Path.GetDirectoryName(Shortcut);
        Directory.CreateDirectory(folder);
        string pending=Path.Combine(folder,"Mizube-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            SaveTo(pending);
            Entry saved=Inspect(pending);
            if(saved.state!=State.Current || saved.owner!=Owner)throw new IOException("无法验证启动快捷方式。");
            if(before.state==State.Missing) File.Move(pending,Shortcut);
            else {
                if(!before.Matches(Inspect(Shortcut)))throw new IOException("启动设置已变化，请重新打开菜单。");
                File.Replace(pending,Shortcut,null);
            }
            if(!saved.Matches(Inspect(Shortcut)))throw new IOException("未能保存登录自启动设置。");
        }finally{if(File.Exists(pending))File.Delete(pending);}
        RememberEnabled();
        return true;
    }
}
