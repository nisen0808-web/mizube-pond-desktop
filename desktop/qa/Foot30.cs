// Standalone, offline check of the dog's actual pixel coverage, without
// changing the program or its shader. No desktop attachment or window.
// Build in work: & $csc /nologo /unsafe+ /optimize+ /platform:x64 /r:System.Drawing.dll /out:qa\Opacity30.exe qa\Opacity30.cs
// Run: .\qa\Opacity30.exe .\Mizube.exe 384 405 120 qa\Opacity30_before
// Optional final argument: only the named layer(s), e.g. 8 for the portrait
// or 6,7,25 for the torso. Intermediate surfaces may legitimately be translucent!
// Optional final argument "mix" measures overlap of near legs with the folded
// legs in the foreground paw strip. The red overlay is then a blending risk,
// not a transparency mask. See MixField below.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
unsafe class Opacity30 {
    const int X=1100,Y=1240,W=840,H=600,N=W*H,R=5;
    const int Min=12,Limit=229;
    const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
    delegate void Clear(IntPtr c,IntPtr rt,float* color);
    delegate void Viewport(IntPtr c,int count,float* vp);
    static Delegate Native(IntPtr c,int index,Type t) {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(c),IntPtr.Size*index),t);
    }
    static object r;
    static Type renderer;
    static FieldInfo layer,skeleton;
    static int mixPass, isolate;
    static double footX,footY;
    static FieldInfo Field(string n){return renderer.GetField(n,Instance);}
    static Delegate original;
    static bool[] use=new bool[256];
    static int shadows;
    // Leave all constant updates, draw order, blending, sampling and offsets
    // intact. Skip ground shadows (layer 9) only, unless explicitly filtered.
    static void Filter(IntPtr c,int count,int start){
        int z=(int)layer.GetValue(r);
        if(z==9)shadows++;
        if(z!=26)return;
        float[] joints=(float[])skeleton.GetValue(r);
        int leg=(int)(joints[10]+2*joints[11]);
        if(leg!=isolate)return;
        footX=1200+.54*joints[8];footY=1555+.54*joints[9];
        if(mixPass!=0){
            bool near=z==26&&((float[])skeleton.GetValue(r))[11]<.5f;
            int pass=near?2:z==8||z==27?3:1;
            if(pass!=mixPass)return;
        }
        original.DynamicInvoke(c,count,start);
    }
    class Peak {
        public int worst=-1; public string text;
        public byte[] best=new byte[N*4], marks=new byte[N];
        public void Update(int v,string line,byte[] frame,byte[] flags){
            if(v<=worst)return;
            worst=v;text=line;Array.Copy(frame,best,frame.Length);Array.Copy(flags,marks,N);
        }
        public void Save(string path){
            if(worst<0)return;
            byte[] data=new byte[N*4];
            for(int i=0;i<N;i++){
                int a=best[i*4+3];
                int grid=(((i/W/16)+(i%W/16))&1)==0?55:172;
                for(int j=0;j<3;j++)data[4*i+j]=(byte)Math.Min(255,best[4*i+j]+(255-a)*grid/255);
                data[i*4+3]=255;
                if(marks[i]!=0){data[4*i]=35;data[4*i+1]=(byte)(a*2/3);data[4*i+2]=255;}
            }
            using(var bmp=new Bitmap(W,H,PixelFormat.Format32bppArgb)){
                var b=bmp.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                Marshal.Copy(data,0,b.Scan0,data.Length);bmp.UnlockBits(b);bmp.Save(path,ImageFormat.Png);
            }
        }
    }
    static int[] stack=new int[N]; static byte[] flag=new byte[N];
    static byte[] MixField(byte[] behind,byte[] near,byte[] over){
        // At y>=1744 (dog-local y>=350), the soft attachment seams where
        // the upper legs meet the shoulder and hip are already out of view.
        // Only flag pixels where the foreground limb AND the background
        // body/other limbs each contribute at least 25% of the pixel, taking
        // portrait/neck occlusion into account. The detector is conservative,
        // the same 5px erosion is applied to the NEAR-leg silhouette below.
        for(int k=0;k<N;k++){
            int i=k*4;int a=near[i+3],b=behind[i+3],u=over[i+3];
            if(a>=Min){
                double f=(255-u)/255.0;
                bool mixed=k/W+Y>=1744 && a*f>=64 && (255-a)*b*f/255>=64;
                for(int j=0;j<3;j++)near[i+j]=(byte)Math.Min(255,near[i+j]*255/a);
                near[i+3]=(byte)(mixed?a:255);
            }
        }
        return near;
    }
    static string Analyze(double t,double phase,byte[] frame,out int defect,out int largest) {
        int total=0,min=255,lost=0,thin=0,raw=0,n=0,bx=0,by=0,ex=0,ey=0;
        defect=largest=0;
        Array.Clear(flag,0,N);
        fixed(byte* p=frame) {
            for(int y=R;y<H-R;y++)for(int x=R,i=y*W+x;x<W-R;x++,i++) {
                int a=p[4*i+3]; if(a<Min)continue;
                total++;if(a>=Limit)continue;
                raw++;
                // 11 x 11 square erosion on the actual drawn silhouette.
                // Reject borders, holes and anti-aliased whiskers.
                if(p[4*(i-R)+3]<Min||p[4*(i+R)+3]<Min||p[4*(i-R*W)+3]<Min||p[4*(i+R*W)+3]<Min)continue;
                bool inner=true;
                for(int dy=-R;dy<=R&&inner;dy++){
                    byte* q=p+4*(i+dy*W-R)+3;
                    for(int dx=0;dx<=2*R;dx++,q+=4)if(*q<Min){inner=false;break;}
                }
                if(!inner)continue;
                min=Math.Min(min,a);lost+=255-a;defect++;if(a<=127)thin++;
                flag[i]=1;stack[n++]=i;
            }
        }
        // Components on the eroded translucent support. Scan only suspects;
        // BFS uses a separate queue to avoid revisits.
        for(int j=0;j<n;j++){
            int seed=stack[j];if(flag[seed]!=1)continue;
            int loX=W,loY=H,hiX=0,hiY=0;
            int head=0,end=1;queue[0]=seed;flag[seed]=2;
            while(head<end){
                int f=queue[head++],x=f%W,y=f/W;
                loX=Math.Min(x,loX);hiX=Math.Max(x,hiX);loY=Math.Min(y,loY);hiY=Math.Max(y,hiY);
                foreach(int d in steps){int h=f+d;if(flag[h]==1){queue[end++]=h;flag[h]=2;}}
            }
            if(end>largest){largest=end;bx=X+loX;ex=X+hiX;by=Y+loY;ey=Y+hiY;}
        }
        return String.Join(",",new object[]{t.ToString("F6"),phase.ToString("F5"),total,raw,defect,thin,((double)lost/255).ToString("F1"),min,largest,bx,by,ex,ey});
    }
    static readonly int[] steps={-W,-1,1,W},queue=new int[N];
    static double Val(object obj,string n){return (double)obj.GetType().GetField(n).GetValue(obj);}
    static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args.Length<5){Console.WriteLine("Usage: Opacity30.exe path-to-Mizube.exe start end Hz prefix [layers]");return 2;}
        var path=Path.GetFullPath(args[0]);var app=Assembly.LoadFrom(path);
        using(var sha=SHA256.Create())using(var src=File.OpenRead(path)){
            Console.WriteLine("SHA256="+BitConverter.ToString(sha.ComputeHash(src)).Replace("-",""));
        }
        renderer=app.GetType("Renderer",true);r=Activator.CreateInstance(renderer,new object[]{IntPtr.Zero,W,H});
        double start=double.Parse(args[1]),end=double.Parse(args[2]);int hz=int.Parse(args[3]);string prefix=args[4];
        bool mix=args.Length>5&&args[5]=="mix";
        if(args.Length>5&&!mix){foreach(string z in args[5].Split(','))use[int.Parse(z)]=true;}
        else for(int z=0;z<256;z++)use[z]=z!=9;
        using((IDisposable)r)
        using(var csv=new StreamWriter(prefix+".csv")){
            layer=Field("layer");skeleton=Field("skeleton");var issue=Field("issue");original=(Delegate)issue.GetValue(r);
            issue.SetValue(r,Delegate.CreateDelegate(issue.FieldType,typeof(Opacity30).GetMethod("Filter",BindingFlags.NonPublic|BindingFlags.Static)));
            var c=(IntPtr)Field("context").GetValue(r);var rt=(IntPtr)Field("rt").GetValue(r);
            var clear=(Clear)Native(c,50,typeof(Clear));
            float* vp=stackalloc float[6];vp[0]=-X;vp[1]=-Y;vp[2]=7680;vp[3]=2160;vp[4]=0;vp[5]=1;
            ((Viewport)Native(c,44,typeof(Viewport)))(c,1,vp);
            float* bg=stackalloc float[4];for(int k=0;k<4;k++)bg[k]=0;
            Field("scaleX").SetValue(r,1f);Field("scaleY").SetValue(r,1f);Field("lod").SetValue(r,0f);
            var pose=renderer.GetMethod("SchnauzerAt");var draw=renderer.GetMethod("Schnauzer",Instance);
            var capture=renderer.GetMethod("Capture");var pixels=new byte[N*4];object[] buf={pixels};
            var behind=new byte[N*4];var over=new byte[N*4];
            if(mix)Console.WriteLine("MIX TEST: near paws vs underlayers; at least 25% contribution each below y=1744; NOT a test of background transparency. Assumes 2.9 draw order and layer identifiers.");
            Console.WriteLine("v{0} software={1} 7680x2160 crop 840x600 at 1100,1240; {2}Hz; alpha in [12,228] after eroding A>=12 by 5px; layers={3}",
                  app.GetName().Version,renderer.GetProperty("Software").GetValue(r,null),hz,args.Length>5?args[5]:"all dog layers except shadows");
            string header="t,standTime,area,raw,interior,underHalf,lossPx,minA,component,x0,y0,x1,y1";
            Console.WriteLine(header);csv.WriteLine(header);
            int frames=0; int[] count=new int[4];
            double[] x0=new double[4],y0=new double[4],drift=new double[4];int[] mismatch=new int[4];
            byte[][] first=new byte[4][];for(int i=0;i<4;++i)first[i]=new byte[W*H*4];
            for(int pair=0;pair<2;++pair){
                for(int k=0;k<=21*120;++k){
                    double t=(pair==0?384:820)+k/120.0;var p=pose.Invoke(null,new object[]{t});
                    if(Val(p,"shake")<=0)continue;
                    ++frames;
                    for(isolate=0;isolate<4;isolate++){
                        int j=isolate;
                        clear(c,rt,bg);footX=footY=0;draw.Invoke(r,new object[]{p});capture.Invoke(r,buf);
                        if(footX<1200||footY<1700)throw new Exception("missing leg");
                        if(count[j]==0){x0[j]=footX;y0[j]=footY;Array.Copy(pixels,first[j],pixels.Length);}
                        drift[j]=Math.Max(drift[j],Math.Abs(footX-x0[j])+Math.Abs(footY-y0[j]));
                        int different=0,filled=0;
                        for(int y=(int)footY-Y+14;y<=(int)footY-Y+35;y++)
                        for(int x=(int)footX-X-48;x<=(int)footX-X+48;x++){
                            int u=4*(x+y*W)+3;
                            bool on=pixels[u]>=180;
                            if(on)++filled;
                            if(on!=(first[j][u]>=180))++different;
                        }
                        if(filled<150)throw new Exception("missing sole");
                        mismatch[j]=Math.Max(mismatch[j],different);
                        ++count[j];
                    }
                }
            }
            for(int i=0;i<4;i++)Console.WriteLine("leg {0}, frames {1}, paw center ({2:F2},{3:F2}), peak xy drift {4:F3}px, max change of lower silhouette {5} pixels",i,count[i],x0[i],y0[i],drift[i],mismatch[i]);
            if(frames!=885||Array.Exists(drift,x=>x>.001))return 3;
        }
        return 0;
    }
}
