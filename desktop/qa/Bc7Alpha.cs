// CPU-only verification of the shipping BC7 bitstream, including every mip.
// csc /unsafe /optimize+ /platform:x64 /r:System.Drawing.dll /r:Mizube.exe /out:Bc7Alpha.exe qa\Bc7Alpha.cs
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;

unsafe class Bc7Alpha {
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Static;
    delegate void Encode(uint* src,int stride,int w,int h,byte* dst,int pitch);
    delegate void Downsample(uint* src,int stride,int w,int h,uint* dst);
    static readonly Encode encode=(Encode)Delegate.CreateDelegate(typeof(Encode),typeof(Renderer).GetMethod("EncodeLevel",Hidden));
    static readonly Downsample downsample=(Downsample)Delegate.CreateDelegate(typeof(Downsample),typeof(Renderer).GetMethod("NextMip",Hidden));
    static readonly MethodInfo crop=typeof(Renderer).GetMethod("CompactAtlas",Hidden);

    // Decode the packed stream independently. Read LSB first, remembering that
    // the first selector in each stream omits its top bit (anchor texel).
    struct Reader {
        public ulong low,high;
        int pos;
        public Reader(ulong* b){low=b[0];high=b[1];pos=0;}
        public int Take(int n) {
            ulong v=pos<64 ? low>>pos : high>>(pos-64);
            if(pos<64 && pos+n>64)v|=high<<(64-pos);
            pos+=n;
            return (int)v&((1<<n)-1);
        }
        public void End(){if(pos!=128)throw new Exception("Selector bit count");}
    }
    static readonly int[] W2={0,21,43,64},W3={0,9,18,27,37,46,55,64};
    static readonly int[] W4={0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64};
    static int Mix(int x,int y,int w){return ((64-w)*x+w*y+32)>>6;}

    struct Stats {
        public long pixels,visible,bad,ghosts,mode4,mode6,square;
        public int peak;
        public void Check(uint original,int r,int g,int b,int a) {
            pixels++;
            int excess=Math.Max(r,Math.Max(g,b))-a;
            if(excess>0){bad++;peak=Math.Max(peak,excess);}
            if((original>>24)==0){
                if((r|g|b|a)!=0)ghosts++;
                return;
            }
            visible++;
            int dr=r-((int)(original>>16)&255),dg=g-((int)(original>>8)&255),db=b-((int)original&255);
            square+=dr*dr+dg*dg+db*db;
        }
        public double Psnr {get{return 10*Math.Log10(3.0*255*255*visible/Math.Max(1,square));}}
    }
    static void Inspect(uint* src,int stride,int w,int h,byte* data,int pitch,ref Stats stats){
        int* e=stackalloc int[8];
        int* index=stackalloc int[16];
        for(int y=0;y<h;y+=4)for(int x=0;x<w;x+=4){
            var bits=new Reader((ulong*)(data+(y/4)*pitch+(x/4)*16));
            int mode=bits.Take(5);
            bool split=mode==16,three=false;
            if(split){
                stats.mode4++;
                if(bits.Take(2)!=0)throw new Exception("Unexpected BC7 rotation");
                three=bits.Take(1)!=0;
                for(int i=0;i<8;i++){
                    int n=i<6?5:6,v=bits.Take(n);
                    e[i]=(v<<(8-n))|(v>>(2*n-8));
                }
                for(int i=0;i<16;i++)index[i]=W2[bits.Take(i==0?1:2)];
            }else{
                if(mode!=0 || bits.Take(2)!=2)throw new Exception("Unexpected BC7 mode");
                stats.mode6++;
                for(int i=0;i<8;i++)e[i]=bits.Take(7)*2;
                for(int i=0;i<2;i++){
                    int p=bits.Take(1);
                    for(int c=i;c<8;c+=2)e[c]+=p;
                }
            }
            for(int i=0;i<16;i++){
                int n=split?3:4;
                int t=(split?W3:W4)[bits.Take(i==0?n-1:n)];
                int px=x+(i&3),py=y+(i>>2);
                if(px>=w || py>=h)continue;
                int rgb=split&&!three?index[i]:t;
                int alpha=split&&three?index[i]:t;
                stats.Check(src[py*stride+px],Mix(e[0],e[1],rgb),Mix(e[2],e[3],rgb),
                            Mix(e[4],e[5],rgb),Mix(e[6],e[7],alpha));
            }
            bits.End();
        }
    }
    static Stats Scan(Bitmap bitmap,string label){
        var pixels=bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        var stats=new Stats();
        try{
            int w=pixels.Width,h=pixels.Height,stride=pixels.Stride/4;
            int size=(w/2)*(h/2);
            fixed(byte* data=new byte[((w+3)/4)*((h+3)/4)*16])
            fixed(uint* mips=new uint[size*2]){
                uint* src=(uint*)pixels.Scan0;
                for(int level=0;;level++){
                    int pitch=((w+3)/4)*16;
                    encode(src,stride,w,h,data,pitch);
                    Inspect(src,stride,w,h,data,pitch,ref stats);
                    if(level==0)Console.WriteLine("{0} top: RGB>A={1}, peak={2}, visible RGB PSNR={3:F2} dB",
                        label,stats.bad,stats.peak,stats.Psnr);
                    if(w==1&&h==1)break;
                    uint* dst=mips+(level%2)*size;
                    downsample(src,stride,w,h,dst);
                    w=Math.Max(1,w/2);h=Math.Max(1,h/2);
                    src=dst;stride=w;
                }
            }
        }finally{bitmap.UnlockBits(pixels);}
        Console.WriteLine("{0} all mips: pixels={1}, RGB>A={2}, peak={3}, transparent changed={4}, mode4={5}, mode6={6}",
            label,stats.pixels,stats.bad,stats.peak,stats.ghosts,stats.mode4,stats.mode6);
        return stats;
    }
    static int Main(){
        long bad=0,ghosts=0,pixels=0,mode4=0,mode6=0;
        foreach(string name in new[]{"branch250","branch251","perch25","desk27type","house25east","house25down"}){
            using(var stream=typeof(Renderer).Assembly.GetManifestResourceStream(name+".png"))
            using(var original=new Bitmap(stream,false))
            using(var packed=(Bitmap)crop.Invoke(null,new object[]{name,original,null})){
                if(packed==null)throw new Exception("Missing crop "+name);
                foreach(bool compact in new[]{false,true}){
                    var s=Scan(compact?packed:original,name+(compact?" packed":""));
                    bad+=s.bad;ghosts+=s.ghosts;pixels+=s.pixels;
                    mode4+=s.mode4;mode6+=s.mode6;
                }
            }
        }
        bool ok=bad==0 && ghosts==0 && mode4>0 && mode6>0;
        Console.WriteLine("{0} BC7: 6 atlases, 2 layouts, all mips, pixels={1}, RGB>A={2}, transparent changed={3}",
            ok?"PASS":"FAIL",pixels,bad,ghosts);
        return ok?0:1;
    }
}
