using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
public static class Verify {
 static BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 static void Assert(bool ok,string label){ if(!ok)throw new Exception(label); Console.WriteLine(label+" OK"); }
 [STAThread]public static void Main(){
    Application.EnableVisualStyles();
    var runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
    var player=typeof(Host).GetNestedType("Player",BindingFlags.NonPublic);
    object run=Activator.CreateInstance(runner,any,null,new object[]{true,null,null},null);
    using(var form=(Form)Activator.CreateInstance(player,any,null,new object[]{run},null)){
      form.StartPosition=FormStartPosition.Manual;
      form.ShowInTaskbar=false;form.Location=new Point(-22500,-22500);
      form.Show(); form.PerformLayout();
      var panel=(Panel)player.GetField("surface",any).GetValue(form);
      Renderer.Panorama=true;
      using(var r=new Renderer(panel.Handle,panel.Width,panel.Height)){
        var client=player.GetMethod("ProcessCmdKey",any|BindingFlags.DeclaredOnly);
        var current=runner.GetProperty("Current",any);
        Action<Keys> press=delegate(Keys k) {client.Invoke(form,new object[]{new Message(),k}); Application.DoEvents();};
        press(Keys.Space);
        var clouds=runner.GetField("skyPosition",any);
        double skyPaused=(double)clouds.GetValue(run);
        double[] marks={9.1,81.1,153.45,227.45};
        for(int i=0;i<4;i++){
          press((Keys)((int)Keys.D1+i));
          double x=(double)current.GetValue(run,null);
          Assert(Math.Abs(x-marks[i])<.00001,"Preview key "+(i+1)+" t="+x);
          r.Draw(x,false);
        }
        press(Keys.Left);
        Assert(Math.Abs((double)current.GetValue(run,null)-222.45)<.0001,"Seek");
        Assert((double)clouds.GetValue(run)==skyPaused,"Paused sky stays fixed across train jumps");
        var freeze=runner.GetMethod("FreezeAt",any);
        var baseTime=runner.GetField("baseTime",any);
        var paused=runner.GetField("paused",any);
        var sleeping=runner.GetField("suspended",any);
        paused.SetValue(run,false);
        clouds.SetValue(run,299.99);
        var meadow=runner.GetField("position",any);
        meadow.SetValue(run,299.99);
        double start=(double)baseTime.GetValue(run);
        freeze.Invoke(run,new object[]{start+.02});
        Assert(Math.Abs((double)clouds.GetValue(run)-300.01)<1e-6,"Sky clock crosses 300 s");
        Assert(Math.Abs((double)meadow.GetValue(run)-300.01)<1e-6,"Meadow crosses 300 s");
        sleeping.SetValue(run,true);
        freeze.Invoke(run,new object[]{start+12});
        Assert(Math.Abs((double)clouds.GetValue(run)-300.01)<1e-6,"Covered screen freezes sky");
        Assert(Math.Abs((double)meadow.GetValue(run)-300.01)<1e-6,"Covered screen freezes meadow");
        sleeping.SetValue(run,false);
        freeze.Invoke(run,new object[]{start+1512});
        Assert(Math.Abs((double)clouds.GetValue(run)-.01)<1e-6,"Sky wraps at 1800 s");
        Assert(Math.Abs((double)meadow.GetValue(run)-.01)<1e-6,"Meadow wraps twice in 1800 s");
        paused.SetValue(run,true);
        baseTime.SetValue(run,start);
        var oldSize=panel.ClientSize;
        int requested=Math.Max(1119,form.MinimumSize.Width+107);
        if(requested==panel.ClientSize.Width)requested+=97;
        Console.WriteLine("Minimum "+form.MinimumSize+" original "+oldSize+" target width "+requested);
        form.ClientSize=new Size(requested,Math.Max(418,form.MinimumSize.Height+50));
        Application.DoEvents();r.Resize(panel.Width,panel.Height);
        r.Draw(81.1,true);
        Assert(panel.Width==requested&&panel.ClientSize!=oldSize,"Surface resize "+panel.ClientSize);
        press(Keys.Space);
      }
      form.Close();
      ((IDisposable)run).Dispose();
    }
    using(var render=new Renderer(IntPtr.Zero,7680,2160)){
        foreach(double t in new double[]{0,4.9,6.4,7,9.1,21.3,65.2,66.65,81.1,153.45,209.1,227.45,300,382.1,1800}){
          render.Draw(t,false);
          byte[] test=render.Capture();
          string file="qa/test-final-"+t.ToString(System.Globalization.CultureInfo.InvariantCulture)+".png";
          using(Bitmap expected=new Bitmap(file)){
             var data=expected.LockBits(new Rectangle(0,0,7680,2160),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
             byte[] compare=new byte[test.Length];System.Runtime.InteropServices.Marshal.Copy(data.Scan0,compare,0,test.Length);
             expected.UnlockBits(data);
             using(var hash=SHA256.Create()){
                Assert(Convert.ToBase64String(hash.ComputeHash(test))==Convert.ToBase64String(hash.ComputeHash(compare)),"Release matches "+file);
             }
          }
        }
    }
 }
}
