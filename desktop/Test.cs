using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
#if EARLY
public sealed partial class Renderer {void Aquatic(double t){}}
#endif
static class Test {
 public static int Run(string[] a){
    CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
    if(a[0]=="test-time"){
        for(int frame=0;frame<144000;frame++){
            double t=frame/240.0;
            var p=Renderer.At(t);int n=(int)(t/75)%4;
            if(p.active!=(t%75<(n<2?16:6)))throw new Exception("Timing "+t);
            if(!p.active)continue;
            if(p.index!=n||p.left < -p.span || p.left>15360)throw new Exception("Invalid position");
            if(p.left<11460&&p.left+p.span>11460&&p.lower<.9999)throw new Exception("Crossing up");
            if(t%75>0){
                var prev=Renderer.At(t-1.0/240);
                if(Math.Abs((p.left-prev.left)*240-((n%2==0?1:-1)*(15360+p.span)/p.duration))>1e-6)throw new Exception("Speed");
            }else Console.WriteLine("entry {0} @ {1} duration {2} speed {3:F2}",n,t,p.duration,(15360+p.span)/p.duration);
        }
        Console.WriteLine("PASS 144000 steps");return 0;
    }
    int w=int.Parse(a[1]),h=int.Parse(a[2]);
    Renderer.Panorama=a[0].Contains("pano");
    Renderer.ForceSoftware=a[0].Contains("warp");
    var clock=Stopwatch.StartNew();
    bool swap=a[0]=="test-window";
    using(var panel=new Panel()){
        panel.Size=new Size(w,h);
        using(var r=new Renderer(swap?panel.Handle:IntPtr.Zero,w,h)){
            Console.Error.WriteLine("Loaded {0}ms software={1}",clock.ElapsedMilliseconds,r.Software);clock.Restart();
            if(a[0]=="test-loops"){
                var bytes=new byte[w*h*4];
                const int seconds=(int)Renderer.SkyPeriod;
                const int fps=40;
                var marks=new string[seconds];
                using(var hash=System.Security.Cryptography.SHA256.Create()){
                    for(int i=0;i<seconds*fps*2;i++) {
                        r.Draw(i/(double)fps,false);
                        if(i%fps!=0)continue;
                        int j=i/fps%seconds;
                        var tag=Convert.ToBase64String(hash.ComputeHash(r.Capture(bytes)));
                        if(i>=seconds*fps&&marks[j]!=tag)throw new Exception("Cycle mismatch "+i);
                        marks[j]=tag;
                    }
                }
                r.Capture(bytes);
                Console.WriteLine("PASS two 30min loops, 144000 renders, 1800 phase pairs match, {0}ms",clock.ElapsedMilliseconds);return 0;
            }
            if(a[0]=="test-speed"){
                int frames=int.Parse(a[3]);
                r.Draw(5,false);r.Capture();
                clock.Restart();
                for(int n=0;n<frames;n++)r.Draw(150+n*6.0/frames,false);
                r.Capture();
                Console.WriteLine("Offscreen {0}x{1} {2} frames, {3:F1} ms incl. final readback",w,h,frames,clock.Elapsed.TotalMilliseconds);return 0;
            }
            if(swap){for(int i=0;i<30;i++){if(i==10)r.Resize(w/2,h/2);if(i==20)r.Resize(w,h);r.Draw(i/60.0,false);}Console.WriteLine("PASS swapchain, resize x2");return 0;}
            if(a[0]=="test-movie"||a[0]=="test-cut"){
                using(Stream output=a[3]=="-"?Console.OpenStandardOutput():new FileStream(a[3],FileMode.Create,FileAccess.Write)){
                    byte[] pixels=new byte[w*h*4];
                    int count=0, fps=int.Parse(a[4]);
                    bool cut=a[0]=="test-cut";
                    Rectangle crop=cut?new Rectangle(int.Parse(a[5]),int.Parse(a[6]),int.Parse(a[7]),int.Parse(a[8])):new Rectangle(0,0,w,h);
                    if(crop.Width<1||crop.Height<1||!new Rectangle(0,0,w,h).Contains(crop))throw new ArgumentException("Invalid export rect");
                    byte[] part=cut?new byte[crop.Width*crop.Height*4]:pixels;
                    for(int n=cut?9:5;n<a.Length;n+=2){
                        double start=double.Parse(a[n]);int frames=(int)Math.Round(double.Parse(a[n+1])*fps);
                        for(int i=0;i<frames;i++){
                            r.Draw(start+(double)i/fps,false);
                            r.Capture(pixels);
                            if(cut) for(int row=0;row<crop.Height;row++)
                                Buffer.BlockCopy(pixels,((row+crop.Top)*w+crop.Left)*4,part,row*crop.Width*4,crop.Width*4);
                            output.Write(part,0,part.Length);count++;
                        }
                    }
                    Console.Error.WriteLine("{0} frames in {1} ms",count,clock.ElapsedMilliseconds);
                }return 0;
            }
            for(int i=3;i<a.Length;i++){
                double t=double.Parse(a[i]);
                r.Draw(t,false);
                byte[] pixels=r.Capture();
                using(var b=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                    var data=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,b.PixelFormat);
                    Marshal.Copy(pixels,0,data.Scan0,pixels.Length);b.UnlockBits(data);
                    b.Save("qa/"+a[0]+"-"+a[i]+".png",ImageFormat.Png);
                }
                Console.WriteLine("{0} {1} {2}ms",t,pixels.Length,clock.ElapsedMilliseconds);
            }
        }
    }return 0;
 }
}
