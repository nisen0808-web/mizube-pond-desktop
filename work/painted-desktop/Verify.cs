using System;
using System.IO;
internal static class Verify {
    static void Check(bool truth,string what) { if(!truth)throw new Exception(what);Console.WriteLine("PASS "+what); }
    static void Main(string[] args) {
        string dir=Path.GetFullPath(args[0]),exe=Path.Combine(dir,"fixture.exe"),file=Path.Combine(dir,"source","old.scene");
        Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,"previous");
        string target=Path.Combine(dir,"pond","project.json"),html=Path.Combine(Path.GetDirectoryName(target),"index.html");
        Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllText(target,"{\"file\":\"index.html\"}");File.WriteAllText(html,"ok");
        string record=Path.Combine(dir,"rollback.json"),log=Path.Combine(dir,"commandlog.txt"),state=Path.Combine(dir,"selected.txt");
        var engine=new Engine(exe,0);
        engine.Select(file);
        Wallpaper.Run(engine,"apply",target,record);
        Check(File.Exists(record)&&engine.Current()==target,"apply and durable previous");
        int count=File.ReadAllLines(log).Length;
        File.WriteAllText(state,html);
        Wallpaper.Run(engine,"apply",target,record);
        Check(File.ReadAllLines(log).Length==count,"manifest and HTML equivalence, idempotent reapply");
        Wallpaper.Run(engine,"restore",target,record);
        Check(engine.Current()==file&&!File.Exists(record),"original restored");
        File.WriteAllText(Path.Combine(dir,"blank.txt"),"");
        Wallpaper.Run(engine,"apply",target,record);
        Check(engine.Current()==target,"read-only config fallback with blank stdout");
        string other=Path.Combine(dir,"manual.mp4");File.WriteAllText(other,"other");engine.Select(other);
        Wallpaper.Run(engine,"restore",target,record);
        Check(engine.Current()==other,"independent user choice preserved");
        engine.Select("");
        Wallpaper.Run(engine,"apply",target,record);Wallpaper.Run(engine,"restore",target,record);
        Check(engine.Current()==""&&!File.Exists(record),"initial static background restored");
        File.Delete(Path.Combine(dir,"config.json"));
        bool refused=false;
        try{Wallpaper.Run(engine,"apply",target,record);}catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(record),"no selection or config, no switch");
        engine.Select(file);File.WriteAllText(Path.Combine(dir,"fail.txt"),"");
        refused=false;
        try{Wallpaper.Run(engine,"apply",target,record);}catch(InvalidOperationException){refused=true;}
        Check(refused&&engine.Current()==file&&File.Exists(record),"host refused switch; prior state preserved");
    }
}
