using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

public static partial class Host {
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int WindowFrame(IntPtr hwnd,int attribute,out RC value,int bytes);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int CloakState(IntPtr hwnd,int attribute,out int value,int bytes);

    [DllImport("user32.dll",ExactSpelling=true)]
    static extern int GetWindowRgnBox(IntPtr hwnd,out RC bounds);

    static bool OpaqueCandidate(int exStyle,bool cloaked){
        return !cloaked && (exStyle & (Transparent|Layered|NoActivate|NoRedirect))==0;
    }
    static bool CoversWorkArea(Rectangle area,Rectangle frame,int exStyle,bool cloaked){
        return area.Width>0 && area.Height>0 && OpaqueCandidate(exStyle,cloaked) && frame.Contains(area);
    }

    static bool DesktopOrShell(string type){
        return String.IsNullOrEmpty(type) || type=="Progman" || type=="WorkerW" ||
               type=="SHELLDLL_DefView" || type=="Shell_TrayWnd" || type=="Shell_SecondaryTrayWnd";
    }
    static bool RectangularWindow(int kind,Rectangle region,Size window){
        // Ordinary windows have no explicit region (ERROR). Never fill the
        // bounding box of a custom shape or of an empty window.
        return kind==0 || (kind==2 && region==new Rectangle(Point.Empty,window));
    }

    // Remove each intersection as up to four disjoint strips. Overlap cannot
    // count twice and a one-pixel opening anywhere keeps the scene playing.
    const int MaxFragments=256;
    static void SubtractFrame(List<Rectangle> visible,Rectangle frame){
        for(int i=visible.Count-1;i>=0;i--){
            Rectangle box=visible[i],cut=Rectangle.Intersect(box,frame);
            if(cut.Width<=0 || cut.Height<=0)continue;
            visible.RemoveAt(i);
            if(box.Top<cut.Top)visible.Add(Rectangle.FromLTRB(box.Left,box.Top,box.Right,cut.Top));
            if(box.Bottom>cut.Bottom)visible.Add(Rectangle.FromLTRB(box.Left,cut.Bottom,box.Right,box.Bottom));
            if(box.Left<cut.Left)visible.Add(Rectangle.FromLTRB(box.Left,cut.Top,cut.Left,cut.Bottom));
            if(box.Right>cut.Right)visible.Add(Rectangle.FromLTRB(cut.Right,cut.Top,box.Right,cut.Bottom));
            if(visible.Count>MaxFragments)return;
        }
    }
    static bool IntersectsVisible(List<Rectangle> visible,Rectangle frame){
        if(frame.Width<=0 || frame.Height<=0)return false;
        foreach(var part in visible)if(part.IntersectsWith(frame))return true;
        return false;
    }

    // SubtractFrame leaves disjoint rectangles. Only throttle a nonempty
    // remainder of at most 5%, never a partial or over-budget calculation.
    static bool MostlyCovered(List<Rectangle> visible,Rectangle area){
        if(visible.Count==0 || visible.Count>MaxFragments || area.Width<=0 || area.Height<=0)return false;
        long budget=(long)area.Width*area.Height/20;
        foreach(var part in visible){
            budget-=(long)part.Width*part.Height;
            if(budget<0)return false;
        }
        return true;
    }

    static bool Covered(IntPtr anchor,Rectangle area,out bool mostlyCovered){
        mostlyCovered=false;
        if(anchor==Z || area.Width<=0 || area.Height<=0)return false;
        var visible=new List<Rectangle>{area};
        // Walk only siblings above the desktop icon host or preview form.
        // Bound the walk like Follows in case the shell changes underneath us.
        IntPtr h=anchor;
        for(int n=0;n<512;n++){
            h=GetWindow(h,3); // GW_HWNDPREV
            if(h==Z || h==anchor)break;
            if(!IsWindowVisible(h) || IsIconic(h))continue;
            RC r;
            if(!GetWindowRect(h,out r))continue;
            Rectangle outer=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
            if(!IntersectsVisible(visible,outer))continue;
            int style=GetWindowLong(h,-20);
            if(!OpaqueCandidate(style,false) || DesktopOrShell(Class(h)))continue;
            int cloaked;
            if(CloakState(h,14,out cloaked,4)!=0 || cloaked!=0)continue;
            if(WindowFrame(h,9,out r,16)!=0)continue;
            // DWM bounds exclude the invisible resizing border on snapped windows.
            Rectangle frame=Rectangle.Intersect(outer,Rectangle.FromLTRB(r.l,r.t,r.r,r.b));
            if(!IntersectsVisible(visible,frame))continue;
            int kind=GetWindowRgnBox(h,out r);
            if(!RectangularWindow(kind,Rectangle.FromLTRB(r.l,r.t,r.r,r.b),outer.Size))continue;
            if(CoversWorkArea(area,frame,style,false))return true;
            SubtractFrame(visible,frame);
            if(visible.Count==0)return true;
            if(visible.Count>MaxFragments)return false;
        }
        mostlyCovered=MostlyCovered(visible,area);
        return false;
    }
}
