using System;
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
unsafe class Pose {
    delegate void Clear(IntPtr c,IntPtr rt,float* b);
    delegate void Viewport(IntPtr c,int count,float* vp);
    const int X=1100,Y=1240,W=840,H=600;
    const BindingFlags Flag=BindingFlags.NonPublic|BindingFlags.Instance;
    static FieldInfo F(string name){return typeof(Renderer).GetField(name,Flag);}
    static Delegate Method(IntPtr c,int idx,Type t){return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(c),idx*IntPtr.Size),t);}
    static int Thick(byte[] a,int x,int lo,int hi) {
        int count=0,longest=0;
        for(int y=lo;y<hi;y++){
            if(a[4*((y-Y)*W+x-X)+3]>=176){count++;longest=Math.Max(count,longest);}
            else count=0;
        }
        return longest;
    }
    static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        double start=double.Parse(args[0]),end=double.Parse(args[1]);
        int hz=int.Parse(args[2]);
        using(var r=new Renderer(IntPtr.Zero,W,H))
        using(var csv=new StreamWriter(args[3])){
            var c=(IntPtr)F("context").GetValue(r);
            var rt=(IntPtr)F("rt").GetValue(r);
            var clear=(Clear)Method(c,50,typeof(Clear));
            float* vp=stackalloc float[6];vp[0]=-X;vp[1]=-Y;vp[2]=7680;vp[3]=2160;vp[4]=0;vp[5]=1;
            ((Viewport)Method(c,44,typeof(Viewport)))(c,1,vp);
            float* bg=stackalloc float[4];for(int k=0;k<4;k++)bg[k]=0;
            F("scaleX").SetValue(r,1f);F("scaleY").SetValue(r,1f);F("lod").SetValue(r,0f);
            var draw=typeof(Renderer).GetMethod("Schnauzer",Flag);
            var now=new byte[W*H*4];var prev=new byte[now.Length];
            Console.WriteLine("Version={0} software={1} native 7680x2160 crop {2}x{3} alpha>=176",typeof(Renderer).Assembly.GetName().Version,r.Software,W,H);
            csv.WriteLine("t,standTime,fore,rear,shake,raise,area,areaDiff,silhouetteXor,absAlpha,sad,largeChange,changed,centroidX,centroidY,d1385,d1410,d1435,d1460,d1480,d1500,d1520,chestHeight");
            long lastArea=0;
            for(int k=0;k<=(int)Math.Round((end-start)*hz);k++){
                double t=Math.Round(start+(double)k/hz,9);var p=Renderer.SchnauzerAt(t);
                clear(c,rt,bg);draw.Invoke(r,new object[]{p});r.Capture(now);
                int area=0,xor=0,absAlpha=0,sad=0,large=0,changed=0,sx=0,sy=0;
                for(int y=0,j=0;y<H;y++)for(int x=0;x<W;x++,j+=4){
                    int a=now[j+3],b=prev[j+3];
                    if((a|b)==0)continue;
                    if(a>=176){area++;sx+=x;sy+=y;}
                    if((a>=176)!=(b>=176))xor++;
                    int da=Math.Abs(a-b);
                    int d=da+Math.Abs(now[j]-prev[j])+Math.Abs(now[j+1]-prev[j+1])+Math.Abs(now[j+2]-prev[j+2]);
                    absAlpha+=da;sad+=d;if(d>=240)large++;if(d!=0)changed++;
                }
                if(area<30000)throw new Exception("missing dog");
                if(k!=0){
                    int h=0;for(int x=1500;x<=1560;x+=4)h=Math.Max(h,Thick(now,x,Y,Y+H));
                    csv.WriteLine(String.Join(",",new object[]{t,p.standTime,p.fore,p.rear,p.shake,p.raise,area,area-lastArea,xor,absAlpha,sad,large,changed,
                    X+(double)sx/area,Y+(double)sy/area,Thick(now,1385,Y,Y+H),Thick(now,1410,Y,Y+H),Thick(now,1435,Y,Y+H),Thick(now,1460,Y,Y+H),Thick(now,1480,Y,Y+H),Thick(now,1500,Y,Y+H),Thick(now,1520,Y,Y+H),h}));
                }
                lastArea=area;var temp=prev;prev=now;now=temp;
            }
        }
        return 0;
    }
}
