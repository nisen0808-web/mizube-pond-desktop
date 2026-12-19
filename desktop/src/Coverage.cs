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
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h,out uint key,out byte alpha,out uint flags);

    static bool OpaqueCandidate(int exStyle,bool cloaked){
        return !cloaked && (exStyle & (Transparent|Layered|NoActivate|NoRedirect))==0;
    }
    static bool CoversWorkArea(Rectangle area,Rectangle frame,int exStyle,bool cloaked){
        return area.Width>0 && area.Height>0 && OpaqueCandidate(exStyle,cloaked) && frame.Contains(area);
    }

    // Class names never escape the scanner. Compare the original 128-char
    // Win32 buffer in place. No class, visibility or HWND survives a poll.
    enum WindowKind28 { Shell, Popup, Ordinary }
    [DllImport("user32.dll",EntryPoint="GetClassNameW",ExactSpelling=true)]
    static extern unsafe int ReadClass28(IntPtr hwnd,char* text,int length);

    static unsafe bool NameEquals28(char* text,int length,string match){
        if(length!=match.Length)return false;
        for(int i=0;i<length;i++)if(text[i]!=match[i])return false;
        return true;
    }
    static unsafe WindowKind28 Kind28(char* text,int length){
        if(length<=0 || NameEquals28(text,length,"Progman") || NameEquals28(text,length,"WorkerW") ||
           NameEquals28(text,length,"SHELLDLL_DefView") || NameEquals28(text,length,"Shell_TrayWnd") ||
           NameEquals28(text,length,"Shell_SecondaryTrayWnd"))return WindowKind28.Shell;
        if(NameEquals28(text,length,"#32768") || NameEquals28(text,length,"tooltips_class32"))
            return WindowKind28.Popup;
        return WindowKind28.Ordinary;
    }
    static unsafe WindowKind28 ReadKind28(IntPtr hwnd){
        // Keep stackalloc out of the 512-window enumeration loop.
        const int capacity=128;
        char* text=stackalloc char[capacity];
        int length=ReadClass28(hwnd,text,capacity);
        return length<capacity ? Kind28(text,length) : WindowKind28.Shell;
    }
    static unsafe WindowKind28 TextKind28(string type){
        if(string.IsNullOrEmpty(type))return WindowKind28.Shell;
        fixed(char* text=type)return Kind28(text,type.Length);
    }
    static bool DesktopOrShell(string type){return TextKind28(type)==WindowKind28.Shell;}
    static bool AppStyle28(int style){
        const int ToolWindow=0x80,AppWindow=0x40000;
        return (style&(NoActivate|Transparent))==0 && (style&(ToolWindow|AppWindow))!=ToolWindow;
    }
    static bool AppFrame28(Rectangle area,Rectangle frame,int style,WindowKind28 kind){
        return area.Width>0 && area.Height>0 && frame.Width>0 && frame.Height>0 &&
               AppStyle28(style) && kind==WindowKind28.Ordinary && area.IntersectsWith(frame);
    }
    static bool ApplicationIntersects(Rectangle area,Rectangle frame,int style,string type){
        return AppFrame28(area,frame,style,TextKind28(type));
    }

    // Only the identity of this process is invariant. Always recheck the
    // owner of each external window; handles can be destroyed and reused.
    static class LocalProcess29 {
        internal static readonly uint Id=GetCurrentProcessId();
    }
    static bool ApplicationSurface(IntPtr h,int style){
        uint owner=Pid(h);
        if(owner==0 || owner==LocalProcess29.Id)return false;
        uint key,flags;byte alpha;
        return (style&Layered)==0 || !GetLayeredWindowAttributes(h,out key,out alpha,out flags) ||
               (flags&2)==0 || alpha!=0;
    }
    static bool RectangularWindow(int kind,Rectangle region,Size window){
        // Ordinary windows have no explicit region (ERROR). Never fill the
        // bounding box of a custom shape or of an empty window.
        return kind==0 || (kind==2 && region==new Rectangle(Point.Empty,window));
    }

    // Remove each intersection as up to four disjoint strips. Overlap cannot
    // count twice and a one-pixel opening anywhere keeps the scene playing.
    const int MaxFragments=256;
    // Only the storage is reused. A nested scan takes its own list. Return
    // on all exit paths, including a short scan or a fragment-limit exit.
    [ThreadStatic] static List<Rectangle> freeRegions28;
    static List<Rectangle> RentRegions28(Rectangle area){
        var parts=freeRegions28;
        freeRegions28=null;
        if(parts==null)parts=new List<Rectangle>(4);
        parts.Add(area);
        return parts;
    }
    static void ReturnRegions28(List<Rectangle> parts){
        if(parts==null || parts.Capacity>MaxFragments*2)return;
        parts.Clear();
        freeRegions28=parts;
    }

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
        bool ignored;
        return InspectWindows(anchor,area,false,out mostlyCovered,out ignored);
    }
    static bool InspectWindows(IntPtr anchor,Rectangle area,bool checkApps,out bool mostlyCovered,out bool hasApp){
        return ScanWindows(anchor,area,checkApps,false,out mostlyCovered,out hasApp);
    }

    // A qualifying application is enough to keep a finished still on screen.
    // Never infer full coverage from application presence alone. Delay creating
    // the fragment list until a partial opaque window must actually be cut out.
    static bool ConsiderWindow(Rectangle area,Rectangle frame,bool opaque,bool app,bool stopAtApp,
                               ref List<Rectangle> visible,out bool covered){
        covered=opaque && frame.Contains(area);
        if(covered || (stopAtApp && app))return true;
        if(!opaque || !area.IntersectsWith(frame))return false;
        if(visible==null)visible=RentRegions28(area);
        if(!IntersectsVisible(visible,frame))return false;
        SubtractFrame(visible,frame);
        covered=visible.Count==0;
        return covered || visible.Count>MaxFragments;
    }
    [DllImport("gdi32.dll",EntryPoint="CreateRectRgn",ExactSpelling=true)]
    static extern IntPtr NewRegion30(int l,int t,int r,int b);
    [DllImport("user32.dll",EntryPoint="GetWindowRgn",ExactSpelling=true)]
    static extern int CopyRegion30(IntPtr hwnd,IntPtr region);
    [DllImport("gdi32.dll",EntryPoint="RectInRegion",ExactSpelling=true)]
    static extern bool IntersectsRegion30(IntPtr region,ref RC rect);
    [DllImport("gdi32.dll",EntryPoint="DeleteObject",ExactSpelling=true)]
    static extern bool DeleteRegion30(IntPtr region);

    // Called only for an otherwise eligible application with a nonempty
    // complex bounding box overlapping this display. Never infer opacity here.
    static bool ComplexHit30(IntPtr hwnd,int style,Rectangle area,Rectangle outer,
                             Rectangle frame,RC bounds,ref IntPtr scratch){
        const int LayoutRtl=0x00400000;
        if((style&LayoutRtl)!=0)return true; // keep the previous mirrored-window rule
        Rectangle clip=Rectangle.Intersect(area,frame);
        // Windows region coordinates start at the window, not the client or
        // DWM frame. Right and bottom are exclusive, including at display edges.
        RC query=new RC{l=clip.Left-outer.Left,t=clip.Top-outer.Top,
                        r=clip.Right-outer.Left,b=clip.Bottom-outer.Top};
        if(query.l<=bounds.l && query.t<=bounds.t &&
           query.r>=bounds.r && query.b>=bounds.b)return true;
        if(scratch==Z){
            scratch=NewRegion30(0,0,0,0);
            if(scratch==Z)return true;
        }
        // Copy afresh for every HWND. An unsuccessful copy must never reuse
        // another window's shape. Fall back to the prior bounding-box result.
        int kind=CopyRegion30(hwnd,scratch);
        if(kind==1)return false;
        if(kind!=2 && kind!=3)return true;
        return IntersectsRegion30(scratch,ref query);
    }

    static bool ScanWindows(IntPtr anchor,Rectangle area,bool checkApps,bool stopAtApp,
                            out bool mostlyCovered,out bool hasApp){
        mostlyCovered=hasApp=false;
        if(anchor==Z || area.Width<=0 || area.Height<=0)return false;
        List<Rectangle> visible=null;
        IntPtr region30=Z;
        bool appsOnly=false;
        try{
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
                if(!area.IntersectsWith(outer))continue;
                int style=GetWindowLong(h,-20);
                // Both the application and opaque-coverage rules exclude these styles.
                if((style&(Transparent|NoActivate))!=0)continue;
                bool opaque=!appsOnly && OpaqueCandidate(style,false);
                // A non-opaque window can affect only the any-app rule.
                // Never discard opaque tools or menus: they can occlude pixels.
                if(!opaque && (!checkApps || hasApp || !AppStyle28(style)))continue;
                WindowKind28 type=ReadKind28(h);
                if(type==WindowKind28.Shell)continue;
                if(!opaque && type!=WindowKind28.Ordinary)continue;
                int cloaked;
                if(CloakState(h,14,out cloaked,4)!=0 || cloaked!=0)continue;
                bool framed=WindowFrame(h,9,out r,16)==0;
                // DWM bounds exclude the invisible resizing border on snapped windows.
                Rectangle frame=framed?Rectangle.Intersect(outer,Rectangle.FromLTRB(r.l,r.t,r.r,r.b)):outer;
                // The outer rectangle can cross a display solely because of
                // an invisible resize border. Reject this before the region call.
                if(frame.Width<=0 || frame.Height<=0 || !area.IntersectsWith(frame))continue;
                int kind=GetWindowRgnBox(h,out r);
                if(kind==1)continue; // NULLREGION
                // Bounds are in window coordinates, relative to outer (not
                // the DWM frame). Refine partial complex overlaps after the cheap checks.
                if(checkApps && !hasApp && type==WindowKind28.Ordinary && AppStyle28(style)){
                    if(kind==0)hasApp=ApplicationSurface(h,style);
                    else{
                        Rectangle shape=Rectangle.Intersect(frame,Rectangle.FromLTRB(
                            outer.Left+r.l,outer.Top+r.t,outer.Left+r.r,outer.Top+r.b));
                        hasApp=shape.Width>0 && shape.Height>0 && area.IntersectsWith(shape)
                               && ApplicationSurface(h,style)
                               && (kind!=3 || ComplexHit30(h,style,area,outer,frame,r,ref region30));
                    }
                }
                if(appsOnly){
                    if(hasApp)return false;
                    continue;
                }
                bool solid=opaque && framed && RectangularWindow(kind,Rectangle.FromLTRB(r.l,r.t,r.r,r.b),outer.Size);
                bool full;
                if(ConsiderWindow(area,frame,solid,hasApp,stopAtApp,ref visible,out full)){
                    if(full || hasApp || !checkApps)return full;
                    // Fragment budget exhausted. Coverage is unknown. Stop cutting
                    // rectangles, but a later ordinary window can still pause us.
                    appsOnly=true;
                }
            }
            mostlyCovered=!appsOnly && visible!=null && MostlyCovered(visible,area);
            return false;
        }finally{
            if(region30!=Z)DeleteRegion30(region30);
            ReturnRegions28(visible);
        }
    }
}
