using System;
using System.Globalization;
using System.IO;
using System.Text;

// Desktop choices only. A temporary power cap or fallback monitor must never
// replace the user's selection. Preview reads only the pacing choices and never saves.
internal sealed class DesktopPreferences
{
    // Keep the tray and both directions of persistence in lockstep.
    internal static readonly int[] Rates={0,60,120,144,240};
    static bool ValidCap(int value){return Array.IndexOf(Rates,value)>=0;}

    public int Cap=120;
    public bool Panorama;
    public string Monitor;
    public bool EvenCadence=true;
    public bool Adaptive;
    public bool EfficientGraphics,LowMemory;
    public bool PauseOnWindow=true;

    const string FileName="display.v1";
    const string Prefix=@"\\.\DISPLAY";

    public static string DefaultPath {
        get {
            try {
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return !String.IsNullOrEmpty(root) && Path.IsPathRooted(root)
                    ? Path.Combine(root,"Mizube Desktop",FileName) : null;
            } catch(Exception e) { if(!FileError(e))throw; return null; }
        }
    }

    static bool FileError(Exception e) {
        return e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
               e is NotSupportedException || e is System.Security.SecurityException;
    }
    static bool ValidPath(string path) {
        return !String.IsNullOrEmpty(path) && Path.IsPathRooted(path) &&
               String.Equals(Path.GetFileName(path),FileName,StringComparison.OrdinalIgnoreCase);
    }
    static bool ValidMonitor(string name) {
        if(String.IsNullOrEmpty(name))return true;
        if(!name.StartsWith(Prefix,StringComparison.Ordinal) || name.Length<=Prefix.Length ||
           name.Length>31 || name[Prefix.Length]=='0')return false;
        for(int i=Prefix.Length;i<name.Length;i++)if(name[i]<'0' || name[i]>'9')return false;
        return true;
    }

    public static DesktopPreferences Load(string path) {
        var defaults=new DesktopPreferences();
        try {
            if(!ValidPath(path) || !File.Exists(path) ||
               (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return defaults;
            string line;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)) {
                if(stream.Length>128)return defaults;
                using(var reader=new StreamReader(stream,new UTF8Encoding(false,true),false))
                    line=reader.ReadToEnd();
            }
            // The end marker distinguishes an intentionally empty monitor name
            // from a truncated write. Reject a bad record as a whole.
            string[] fields=line.Split('|');
            bool legacy=fields.Length==5 && fields[0]=="Mizube1" && fields[4]=="end";
            int flags=fields[0]=="Mizube4"?5:fields[0]=="Mizube3"?4:fields[0]=="Mizube2"?3:0;
            if(!legacy && (fields.Length!=6 || flags==0 || fields[5]!="end" ||
                fields[4].Length!=flags || fields[4].Trim('0','1').Length!=0))return defaults;
            int cap;
            if(!Int32.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out cap) ||
               fields[1]!=cap.ToString(CultureInfo.InvariantCulture) || !ValidCap(cap) ||
               (fields[2]!="0" && fields[2]!="1") || !ValidMonitor(fields[3]))return defaults;
            return new DesktopPreferences{Cap=cap,Panorama=fields[2]=="1",
                EvenCadence=legacy || fields[4][0]=='1',Adaptive=!legacy && fields[4][1]=='1',
                EfficientGraphics=!legacy && fields[4][2]=='1',LowMemory=flags>=4 && fields[4][3]=='1',
                PauseOnWindow=flags<5 || fields[4][4]=='1',
                Monitor=fields[3].Length==0?null:fields[3]};
        } catch(Exception e) { if(!FileError(e))throw; return defaults; }
    }

    public bool Save(string path) {
        try {
            if(!ValidPath(path) || !ValidMonitor(Monitor) || !ValidCap(Cap))return false;
            string folder=Path.GetDirectoryName(path);
            Directory.CreateDirectory(folder);
            string pending=Path.Combine(folder,"display-"+Guid.NewGuid().ToString("N")+".tmp");
            // Retain the older record when the new preference is at its default.
            byte[] bytes=Encoding.UTF8.GetBytes((PauseOnWindow?"Mizube3|":"Mizube4|")+Cap.ToString(CultureInfo.InvariantCulture)+
                (Panorama?"|1|":"|0|")+Monitor+"|"+(EvenCadence?"1":"0")+
                (Adaptive?"1":"0")+(EfficientGraphics?"1":"0")+(LowMemory?"1":"0")+
                (PauseOnWindow?"":"0")+"|end");
            bool created=false;
            try {
                using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    created=true;
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path)) {
                    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
                    File.Replace(pending,path,null);
                } else File.Move(pending,path);
                created=false;
                return true;
            } finally { if(created)File.Delete(pending); }
        } catch(Exception e) { if(!FileError(e))throw; return false; }
    }
}
