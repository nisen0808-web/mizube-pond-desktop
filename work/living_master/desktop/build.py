from pathlib import Path
import subprocess

out = Path(__file__).resolve().parent
workspace = out.parents[2]
pkg = out.parent / "pkg"
legacy = (workspace / "work/pond-eco-check/PondEco.cs").read_text(encoding="utf-8-sig")
old_engine = (workspace / "work/painted-desktop/PondWallpaper.cs").read_text(encoding="utf-8-sig")
engine = old_engine[old_engine.index("internal sealed class DesktopRecord"):]
engine = engine.replace('"removeWallpaper"', '"closeWallpaper"').replace('static int Main(string[] args)', 'public static int EngineAction(string[] args)')
engine = engine.replace('"FlowerCreekSeasons"', '"MizubePondRailway"').replace(
    'Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"project.json")',
    'Path.Combine(RailwayHost.SceneRoot,"project.json")')
engine = engine.replace('if(!p.WaitForExit', 'if(!p.WaitForExit')
header = '''using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
internal static class RailwayHost {
    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string SceneRoot = Path.GetFullPath(Path.Combine(Base, ".."));
    static readonly string Key = @"Local\\MizubePondRailway-" + BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(SceneRoot.ToUpperInvariant()))).Replace("-","").Substring(0,20);
    static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MizubePondRailway");
    static string LogPath { get { return Path.Combine(Data, "startup.txt"); } }
    const int Child=0x40000000, ClipSiblings=0x04000000, ClipChildren=0x02000000, NoActivate=0x08000000, Transparent=0x20;
    static bool selfTest;
    static string testRoot;
'''
layer = legacy[legacy.index("    [StructLayout"):legacy.index("    static bool Service()")]
layer = layer[:layer.index('    [DllImport("user32.dll")]static extern short GetAsyncKeyState')] + layer[layer.index("    sealed class Layer"):]
layer = layer.replace("Offscreen ecological verification", "Offscreen railway verification").replace(
    '        if(selfTest){', '        if(selfTest){\n            l.W=7680;l.H=2160;').replace(
    '        var progman=FindWindow', '        if(GetSystemMetrics(80)!=1)throw new InvalidOperationException("Multiple displays are connected. Choose the G9 in Lively or Wallpaper Engine, as described in the guide.");\n        var progman=FindWindow')
tail = (out / "Host.cs.part").read_text(encoding="utf-8-sig")
src = out / "RailwayHost.cs"
src.write_text(header + layer + tail + engine, encoding="utf-8-sig")
desktop = pkg / "host"
subprocess.run([r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe", "/nologo", "/target:exe", "/platform:x64",
    "/optimize+", "/main:RailwayHost", "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll", "/r:System.Web.Extensions.dll",
    "/r:" + str(desktop / "Microsoft.Web.WebView2.Core.dll"), "/out:" + str(desktop / "MizubeDesktop.exe"), str(src)], check=True)
