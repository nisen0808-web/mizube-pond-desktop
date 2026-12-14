// CPU only. Run beside Mizube.exe. No real windows or desktop settings are used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;

class CoverageTest {
    static T Bind<T>(string name) where T:class {
        var m=typeof(Host).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);
        return (T)(object)Delegate.CreateDelegate(typeof(T),m);
    }
    static readonly Action<List<Rectangle>,Rectangle> Cut=Bind<Action<List<Rectangle>,Rectangle>>("SubtractFrame");
    static readonly Func<List<Rectangle>,Rectangle,bool> Hits=Bind<Func<List<Rectangle>,Rectangle,bool>>("IntersectsVisible");
    static readonly Func<int,bool,bool> Opaque=Bind<Func<int,bool,bool>>("OpaqueCandidate");
    static readonly Func<int,Rectangle,Size,bool> Shape=Bind<Func<int,Rectangle,Size,bool>>("RectangularWindow");
    static readonly Func<string,bool> Shell=Bind<Func<string,bool>>("DesktopOrShell");
    static void Check(bool pass,string name){
        if(!pass)throw new Exception("Coverage: "+name);
    }
    static bool Covered(Rectangle screen,params Rectangle[] tiles){
        var visible=new List<Rectangle>{screen};
        foreach(var tile in tiles)if(Hits(visible,tile))Cut(visible,tile);
        return visible.Count==0;
    }
    static void ComparePixels(){
        // Independent oracle on a small translated screen. Every visible pixel
        // must belong to exactly one remainder, even when frames overlap.
        var rand=new Random(733);
        var screen=new Rectangle(-13,11,19,13);
        for(int k=0;k<200;k++){
            var visible=new List<Rectangle>{screen};
            var covered=new bool[screen.Width,screen.Height];
            for(int n=0;n<20;n++){
                var f=new Rectangle(rand.Next(-20,9),rand.Next(6,26),rand.Next(16),rand.Next(16));
                if(Hits(visible,f))Cut(visible,f);
                foreach(var part in visible)
                    Check(screen.Contains(part) && part.Width>0 && part.Height>0,"fragment escaped screen");
                for(int x=0;x<screen.Width;x++)for(int y=0;y<screen.Height;y++){
                    int u=x+screen.Left,v=y+screen.Top;
                    covered[x,y]|=f.Contains(u,v);
                    int count=0;
                    foreach(var part in visible)if(part.Contains(u,v))count++;
                    if(count!=(covered[x,y]?0:1))throw new Exception("pixel mismatch at trial "+k+" tile "+n);
                }
            }
        }
    }
    static void Main(){
        var a=new Rectangle(-7680,-72,7680,2088);
        var left=new Rectangle(-7680,-72,3840,2088);
        var right=new Rectangle(-3840,-72,3840,2088);
        Check(Covered(a,left,right) && Covered(a,right,left),"32:9 snapped halves");
        Check(!Covered(a,left,left,new Rectangle(0,-72,3840,2088)),"duplicate and other monitor");
        Check(!Covered(a,left,new Rectangle(-3839,-72,3840,2088)),"one pixel gap");
        Check(Covered(a,left,new Rectangle(-3920,-100,3930,2500)),"overlap and clipping");
        var top=new Rectangle(-3840,-72,3840,1044);
        var bottom=new Rectangle(-3840,972,3840,1044);
        Check(Covered(a,top,left,bottom),"three panes");
        Check(!Covered(a,left,top,new Rectangle(-3839,972,3839,1),new Rectangle(-3840,973,3840,1043)),"one pixel opening");
        foreach(int style in new[]{0x80000,0x20,0x08000000,0x00200000})
            Check(!Opaque(style|8,false),"transparent or overlay");
        Check(!Opaque(0,true) && Opaque(0,false),"cloaked");
        foreach(string name in new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","SHELLDLL_DefView",""})
            Check(Shell(name),"shell "+name);
        Check(!Shell("ApplicationWindow"),"normal class");
        var box=new Rectangle(Point.Empty,a.Size);
        Check(Shape(0,Rectangle.Empty,a.Size) && Shape(2,box,a.Size),"whole rectangles");
        Check(!Shape(1,box,a.Size) && !Shape(3,box,a.Size) && !Shape(2,left,a.Size),"empty, irregular or partial region");
        ComparePixels();
        Console.WriteLine("PASS coverage: snapped, tiled, gaps, transparency, shell, custom regions and 4000 randomized subtractions");
    }
}
