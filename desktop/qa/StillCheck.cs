using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
public class StillCheck {
  [STAThread]public static void Main(string[] args){
    const double t=384.625;
    var dog=Renderer.SchnauzerAt(t);
    var pass=Renderer.At(t);
    if(dog.look!=1||dog.jaw!=0||dog.perched||!pass.active||pass.index!=1)throw new Exception("pose");
    Console.WriteLine("t={0} look={1} jaw={2} ear contact={3} tilt={4:F4} train={5}",t,dog.look,dog.jaw,dog.perched,dog.tilt,pass.index);
    for(int n=1;n<=2;n++){
      int w=7680*n,h=2160*n;
      string file=Path.Combine(args[0],"Mizube_Tutu_"+w+"x"+h+".png");
      string actual,expected;
      using(var hash=SHA256.Create()){
        using(var r=new Renderer(IntPtr.Zero,w,h)){
          r.Draw(t,false);
          actual=Convert.ToBase64String(hash.ComputeHash(r.Capture()));
        }
        using(var b=new Bitmap(file)){
          if(b.Width!=w||b.Height!=h)throw new Exception("Size");
          var d=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
          byte[] data=new byte[w*h*4];
          Marshal.Copy(d.Scan0,data,0,data.Length);b.UnlockBits(d);
          expected=Convert.ToBase64String(hash.ComputeHash(data));
          for(int i=3;i<data.Length;i+=4)if(data[i]!=255)throw new Exception("Transparency");
        }
      }
      if(actual!=expected)throw new Exception("Different from production at "+w);
      Console.WriteLine("PASS "+w+"x"+h+" opaque PNG exactly matches release render "+actual);
    }
  }
}
