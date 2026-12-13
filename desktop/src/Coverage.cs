using System;
using System.Drawing;
using System.Runtime.InteropServices;

public static partial class Host {
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int WindowFrame(IntPtr hwnd,int attribute,out RC value,int bytes);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int CloakState(IntPtr hwnd,int attribute,out int value,int bytes);

    // Use a single opaque frame covering this monitor. A maximized window on
    // the other monitor, or a collection of partial windows, is insufficient.
    static bool CoversWorkArea(Rectangle area,Rectangle frame,int exStyle,bool cloaked){
        if(area.Width<=0 || area.Height<=0 || cloaked)return false;
        if((exStyle & (Transparent|Layered|NoActivate))!=0)return false;
        return frame.Contains(area);
    }
    static bool Covered(IntPtr iconRoot,Rectangle area){
        bool covered=false;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(h==iconRoot)return false;
            if(!IsWindowVisible(h)||IsIconic(h))return true;
            int style=GetWindowLong(h,-20);
            RC r;
            if(!GetWindowRect(h,out r) ||
               !CoversWorkArea(area,Rectangle.FromLTRB(r.l,r.t,r.r,r.b),style,false))return true;
            string type=Class(h);
            if(type=="Progman" || type=="WorkerW" || type=="SHELLDLL_DefView" ||
               type=="Shell_TrayWnd" || type=="Shell_SecondaryTrayWnd")return true;
            int cloaked;
            // A hidden virtual desktop or invisible resize border is not coverage.
            if(CloakState(h,14,out cloaked,4)!=0 || cloaked!=0)return true;
            if(WindowFrame(h,9,out r,16)!=0)return true;
            if(!CoversWorkArea(area,Rectangle.FromLTRB(r.l,r.t,r.r,r.b),style,false))return true;
            if(!Follows(h,iconRoot))return true;
            covered=true;return false;
        },Z);
        return covered;
    }
}
