// Compile beside Mizube.exe and run offscreen. No desktop or settings changes.
using System;
using System.Drawing;

class Transitions {
    static int failures;
    static byte[] a,b;
    static void Size(Renderer r,int width){
        int height=width*9/32;
        r.Resize(width,height);
        if(a!=null && a.Length==width*height*4)return;
        a=new byte[width*height*4];b=new byte[a.Length];
    }
    static void Compare(string name,int width,Rectangle region,int limit,bool expectMotion=false) {
        int peak=0,over=0;
        for(int y=region.Top;y<region.Bottom;y++){
            for(int x=region.Left;x<region.Right;x++){
                int i=4*(width*y+x);
                int d=Math.Max(Math.Abs(a[i]-b[i]),Math.Max(Math.Abs(a[i+1]-b[i+1]),Math.Abs(a[i+2]-b[i+2])));
                peak=Math.Max(peak,d);
                if(d>=10)over++;
            }
        }
        bool ok=expectMotion ? over>=limit : peak<=limit;
        Console.WriteLine("{0} {1} {2} peak={3}, >=10={4}",ok?"PASS":"FAIL",width,name,peak,over);
        if(!ok)failures++;
    }
    static void Boundary(Renderer r,string label,Rectangle region,double t) {
        // Keep the sky fixed. At 20 microseconds of separation a change of
        // several channel levels here signals a discontinuity in the pose.
        r.Draw(t-.00001,7,false);r.Capture(a);
        r.Draw(t+.00001,7,false);r.Capture(b);
        Compare(label+" t="+t,7680,region,5);
    }
    static void Cloud(Renderer r,int width,int column,double start,int limit){
        // Keep the stage fixed and move the clouds across the horizontal seam
        // by one 15 Hz sky tick. Check the entire affected sky column.
        Size(r,width);
        r.Draw(7,start,false);r.Capture(a);
        r.Draw(7,start+1.0/15,false);r.Capture(b);
        Compare("cloud x="+column,width,new Rectangle(column,0,1,width*3/40),limit);
    }
    static void StageMotion(Renderer r,string name,Rectangle area,double start,double end){
        r.Draw(start,7,false);r.Capture(a);
        r.Draw(end,7,false);r.Capture(b);
        Compare(name+" motion",7680,area,10,true);
    }
    static int Main(){
        Renderer.Panorama=true;
        foreach(bool efficient in new[]{false,true}){
            Renderer.EfficientGraphics=efficient;
            using(var r=new Renderer(IntPtr.Zero,7680,2160)){
                if(r.Software)throw new Exception("Hardware required to exercise the sky cache");
                Console.WriteLine("Sky cache requested: "+efficient);
                Size(r,7680);
                var leaves=new Rectangle(2180,166,580,327);
                var curtain=new Rectangle(6652,738,33,75);
                var legs=new Rectangle(1060,1275,900,600);
                // A frozen or missing layer must not pass a continuity test.
                StageMotion(r,"leaves",leaves,0,2);
                StageMotion(r,"curtain",curtain,0,2);
                StageMotion(r,"legs",legs,386,392);
                // gcan3 across frames 6, 10 and 5 (including row changes).
                foreach(double t in new[]{.140652132,6.591988009,9.563168307})
                    Boundary(r,"leaves",leaves,t);
                // gdown across frames 1, 16 and 256 plus the scene loop.
                foreach(double t in new[]{.114230415,1.837708382,33.846201398,300})
                    Boundary(r,"curtain",curtain,t);
                foreach(double t in new[]{386.3755,386.9066,400.1954,401.0316})
                    Boundary(r,"legs",legs,t);
                Cloud(r,7680,5060,.13334,8);
                Cloud(r,7680,3750,.20001,8);
                Cloud(r,1920,1265,.66668,8);
                Cloud(r,1440,951,5.20001,8);
                r.Draw(7,0,false);r.Capture(a);
                r.Draw(7,45,false);r.Capture(b);
                Compare("cloud motion",1440,new Rectangle(940,0,25,108),10,true);
            }
        }
        return failures==0?0:1;
    }
}
