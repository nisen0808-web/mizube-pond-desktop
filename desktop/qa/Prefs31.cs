// Compile with src\DesktopPreferences.cs. All writes target a fresh test folder.
using System;
using System.IO;
using System.Text;

class Prefs31
{
    static int checks;
    static void Require(bool ok,string what) {
        if(!ok)throw new InvalidOperationException(what);
        ++checks;
    }
    static void Defaulted(string path) {
        var p=DesktopPreferences.Load(path);
        Require(p.Cap==120 && !p.Panorama && p.Monitor==null && p.EvenCadence &&
            !p.Adaptive && !p.EfficientGraphics && !p.LowMemory && p.PauseOnWindow,"Expected defaults");
    }
    static void Main() {
        string folder=Path.Combine(Path.GetTempPath(),"Mizube-Prefs-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(folder,"display.v1");
        string marker=Path.Combine(folder,"login-configured.v1");
        try {
            Defaulted(null);
            Defaulted(path);
            Require(!Directory.Exists(folder),"Read created a directory");
            var p=new DesktopPreferences();
            Require(!p.Save(null) && !p.Save(marker),"Invalid destination");
            Require(p.Save(path),"Create");
            Defaulted(path);
            File.WriteAllText(marker,"unchanged");
            File.WriteAllText(path,@"Mizube1|144|1|\\.\DISPLAY12|end",new UTF8Encoding(false));
            var old=DesktopPreferences.Load(path);
            Require(old.Cap==144 && old.Panorama && old.Monitor==@"\\.\DISPLAY12" && old.EvenCadence &&
                !old.Adaptive && !old.EfficientGraphics,"RC1 preference migration");
            File.WriteAllText(path,"Mizube2|60|0||011|end",new UTF8Encoding(false));
            var draft=DesktopPreferences.Load(path);
            Require(draft.Cap==60 && !draft.EvenCadence && draft.Adaptive && draft.EfficientGraphics && !draft.LowMemory,"older flags");
            File.WriteAllText(path,"Mizube3|144|1||0111|end",new UTF8Encoding(false));
            var priorRelease=DesktopPreferences.Load(path);
            Require(old.PauseOnWindow && draft.PauseOnWindow && priorRelease.PauseOnWindow &&
                    priorRelease.LowMemory && priorRelease.Cap==144,"older preferences enable window pause");
            for(int bits=0;bits<32;bits++){
                p.PauseOnWindow=(bits&16)!=0;
                p.LowMemory=(bits&8)!=0;
                p.EvenCadence=(bits&1)!=0;p.Adaptive=(bits&2)!=0;p.EfficientGraphics=(bits&4)!=0;
                Require(p.Save(path),"Save flags");
                var cfg=DesktopPreferences.Load(path);
                Require(cfg.EvenCadence==p.EvenCadence && cfg.Adaptive==p.Adaptive &&
                        cfg.EfficientGraphics==p.EfficientGraphics && cfg.LowMemory==p.LowMemory &&
                        cfg.PauseOnWindow==p.PauseOnWindow,"Restore flags");
            }
            foreach(int cap in DesktopPreferences.Rates)foreach(bool panorama in new[]{false,true})
            foreach(string monitor in new[]{null,"",@"\\.\DISPLAY1",@"\\.\DISPLAY12"}) {
                p.Cap=cap;p.Panorama=panorama;p.Monitor=monitor;
                Require(p.Save(path),"Replace");
                var q=DesktopPreferences.Load(path);
                Require(q.Cap==cap && q.Panorama==panorama &&
                    q.Monitor==(String.IsNullOrEmpty(monitor)?null:monitor),"Round trip");
            }
            File.WriteAllText(path,"Mizube3|999|1||0111|end",new UTF8Encoding(false));
            Defaulted(path);
            Require(p.Save(path),"Restore test record after rejecting a stale rate");
            string prior=File.ReadAllText(path);
            using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)) {
                p.Cap=60;
                Require(!p.Save(path),"Locked file was replaced");
                Defaulted(path);
            }
            Require(File.ReadAllText(path)==prior,"Lost last valid record");
            Require(Directory.GetFiles(folder,"*.tmp").Length==0,"Leaked temporary file");
            p.Cap=999;
            Require(!p.Save(path),"Invalid cap");
            p.Cap=60;
            foreach(string bad in new[]{@"\\.\DISPLAY0",@"\\.\DISPLAY02",@"\\.\DISPLAY",
                    @"\\.\DISPLAY1\abc","name","|end","123\n","/path",new string('x',64)}) {
                p.Monitor=bad;
                Require(!p.Save(path),"Invalid monitor");
                Require(File.ReadAllText(path)==prior,"Invalid write disturbed settings");
            }
            foreach(string bad in new[]{"","Mizube1|60|1|","Mizube1|60|1||end|extra",
                    "Mizube1|60|1||end\n","Mizube1|060|1||end","Mizube1|60|true||end",
                    @"Mizube1|60|1|\\.\DISPLAY-1|end","Mizube1|999|1||end",
                    "Mizube2|60|1||end","Mizube2|60|1||11|end","Mizube2|60|1||1Q0|end",
                    "Mizube2|60|1||111|","Mizube2|60|1||1100|end","Mizube3|60|1||111|end","Mizube3|60|1||10F0|end",
                    "Mizube4|60|1||1100|end","Mizube4|60|1||11002|end",new string('x',200)}) {
                File.WriteAllText(path,bad,new UTF8Encoding(false));
                Defaulted(path);
            }
            File.WriteAllBytes(path,new byte[]{0xff,0xfe,0xff}); Defaulted(path);
            p.Monitor=null;
            Require(p.Save(path) && DesktopPreferences.Load(path).Cap==60,"Recovery");
            Require(File.ReadAllText(marker)=="unchanged","Touched login marker");
            Console.WriteLine("PASS Prefs31: {0} checks",checks);
        } finally {
            if(File.Exists(marker))File.Delete(marker);
            if(File.Exists(path))File.Delete(path);
            if(Directory.Exists(folder))Directory.Delete(folder);
        }
    }
}
