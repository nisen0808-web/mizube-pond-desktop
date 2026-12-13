// Build with /unsafe /r:System.Drawing.dll /r:Mizube.exe. Run next to Mizube.exe.
// Verify the packed premultiplied texels without creating a window or GPU device.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;

unsafe class Atlas31 {
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Static;
    static readonly MethodInfo prepare=typeof(Renderer).GetMethod("CompactAtlas",Hidden);
    static int Get(object c,string name){return (int)c.GetType().GetField(name).GetValue(c);}
    static long Mips(int w,int h){
        long n=0;
        for(;;){
            n+=4L*w*h;
            if(w==1&&h==1)return n;
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
    }
    static long CheckSheet(string id,Bitmap source) {
        object[] args={id,source,null};
        using(Bitmap packed=(Bitmap)prepare.Invoke(null,args)){
            if(packed==null)throw new Exception("Missing pack for "+id);
            object c=args[2];
            int w=Get(c,"W"),h=Get(c,"H"),x0=Get(c,"Left"),y0=Get(c,"Top");
            int nw=Get(c,"Width"),nh=Get(c,"Height");
            if(packed.Width!=source.Width/w*nw||packed.Height!=source.Height/h*nh)
                throw new Exception("Grid changed: "+id);
            var fmt=PixelFormat.Format32bppPArgb;
            var a=source.LockBits(new Rectangle(Point.Empty,source.Size),ImageLockMode.ReadOnly,fmt);
            try{
                var b=packed.LockBits(new Rectangle(Point.Empty,packed.Size),ImageLockMode.ReadOnly,fmt);
                try{
                    for(int y=0;y<a.Height;y++){
                        uint* original=(uint*)((byte*)a.Scan0+y*a.Stride);
                        int dy=y%h-y0;
                        for(int x=0;x<a.Width;x++){
                            int dx=x%w-x0;
                            if(dx<0||dy<0||dx>=nw||dy>=nh){
                                if(original[x]>>24!=0)throw new Exception("Discarded alpha: "+id);
                                continue;
                            }
                            uint* line=(uint*)((byte*)b.Scan0+(y/h*nh+dy)*b.Stride);
                            if(original[x]!=line[x/w*nw+dx])throw new Exception("Changed texel: "+id);
                        }
                    }
                }finally{packed.UnlockBits(b);}
            }finally{source.UnlockBits(a);}
            foreach(int sign in new[]{1,-1}){
                object[] p={sign*w*2.0,h*2.0,.5,.92};
                c.GetType().GetMethod("Fit").Invoke(c,p);
                foreach(double u in new[]{0.0,.2,.75,1.0}){
                    double dx=(u-(double)p[2])*(double)p[0],dy=(u-(double)p[3])*(double)p[1];
                    if(Math.Abs(dx-sign*2*(x0+u*nw-w*.5))>1e-7||
                       Math.Abs(dy-2*(y0+u*nh-h*.92))>1e-7)
                        throw new Exception("Moved anchor: "+id);
                }
            }
            long saved=Mips(source.Width,source.Height)-Mips(packed.Width,packed.Height);
            Console.WriteLine("{0}: {1}x{2} to {3}x{4}, saved {5:N0} bytes",id,w,h,nw,nh,saved);
            return saved;
        }
    }
    static int Main(){
        long saved=0;
        foreach(string id in new[]{"branch250","branch251","perch25","desk27type","house25east","house25down"}){
            using(var stream=typeof(Renderer).Assembly.GetManifestResourceStream(id+".png"))
            using(var original=new Bitmap(stream,false))saved+=CheckSheet(id,original);
        }
        using(var wrongSize=new Bitmap(16,16)){
            if(prepare.Invoke(null,new object[]{"branch250",wrongSize,null})!=null)
                throw new Exception("Size fallback failed");
        }
        using(var changed=new Bitmap(3552,2880,PixelFormat.Format32bppPArgb)){
            changed.SetPixel(88,0,Color.FromArgb(1,1,1,1));
            if(prepare.Invoke(null,new object[]{"house25east",changed,null})!=null)
                throw new Exception("Alpha fallback failed");
        }
        Console.WriteLine("PASS: 6 sheets, {0:N0} mip bytes saved ({1:F2} MiB)",saved,saved/1048576.0);
        return 0;
    }
}
