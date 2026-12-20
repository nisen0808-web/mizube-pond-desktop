using System;
using System.Windows.Forms;
using System.Reflection;
using System.Runtime.InteropServices;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyTitle("水边的电车 · 兔兔与蝴蝶")]
[assembly: AssemblyProduct("Mizube Desktop")]
[assembly: AssemblyDescription("Summer pond | Animated desktop for Windows")]
[assembly: AssemblyVersion("3.1.0.0")]
[assembly: AssemblyInformationalVersion("3.1.0-rc.70")]
#if !SETTINGS
static class Program {
    [STAThread] public static int Main(string[] args) {
        bool saver=false;
        try {
#if TEST
            if(args.Length>0&&args[0].StartsWith("test"))return Test.Run(args);
#endif
            saver=String.Equals(System.IO.Path.GetExtension(Application.ExecutablePath),".scr",StringComparison.OrdinalIgnoreCase);
            if(saver)return Host.ScreenSaverMain(args);
            return Host.Run(args);
        }catch(Exception e){
#if TEST
            Console.Error.WriteLine(e);
#else
            if(!saver)MessageBox.Show("动态桌面未能启动。\r\n"+e.Message,"水边的电车",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
            return 1;
        }
    }
}
#endif

