using System;
using System.Drawing;

// The companion partial class comes from the RC28 decision fixtures.
sealed partial class Compare29 {
    static void PixelEdges(){
        int tests=pairs;
        for(int axis=0;axis<2;axis++)for(int d=-4;d<=4;d++)
        foreach(int style in new[]{0,Tool,Layered,Tool|ForceApp,NoRedirect,Tool|Layered})
        foreach(int flags in new[]{0,8,16,32,64,128,256,768,1024})
        for(int kind=0;kind<4;kind++){
            bool x=axis==0;
            var outer=new Rectangle(x?Work.Right-6:Work.Left+3,x?Work.Top+1:Work.Bottom-6,60,60);
            W w=Make(outer,style);
            w.flags=flags;w.region=kind;
            w.frame=Rectangle.FromLTRB(outer.Left+(x?6+d:2),outer.Top+(x?2:6+d),outer.Right-2,outer.Bottom-2);
            w.shape=Rectangle.FromLTRB(x?6-d:1,x?1:6-d,55,55);
            windows=new[]{w,Make(new Rectangle(Work.Left,Work.Top,1,1),0)};
            Pair();
        }
        // DWM failure still falls back to outer bounds for the app rule.
        var one=Make(new Rectangle(Work.Right-1,Work.Top,80,60),Layered);
        one.frame.Offset(1,0);windows=new[]{one};
        Pair();Check(Read(New,true,true)==0,"invisible border");
        windows[0].flags=32;Pair();Check(Read(New,true,true)==4,"frame fallback");
        windows[0].region=2;windows[0].shape=new Rectangle(1,0,79,60);
        Pair();Check(Read(New,true,false)==0,"clipped on second display");
        windows[0].shape=new Rectangle(0,0,1,1);
        Pair();Check(Read(New,true,true)==4,"clipped single pixel");
        // The region origin is outer, not the smaller DWM frame.
        var shifted=Make(new Rectangle(Work.Left-12,Work.Top-9,80,80),0);
        shifted.frame.Inflate(-4,-4);shifted.region=2;
        shifted.shape=new Rectangle(11,8,1,1);windows=new[]{shifted};
        Pair();Check(Read(New,true,true)==0,"outer origin offscreen");
        windows[0].shape=new Rectangle(12,9,1,1);
        Pair();Check(Read(New,true,true)==4,"outer origin visible");
        // Continue scanning after the fragment cap, including complex regions.
        windows=new W[258];
        for(int i=0;i<256;i++)windows[i]=Make(new Rectangle(Work.Left+1+i*2,Work.Top,1,Work.Height),Tool);
        shifted.region=3;windows[256]=shifted;windows[257]=shifted;
        Pair();Check(Read(New,true,true)==0,"offscreen after budget");
        windows[257].shape=new Rectangle(12,9,1,1);
        Pair();Check(Read(New,true,true)==4,"visible after budget");
        Check(Read(New,true,false)==4 && Read(New,false,true)==0,"budget in full scan");
        Console.WriteLine("PASS RC29 edge and region comparisons={0}, total paired scans={1}",pairs-tests,pairs);
    }
    static void Measure(string name,bool clipped){
        var visible=Make(new Rectangle(Work.Left,Work.Top,60,60),0);
        windows=new W[clipped?13:1];
        for(int i=0;i<windows.Length-1;i++){
            var w=Make(new Rectangle(Work.Right-4,Work.Top,100,60),Layered);
            if(i%2==0)w.frame=new Rectangle(Work.Right,Work.Top,92,60);
            else{w.shape=new Rectangle(4,0,96,60);w.region=2;}
            windows[i]=w;
        }
        windows[windows.Length-1]=visible;
        Pair();
        int pass=0;
        foreach(Scan scan in new[]{Old,New}){
            for(int i=0;i<500;i++)Read(scan,true,true);
            localCalls=reads=classes=dwm=clip=surfaces=alphaReads=0;
            int total=0;
            for(int i=0;i<12000;i++)total+=Read(scan,true,true);
            Console.WriteLine("RC{0} {1} loops=12000 visits={2} classes={3} dwm={4} regions={5} ownerPID={6} alpha={7} selfPID={8}",
                              28+pass,name,reads,classes,dwm,clip,surfaces,alphaReads,localCalls);
            Check(total==48000 && reads==12000*windows.Length && dwm==2*reads && classes==reads,"measurement validity");
            Check(localCalls==(pass==0?surfaces:0),"current process id was not reused");
            Check(surfaces==12000*(pass==0&&clipped?7:1) && alphaReads==surfaces-12000,"application calls");
            Check(clip==12000*(clipped?(pass==0?13:7):1),"region calls");
            pass++;
        }
    }
    static void Main(){
        NativeName=IntPtr.Zero;
        Decisions();Storage();PixelEdges();
        Measure("ordinary",false);Measure("cross-display",true);
        Console.WriteLine("PASS RC29 scan comparisons and scripted query counts");
    }
}
