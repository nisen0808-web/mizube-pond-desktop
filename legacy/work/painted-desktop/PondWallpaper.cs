using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class DesktopRecord {
    public string Original { get; set; }
    public string Installed { get; set; }
}

internal sealed class Engine {
    public readonly string Exe;
    readonly string config;
    readonly int monitor;
    internal const string Unavailable = "没有取得 Wallpaper Engine 的当前壁纸。请先在 Windows 通知区启动 Wallpaper Engine，再运行桌面入口。";

    public Engine(string exe, int display) {
        Exe = exe;
        config = Path.Combine(Path.GetDirectoryName(exe), "config.json");
        monitor = display;
    }

    public static string RunningHost() {
        int session = Process.GetCurrentProcess().SessionId;
        foreach (string name in new[] { "wallpaper64", "wallpaper32" }) {
            foreach (Process process in Process.GetProcessesByName(name)) {
                using (process) {
                    try {
                        if (process.SessionId == session && File.Exists(process.MainModule.FileName))
                            return process.MainModule.FileName;
                    } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                }
            }
        }
        throw new InvalidOperationException(Unavailable);
    }

    public string Control(string command, int timeout) {
        var start = new ProcessStartInfo(Exe, "-control " + command + " -monitor " + monitor) {
            WorkingDirectory = Path.GetDirectoryName(Exe), CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        using (Process process = Process.Start(start)) {
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeout)) {
                try { process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                return null;
            }
            if (process.ExitCode != 0 || !output.Wait(500) || !errors.Wait(500)) return null;
            return output.Result.Trim('\uFEFF','\0','\r','\n',' ','"');
        }
    }

    static IDictionary<string,object> Dict(object value) {
        return value as IDictionary<string,object>;
    }

    static object Field(object obj, string key) {
        var map = Dict(obj);
        object value;
        return map != null && map.TryGetValue(key, out value) ? value : null;
    }

    // Configuration is a read-only fallback for hosts that do not echo their IPC output.
    public string Saved() {
        try {
            if (!File.Exists(config)) return null;
            var map = Dict(new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(File.ReadAllText(config)));
            if (map == null) return null;
            var accounts = map.Where(kv => Field(Field(kv.Value, "general"), "wallpaperconfig") != null).ToArray();
            var matching = accounts.Where(kv => String.Equals(kv.Key, Environment.UserName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matching.Length != 0) accounts = matching;
            if (accounts.Length != 1) return null;
            var state = Field(Field(accounts[0].Value, "general"), "wallpaperconfig");
            var selected = Dict(Field(state, "selectedwallpapers"));
            if (selected == null) return null;
            if (selected.Count == 0 && monitor == 0) return "";
            var selection = Field(selected, "Monitor" + monitor);
            var previous = Field(selection, "file") as string;
            return previous != null && Path.IsPathRooted(previous) ? Path.GetFullPath(previous) : null;
        } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
          catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
    }

    static string ParseReply(string text) {
        if (text == null || text.Length == 0) return text;
        foreach (string line in text.Split(new[]{'\n','\r'}, StringSplitOptions.RemoveEmptyEntries).Reverse()) {
            string path = line.Trim().Trim('"');
            if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        }
        return null;
    }

    public string Current() {
        string live = ParseReply(Control("getWallpaper", 1600));
        // Some GUI builds return no stdout even with an active file.
        return !String.IsNullOrEmpty(live) ? live : Saved();
    }

    public bool Confirm(string target) {
        var elapsed = Stopwatch.StartNew();
        do {
            if (Wallpaper.Same(Current(), target)) return true;
            Thread.Sleep(200);
        } while (elapsed.ElapsedMilliseconds < 5000);
        return false;
    }

    public void Select(string file) {
        string command = file.Length == 0 ? "removeWallpaper" : "openWallpaper -file \"" + file + "\"";
        Control(command, 4000);
        if (!Confirm(file))
            throw new InvalidOperationException("Wallpaper Engine 尚未确认切换。可以在通知区查看当前壁纸；原壁纸记录已保留。");
    }
}

internal static class Wallpaper {
    static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public static bool Same(string first, string second) {
        if (first == null || second == null) return false;
        if (first.Length == 0 || second.Length == 0) return first == second;
        first = Path.GetFullPath(first); second = Path.GetFullPath(second);
        if (Paths.Equals(first, second)) return true;
        if (!Paths.Equals(Path.GetDirectoryName(first), Path.GetDirectoryName(second))) return false;
        string manifest = Paths.Equals(Path.GetFileName(first),"project.json") ? first : Paths.Equals(Path.GetFileName(second),"project.json") ? second : null;
        if (manifest == null || !File.Exists(manifest)) return false;
        var obj = Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(manifest));
        object value;
        if (!obj.TryGetValue("file", out value) || !(value is string)) return false;
        string entry = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest),(string)value));
        return Paths.Equals(entry, Paths.Equals(first,manifest) ? second : first);
    }

    public static void Run(Engine engine, string action, string target, string record) {
        DesktopRecord remembered = File.Exists(record) ? Json.Deserialize<DesktopRecord>(File.ReadAllText(record)) : null;
        if (remembered != null && (remembered.Original == null || String.IsNullOrEmpty(remembered.Installed)))
            throw new IOException("还原记录不完整。可以在 Wallpaper Engine 中手动选择原壁纸。");
        if (action == "restore" && remembered == null) { Console.WriteLine("这块屏幕没有水边日和的还原记录。"); return; }
        string current = engine.Current();
        if (current == null) throw new InvalidOperationException(Engine.Unavailable);

        if (action == "restore") {
            if (!Same(current, remembered.Installed)) {
                if (Same(current,remembered.Original)) File.Delete(record);
                Console.WriteLine("当前屏幕已经选择了其他壁纸。");
                return;
            }
            if (remembered.Original.Length != 0 && !File.Exists(remembered.Original))
                throw new FileNotFoundException("原壁纸文件已移动，请在 Wallpaper Engine 中手动选择。", remembered.Original);
            engine.Select(remembered.Original);
            File.Delete(record);
            Console.WriteLine("原壁纸已恢复。");
            return;
        }
        if (Same(current,target)) { Console.WriteLine("水边日和已选中。"); return; }
        if (!File.Exists(target) || !File.Exists(Path.Combine(Path.GetDirectoryName(target), "index.html")))
            throw new FileNotFoundException("请完整解压桌面包，再打开 Set-Desktop.cmd。");
        string previous = remembered != null && Same(current,remembered.Installed) ? remembered.Original : current;
        if (previous.Length != 0 && !File.Exists(previous))
            throw new FileNotFoundException("当前壁纸的原文件不可用。可先双击 Preview.cmd 试玩。", previous);
        string temp = record + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, Json.Serialize(new DesktopRecord { Original = previous, Installed = target }), new UTF8Encoding(false));
        if (File.Exists(record)) File.Replace(temp, record, null); else File.Move(temp, record);
        engine.Select(target);
        Console.WriteLine("水边日和已设为桌面。");
    }

    static int Main(string[] args) {
        try {
            if (args.Length < 1 || args.Length > 2 || (args[0] != "apply" && args[0] != "restore"))
                throw new ArgumentException("Usage: PondWallpaper apply|restore [monitor]");
            int monitor = 0;
            if (args.Length == 2 && (!Int32.TryParse(args[1], out monitor) || monitor < 0 || monitor > 63))
                throw new ArgumentException("显示器编号从 0 开始。");
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlowerCreekSeasons");
            string record = Path.Combine(data,"previous-" + monitor + ".json");
            if (args[0] == "restore" && !File.Exists(record)) { Console.WriteLine("这块屏幕没有水边日和的还原记录。"); return 0; }
            var engine = new Engine(Engine.RunningHost(), monitor);
            Directory.CreateDirectory(data);
            using (var guard = File.Open(record + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) {
                Run(engine,args[0],Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"project.json"),record);
            }
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
