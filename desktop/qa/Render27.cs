using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
class Render27 {
 static void Main(string[] args){
   CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
   int w=7680,h=2160;
   using(var r=new Renderer(IntPtr.Zero,w,h)){
      Console.WriteLine("Rendering "+w+"x"+h+" software="+r.Software);
      var pix=new byte[w*h*4];
      if(args[0]=="bench"){
         int count=int.Parse(args[1]);
         foreach(double time in new double[]{.5,68,212,388.3,390.6,395.1,48,97}){
            for(int k=0;k<8;k++)r.Draw(time+k/120.0,false);
            r.Capture(pix);var watch=Stopwatch.StartNew();
            for(int k=0;k<count;k++)r.Draw(time+k/120.0,false);
            r.Capture(pix);watch.Stop();
            Console.WriteLine("t={0:F1} n={1} ms={2:F1} avg={3:F3}ms throughput={4:F1}",time,count,watch.Elapsed.TotalMilliseconds,watch.Elapsed.TotalMilliseconds/count,count/watch.Elapsed.TotalSeconds);
         }
         return;
      }
      for(int n=1;n<args.Length;n++) {
        double t=double.Parse(args[n]); r.Draw(t,false);r.Capture(pix);
        Rectangle crop=args[0]=="desk"?new Rectangle(6400,410,236,186):
           args[0]=="shore"?new Rectangle(2140,1750,1080,410):
           args[0]=="full"?new Rectangle(0,0,7680,2160):new Rectangle(1150,1250,750,600);
        using(var b=new Bitmap(crop.Width,crop.Height,PixelFormat.Format32bppArgb)){
         var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
         for(int j=0;j<b.Height;j++) Marshal.Copy(pix,((crop.Y+j)*w+crop.X)*4,d.Scan0+j*d.Stride,b.Width*4);
         b.UnlockBits(d);
         b.Save("qa/"+args[0]+"27_"+args[n]+".png",ImageFormat.Png);
        }
      }
    }
 }
}
