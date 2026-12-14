// csc /platform:x64 /optimize+ /r:Mizube.exe /out:Graphics31.exe qa\Graphics31.cs
using System;
using System.Reflection;
using System.Collections;
using System.Diagnostics;

class Graphics31 {
    static object Get(Renderer r,string field){
        return typeof(Renderer).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(r);
    }
    static void Ensure(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static void Compare(Renderer a, Renderer b,int w,int h,double[] times){
        a.Resize(w,h);b.Resize(w,h);
        byte[] x=null,y=null;
        long sum=0,different=0,over=0;
        int peak=0;
        foreach(double t in times){
            a.Draw(t,false);b.Draw(t,false);
            x=a.Capture(x);y=b.Capture(y);
            for(int i=0;i<x.Length;i+=4){
                bool differs=false;
                for(int j=0;j<3;j++){
                    int error=Math.Abs(x[i+j]-y[i+j]);
                    sum+=error;
                    if(error!=0)differs=true;
                    if(error>peak)peak=error;
                    if(error>8)over++;
                }
                if(differs)different++;
                Ensure(x[i+3]==y[i+3],"alpha mismatch");
            }
        }
        double n=(double)w*h*times.Length;
        Console.WriteLine("{0}x{1} {2} frames, changed pixels {3:F4}%, mean RGB delta {4:F6}/255, max {5}, channels above 8: {6:F6}%",w,h,times.Length,100*different/n,sum/(n*3),peak,over*100/(n*3));
        Ensure(sum/(n*3)<1 && over/(n*3)<.01,"unexpected image change");
    }
    // Hold the stage still while advancing the sky. Measure the actual
    // picture against this build's per-frame sky and an uninterpolated hold.
    static void SkyMotion(Renderer original,Renderer fast){
        const int width=7680,height=2160;
        original.Resize(width,height);fast.Resize(width,height);
        byte[] reference=null,hold=null,blend=null;
        long error=0,heldError=0,changes=0;
        foreach(double start in new[]{23.0,1799+14.0/15,0.0,900.0}){
            double at=start+7.0/120;
            fast.Draw(7,start,false);hold=fast.Capture(hold);
            fast.Draw(7,at,false);blend=fast.Capture(blend);
            original.Draw(7,at,false);reference=original.Capture(reference);
            Ensure(Math.Abs((float)Get(fast,"skyMix")-.875)<.0001,"sky interpolation phase");
            for(int i=0;i<width*576*4;i++){
                error+=Math.Abs(reference[i]-blend[i]);
                heldError+=Math.Abs(reference[i]-hold[i]);
                if(hold[i]!=blend[i])changes++;
            }
            // Same time after jumping away must produce the same frame,
            // including reflections in the right-hand margin.
            fast.Draw(7,at+245,false);fast.Draw(7,at,false);
            fast.Capture(hold);
            for(int i=0;i<hold.Length;i++)if(hold[i]!=blend[i])throw new Exception("stale sky on seek");
        }
        Console.WriteLine("sky RGB absolute error: hold={0} interpolated={1} changed channels={2}",heldError,error,changes);
        Ensure(changes>0 && error<heldError,"sky motion not improved");
    }
    static int Main(){
        Renderer.EfficientGraphics=false;
        using(var original=new Renderer(IntPtr.Zero,1024,288)){
            Renderer.EfficientGraphics=true;
            using(var fast=new Renderer(IntPtr.Zero,1024,288)){
                Ensure(!fast.Software,"requires hardware");
                Ensure((IntPtr)Get(original,"skyView")==IntPtr.Zero,"cache should be disabled");
                fast.Draw(0,false);
                Ensure((IntPtr)Get(fast,"skyView")!=IntPtr.Zero,"cache missing");
                Ensure(((IDictionary)Get(fast,"croppedCells")).Count==6,"crop count");
                int updates=0,last=-1;
                for(int i=0;i<120;i++){
                    fast.Draw(i/120.0,false);
                    int tick=(int)Get(fast,"skyTick");
                    if(tick!=last)updates++;
                    last=tick;
                }
                Ensure(updates==15,"sky frequency");
                fast.Draw(1799.999,false);Ensure((int)Get(fast,"skyTick")==26999,"end");
                fast.Draw(1800,false);Ensure((int)Get(fast,"skyTick")==0,"wrap");
                fast.Draw(900,false);Ensure((int)Get(fast,"skyTick")==13500,"seek");
                Console.WriteLine("PASS 15 sky updates per 120 frames, wrap and seek");
                SkyMotion(original,fast);
                Compare(original,fast,1920,540,new double[]{0,8.3,65.5,80.1,153.45,209.1,227.45,383.65,387.1,390,399,820,1230.5,1799.9});
                foreach(int h in new[]{720,1080,1440,2160}){
                    int w=h*16/9;
                    fast.Resize(w,h);fast.Draw(1,false);
                    int cols=(int)Get(fast,"skyWidth"),rows=(int)Get(fast,"skyHeight");
                    double margin=3840-(float)Get(fast,"skyLeft")-1920;
                    Console.WriteLine("Fill {0}x{1}: cache {2}x{3}, guard {4:F2}, samples/s {5}",w,h,cols,rows,margin,cols*rows*15);
                    Ensure(margin>=60 && margin<=70 && cols<=w+130 && rows<=576,"crop or margin");
                    Renderer.Panorama=true;
                    fast.Draw(1,false);
                    float left=(float)Get(fast,"skyLeft"),span=(float)Get(fast,"skySpan");
                    Ensure(left<=-60 && left+span>=7740,"panorama reflection guard");
                    Renderer.Panorama=false;
                    fast.Draw(1,false);
                    Ensure((int)Get(fast,"skyWidth")==cols,"same-tick fill");
                }
                Compare(original,fast,1920,1080,new double[]{2.01,300.065,384.625,820});
                Compare(original,fast,2560,1440,new double[]{7.425,384.625});
                Compare(original,fast,3840,2160,new double[]{5,29.1,309.811,850.812});
                Compare(original,fast,7680,2160,new double[]{8.333,153.45,384.625,388.327});
                Renderer.Panorama=true;
                Compare(original,fast,1920,1080,new double[]{6.121,387.777});
            }
        }
        return 0;
    }
}
