using System;
using System.IO;
using System.Web.Script.Serialization;
internal static class FixtureHost {
    static int Main(string[] a) {
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string log=Path.Combine(dir,"commandlog.txt"),state=Path.Combine(dir,"selected.txt");
        string old=File.Exists(state)?File.ReadAllText(state):"";
        if(a[1]=="getWallpaper") {
            if(!File.Exists(Path.Combine(dir,"blank.txt"))) Console.Write(old);
            return 0;
        }
        if(File.Exists(Path.Combine(dir,"fail.txt"))) return 3;
        if(a[1]!="openWallpaper"&&a[1]!="removeWallpaper")return 2;
        File.AppendAllText(log,a[1]+"\n");
        string value=a[1]=="removeWallpaper"?"":a[3];
        File.WriteAllText(state,value);
        var json=new JavaScriptSerializer();
        string entry=value.Length==0?"{}":"{\"Monitor0\":{\"file\":"+json.Serialize(value)+"}}";
        File.WriteAllText(Path.Combine(dir,"config.json"),"{\"tester\":{\"general\":{\"wallpaperconfig\":{\"selectedwallpapers\":"+entry+"}}}}");
        return 0;
    }
}
