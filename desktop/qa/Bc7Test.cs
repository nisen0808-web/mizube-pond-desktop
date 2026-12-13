// csc /nologo /unsafe /optimize+ /platform:x64 /r:Mizube.exe /out:Bc7Test.exe qa\Bc7Test.cs
// Offscreen only. No windows, settings, or external encoders.
using System;
using System.Diagnostics;
using System.Reflection;

unsafe class Bc7Test {
    delegate void Encode(uint* pixels,ulong* block);
    static readonly int[] weights={0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64};
    static int Read(ulong lo,ulong hi,ref int offset,int count){
        int result=(int)(((offset>=64?hi:lo)>>(offset%64))&((1UL<<count)-1));
        offset+=count;
        return result;
    }
    static void CheckFormat(){
        var encode=(Encode)Delegate.CreateDelegate(typeof(Encode),typeof(Renderer).GetMethod("EncodeBlock",BindingFlags.Static|BindingFlags.NonPublic));
        uint* pixels=stackalloc uint[16];
        ulong* block=stackalloc ulong[2];
        for(int channel=0;channel<3;channel++)for(int reversed=0;reversed<2;reversed++){
            for(int i=0;i<16;i++){
                uint value=(uint)(reversed==0?i*17:255-i*17);
                pixels[i]=(value<<24)|(value<<(16-channel*8));
            }
            encode(pixels,block);
            int bit=0;ulong lo=block[0],hi=block[1];
            if(Read(lo,hi,ref bit,7)!=64)throw new Exception("Wrong BC7 mode");
            var endpoints=new int[8];
            for(int e=0;e<8;e++)endpoints[e]=Read(lo,hi,ref bit,7)*2;
            for(int p=0;p<2;p++){
                int low=Read(lo,hi,ref bit,1);
                for(int i=p;i<8;i+=2)endpoints[i]+=low;
            }
            for(int i=0;i<16;i++){
                int f=weights[Read(lo,hi,ref bit,i==0?3:4)];
                for(int j=0;j<4;j++){
                    int v=(endpoints[2*j]*(64-f)+endpoints[2*j+1]*f+32)>>6;
                    int expected=(int)(pixels[i]>>(j==3?24:16-8*j))&255;
                    if(Math.Abs(v-expected)>3)throw new Exception("BC7 RGBA or anchor");
                }
            }
            if(bit!=128)throw new Exception("Incorrect bit count");
        }
    }
    static Renderer Load(bool compress){
        Renderer.UseBc7=compress;
        var watch=Stopwatch.StartNew();
        var r=new Renderer(IntPtr.Zero,1920,540);
        Console.WriteLine("BC7={0} WARP={1} load={2}ms textures={3} theoreticalBytesSaved={4}",
            compress,r.Software,watch.ElapsedMilliseconds,r.Bc7Textures,r.Bc7BytesSaved);
        return r;
    }
    static int Main(string[] args){
        CheckFormat();
        Renderer.EfficientGraphics=Array.IndexOf(args,"--efficient")>=0;
        Renderer.ForceSoftware=Array.IndexOf(args,"--warp")>=0;
        using(var a=Load(false))
        using(var b=Load(true)){
            if(a.Bc7Textures!=0)throw new Exception("Unexpected default compression");
            if(b.Software && b.Bc7Textures!=0)throw new Exception("WARP fallback");
            if(b.Bc7Textures==0){
                Console.WriteLine("No compatible hardware. Uncompressed fallback.");
                return b.Software?0:3;
            }
            foreach(int width in new int[]{1920,3840,7680}){
                int h=width*9/32;
                a.Resize(width,h);b.Resize(width,h);
                byte[] reference=null,compressed=null;
                long squared=0,changed=0,pixels=0;int peak=0;
                foreach(double t in new[]{4.25,7.4,75.21,209.11}){
                    a.Draw(t,false);b.Draw(t,false);
                    reference=a.Capture(reference);compressed=b.Capture(compressed);
                    for(int i=0;i<reference.Length;i+=4){
                        bool different=false;
                        for(int c=0;c<3;c++){
                            int d=Math.Abs(reference[i+c]-compressed[i+c]);
                            if(d!=0)different=true;
                            peak=Math.Max(d,peak);squared+=d*d;
                        }
                        if(different)changed++;
                        pixels++;
                    }
                }
                Console.WriteLine("{0}x{1} changed={2}/{3} RMS={4:F4} changedPixelRMS={5:F2} max={6}",
                    width,h,changed,pixels,Math.Sqrt(squared/(3.0*pixels)),Math.Sqrt(squared/(3.0*Math.Max(1,changed))),peak);
                if(changed==0 || changed>pixels/20)throw new Exception("Unexpected change coverage");
            }
        }
        return 0;
    }
}
