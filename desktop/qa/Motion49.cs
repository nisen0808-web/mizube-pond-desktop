using System;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;

// Render in presentation order without interpreting WARP speed as GPU FPS.
public sealed unsafe partial class Renderer {
    static readonly double[] centers49={8,83,153,228,65,65.71,67.7,72.4,213.25,388.6,392.6,51,99.3,147.7,30,300,900,1800};
    static readonly string[] clips49={"local-east","local-west","express-east","express-west","landing","perched","gaze","yawn","shake","rise","body","turn","dive","shore","ripples","rail-loop","meadow-loop","sky-loop"};
    static int Delta49(byte[] a,byte[] b,int x0,int y0,int x1,int y1){
        int n=0;
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
            int at=4*(y*960+x);
            if(a[at]!=b[at] || a[at+1]!=b[at+1] || a[at+2]!=b[at+2])n++;
        }
        return n;
    }
    // Inspect per-pair change counts as well as full hashes. Allows slight
    // natural variation while catching a completely frozen adjacent frame
    // or an isolated scene-wide step far larger than its neighbours.
    static bool Smooth49(int[] values){
        int[] sorted=(int[])values.Clone();
        Array.Sort(sorted);
        return sorted[0]>0 && sorted[sorted.Length-1]<=4L*sorted[sorted.Length/2];
    }
    public static int Main(string[] args){
        int[] trace=new int[]{100,105,110,99,102,96,101,99,98,104,98,97};
        if(!Smooth49(trace))throw new Exception("Healthy series");
        trace[4]=0;
        if(Smooth49(trace))throw new Exception("Duplicate frame accepted");
        trace[4]=700;
        if(Smooth49(trace))throw new Exception("Single-frame spike accepted");
        Console.WriteLine("PASS RC48 synthetic duplicate and spike rejected");
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        ForceSoftware=true;Panorama=false;
        int total=0;
        using(var file=new StreamWriter(args[0]))
        using(var hash=SHA256.Create()){
            foreach(bool cached in new bool[]{false,true}){
                EfficientGraphics=cached;
                using(var r=new Renderer(IntPtr.Zero,960,270,false,null,false)){
                    if(!r.Software)throw new Exception("Expected WARP");
                    if(cached)r.Software=false;
                    try{
                        byte[] a=null,b=null;
                        for(int m=0;m<centers49.Length;m++){
                            int[] pairs49=new int[12];double center=centers49[m];int changed=0,local=0,water=0,max=0;
                            for(int i=-6;i<=6;i++){
                                double t=center+i/120.0;
                                r.Draw(t,t,false);
                                b=r.Capture(b);
                                if(b.Length!=960*270*4)throw new Exception("Readback");
                                if(i>-6){
                                    int d=Delta49(a,b,0,0,960,270);
                                    pairs49[i+5]=d;
                                    if(d>0)changed++;
                                    max=Math.Max(max,d);
                                    local+=m<4?Delta49(a,b,0,67,960,109):m<11?Delta49(a,b,135,146,241,229):m<14?Delta49(a,b,265,221,404,270):d;
                                    water+=Delta49(a,b,0,129,960,177);
                                }
                                file.WriteLine("{0} {1} {2} {3}",cached,clips49[m],i,BitConverter.ToString(hash.ComputeHash(b)).Replace("-",""));
                                total++;
                                var tmp=a;a=b;b=tmp;
                            }
                            if(!Smooth49(pairs49) || changed!=12 || water==0 || local==0)throw new Exception("Stationary region: "+clips49[m]);
                            Console.WriteLine("MOTION49 {0} cached={1} pairs={2}/12 region={3} water={4} maxDelta={5}",clips49[m],cached,changed,local,water,max);
                        }
                    }finally{r.Software=true;}
                }
            }
        }
        if(total!=468)throw new Exception("Sample count");
        Console.WriteLine("PASS RC48 WARP motion 18 clips x 13 samples x 2 paths, total="+total);
        return 0;
    }
}
