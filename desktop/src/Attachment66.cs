using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

public static partial class Host {
    // A failure of our own hidden child is distinct from a missing shell or a
    // device reset. Nothing here reparents an existing HWND or changes Explorer.
    sealed class LayerDenied66 : InvalidOperationException {
        internal readonly IntPtr Parent;
        internal LayerDenied66(IntPtr parent,Exception e)
            :base("Windows 不允许在当前会话创建桌面图层（错误 5）。请在正常登录的桌面中启动。",e){
            Parent=parent;
        }
    }
    internal sealed class AttachRetry66 {
        IntPtr denied;
        internal bool Repeat(IntPtr parent){
            bool repeat=parent!=Z && denied==parent;
            denied=parent;
            return repeat;
        }
    }
    static void HiddenSurface66(Desk d,Rectangle bounds){
        using(var probe=new Surface(d,bounds)){
            if(!d.Contains(probe.Handle) || IsWindowVisible(probe.Handle))
                throw new InvalidOperationException("无法确认不可见桌面图层。");
        }
    }
    // No mutex, scene, tray, preferences writes or shell requests. The launcher
    // must see a successful exit before changing either setting or signalling Stop.
    static int Preflight66(){
        try{
            var desk=Desk.Locate(FindWindow("Progman",null));
            if(desk==null || !desk.Ready)return 3;
            var prefs=DesktopPreferences.Load(DesktopPreferences.DefaultPath);
            var screen=Display(prefs.Monitor);
            if(screen==null)return 3;
            HiddenSurface66(desk,screen.Bounds);
            return 0;
        }catch(LayerDenied66){return 5;}
        catch(UnauthorizedAccessException){return 5;}
        catch(Win32Exception e){return e.NativeErrorCode==5?5:1;}
        catch(InvalidOperationException){return 3;}
        catch(Exception){return 1;}
    }
}
