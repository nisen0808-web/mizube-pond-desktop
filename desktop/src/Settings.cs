using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// Per-user preferences and a small rolling log, both under
// %LOCALAPPDATA%\Mizube Desktop next to login-configured.v1.
internal static class Settings
{
    internal static int Cap=120;
    internal static bool Panorama;
    internal static string Monitor;
    internal static bool Saver=true;

    internal static string Folder {
        get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mizube Desktop");}
    }
    static string File {get{return Path.Combine(Folder,"settings.v1");}}

    internal static void Load() {
        try {
            if(!System.IO.File.Exists(File))return;
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string line in System.IO.File.ReadAllLines(File,Encoding.UTF8)) {
                int i=line.IndexOf('=');
                if(i>0)values[line.Substring(0,i).Trim()]=line.Substring(i+1).Trim();
            }
            string v; int n;
            if(values.TryGetValue("cap",out v) && Int32.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out n) &&
               (n==0||n==60||n==120||n==144||n==240)) Cap=n;
            if(values.TryGetValue("panorama",out v))Panorama=v=="1";
            if(values.TryGetValue("saver",out v))Saver=v!="0";
            if(values.TryGetValue("monitor",out v) && v.Length>0 && v.Length<64)Monitor=v;
        } catch(Exception e) {Log.Write("settings: "+e.Message);}
    }

    internal static void Save() {
        try {
            Directory.CreateDirectory(Folder);
            string text=String.Format(CultureInfo.InvariantCulture,"cap={0}\r\npanorama={1}\r\nsaver={2}\r\nmonitor={3}\r\n",
                Cap,Panorama?1:0,Saver?1:0,Monitor??"");
            string pending=File+".tmp";
            System.IO.File.WriteAllText(pending,text,new UTF8Encoding(false));
            if(System.IO.File.Exists(File))System.IO.File.Replace(pending,File,null);
            else System.IO.File.Move(pending,File);
        } catch(Exception e) {Log.Write("settings: "+e.Message);}
    }
}

internal static class Log
{
    const long Limit=512*1024;
    static readonly object gate=new object();
    internal static string File {get{return Path.Combine(Settings.Folder,"mizube.log");}}

    // Never throws: logging must not take the desktop down.
    internal static void Write(string message) {
        try {
            lock(gate) {
                Directory.CreateDirectory(Settings.Folder);
                var info=new FileInfo(File);
                if(info.Exists && info.Length>Limit) {
                    string old=File+".1";
                    if(System.IO.File.Exists(old))System.IO.File.Delete(old);
                    System.IO.File.Move(File,old);
                }
                System.IO.File.AppendAllText(File,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+
                    "  "+message.Replace("\r\n","\n").Replace("\n","\r\n    ")+"\r\n",Encoding.UTF8);
            }
        } catch {}
    }
}
