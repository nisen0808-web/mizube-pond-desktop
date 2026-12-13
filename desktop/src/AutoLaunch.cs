using System;
using System.IO;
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
    const string Owner="Mizube Desktop | 水边的电车 | 登录后启动";
    internal enum State { Missing, Current, Moved, Other }
    internal readonly string Shortcut,Marker;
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
    State Inspect(string file) {
        if(!File.Exists(file))return State.Missing;
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return State.Other;
        var link=(Link)new ShellLink();
        try {
            ((IPersistFile)link).Load(file,0);
            var desc=new StringBuilder(512);
            var args=new StringBuilder(1024);
            var target=new StringBuilder(32768);
            link.GetDescription(desc,desc.Capacity);
            link.GetArguments(args,args.Capacity);
            link.GetPath(target,target.Capacity,IntPtr.Zero,4);
            if(desc.ToString()!=Owner || args.ToString()!=Argument)return State.Other;
            return Same(target.ToString(),path)?State.Current:State.Moved;
        } finally {Marshal.FinalReleaseComObject(link);}
    }
    internal State Read(){return Inspect(Shortcut);}
    void Remember() {
        if(File.Exists(Marker))return;
        Directory.CreateDirectory(Path.GetDirectoryName(Marker));
        using(var f=new FileStream(Marker,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)){}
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
    internal bool ConfigureDefault() {
        State state=Read();
        if(state==State.Missing && File.Exists(Marker))return false;
        if(state==State.Current){Remember();return false;}
        Set(true);
        return true;
    }
    internal void Set(bool enabled) {
        State before=Read();
        if(before==State.Other)throw new IOException("启动文件夹中已有同名的其他快捷方式，已保留原文件。");
        if(!enabled) {
            Remember();
            if(before!=State.Missing && Read()==before)File.Delete(Shortcut);
            if(Read()!=State.Missing)throw new IOException("未能关闭登录自启动。");
            return;
        }
        if(!File.Exists(path))throw new FileNotFoundException("请先将程序解压到固定文件夹。",path);
        if(before!=State.Current) {
            string folder=Path.GetDirectoryName(Shortcut);
            Directory.CreateDirectory(folder);
            string pending=Path.Combine(folder,"Mizube-"+Guid.NewGuid().ToString("N")+".tmp");
            try {
                SaveTo(pending);
                if(Inspect(pending)!=State.Current)throw new IOException("无法验证启动快捷方式。");
                if(before==State.Missing) File.Move(pending,Shortcut);
                else {
                    if(Read()!=State.Moved)throw new IOException("启动设置已变化，请重新打开菜单。");
                    File.Replace(pending,Shortcut,null);
                }
            }finally{if(File.Exists(pending))File.Delete(pending);}
        }
        if(Read()!=State.Current)throw new IOException("未能保存登录自启动设置。");
        Remember();
    }
}
