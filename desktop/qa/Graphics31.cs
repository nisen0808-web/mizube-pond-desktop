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
    static int Main(){
        Renderer.EfficientGraphics=false;
        using(var original=new Renderer(IntPtr.Zero,1024,288)){
            Renderer.EfficientGraphics=true;
            using(var fast=new Renderer(IntPtr.Zero,1024,288)){
                Ensure(!fast.Software,"requires hardware");
                Ensure((IntPtr)Get(original,"skyView")==IntPtr.Zero,"cache should be disabled");
                Ensure((IntPtr)Get(fast,"skyView")!=IntPtr.Zero,"cache missing");
                Ensure(((IDictionary)Get(fast,"croppedCells")).Count==6,"crop count");
                int updates=0,last=-1;
                for(int i=0;i<120;i++){
                    fast.Draw(i/120.0,false);
                    int tick=(int)Get(fast,"skyTick");
                    if(tick!=last)updates++;
                    last=tick;
                }
                Ensure(updates==30,"sky frequency");
                fast.Draw(1799.999,false);Ensure((int)Get(fast,"skyTick")==53999,"end");
                fast.Draw(1800,false);Ensure((int)Get(fast,"skyTick")==0,"wrap");
                fast.Draw(900,false);Ensure((int)Get(fast,"skyTick")==27000,"seek");
                Console.WriteLine("PASS 30 sky updates per 120 frames, wrap and seek");
                Compare(original,fast,1920,540,new double[]{0,8.3,65.5,80.1,153.45,209.1,227.45,383.65,387.1,390,399,820,1230.5,1799.9});
                Compare(original,fast,3840,2160,new double[]{5,29.1,309.811,850.812});
                Compare(original,fast,7680,2160,new double[]{8.333,153.45,384.625,388.327});
                Renderer.Panorama=true;
                Compare(original,fast,1920,1080,new double[]{6.121,387.777});
            }
        }
        return 0;
    }
}
