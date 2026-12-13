using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Draw the shipping animation with the D3D11 viewport translated to a local
// 16:9 view. No desktop window, changing system settings, or frame synthesis.
unsafe class FamilyFilm {
    delegate void SetViewport(IntPtr context,int count,float* vp);
    static FieldInfo Field(string name) {
        var field=typeof(Renderer).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
        if(field==null)throw new MissingFieldException(name);
        return field;
    }
    // C2 motion with a small hold at each end of the establishing shot.
    static double Ease(double t) {
        t=Math.Max(0,Math.Min(1,(t-.065)/.83));
        return t*t*t*(10+t*(-15+6*t));
    }
    static double Lerp(double a,double b,double f) {
        return a+(b-a)*f;
    }
    [STAThread] static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int w=int.Parse(args[3]), h=int.Parse(args[4]), fps=int.Parse(args[5]);
        FieldInfo width=Field("width"),height=Field("height");
        using(var stage=new Renderer(IntPtr.Zero,w,h)) {
            IntPtr context=(IntPtr)Field("context").GetValue(stage);
            IntPtr entry=Marshal.ReadIntPtr(Marshal.ReadIntPtr(context),44*IntPtr.Size);
            var viewport=(SetViewport)Marshal.GetDelegateForFunctionPointer(entry,typeof(SetViewport));
            float* vp=stackalloc float[6];
            vp[4]=0; vp[5]=1;
            byte[] pixels=new byte[w*h*4];
            Console.WriteLine("Direct3D 11 software={0} version={1}",stage.Software,typeof(Renderer).Assembly.GetName().Version);
            var info=new ProcessStartInfo(args[0],args[1]) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
            };
            using(var encoder=Process.Start(info)) {
                if(encoder==null)throw new Exception("Could not open encoder");
                using(var output=encoder.StandardInput.BaseStream) {
                    foreach(string line in File.ReadAllLines(args[2])) {
                        string[] p=line.Split('\t');
                        string name=p[0];
                        int start=int.Parse(p[1]),total=int.Parse(p[2]);
                        int offset=int.Parse(p[3]),count=int.Parse(p[4]);
                        double x0=double.Parse(p[5]),y0=double.Parse(p[6]),span0=double.Parse(p[7]);
                        double x1=double.Parse(p[8]),y1=double.Parse(p[9]),span1=double.Parse(p[10]);
                        var watch=Stopwatch.StartNew();
                        for(int k=offset;k<offset+count;k++) {
                            double f=Ease((double)k/Math.Max(1,total-1));
                            double x=Lerp(x0,x1,f),y=Lerp(y0,y1,f);
                            double zoom=w/Lerp(span0,span1,f);
                            vp[0]=(float)(w*.5-x*zoom); vp[1]=(float)(h*.5-y*zoom);
                            vp[2]=(float)(7680*zoom); vp[3]=(float)(2160*zoom);
                            if(vp[2]>32767 || vp[0]>0 || vp[1]>0 ||
                               vp[0]+vp[2]<w || vp[1]+vp[3]<h)throw new Exception("Bad crop: "+name);
                            viewport(context,1,vp);
                            // Match the renderer's aspect ratio and texture LOD. Keep the
                            // small actual target and staging texture for GPU readback.
                            int blocks=(int)Math.Round(vp[2]/32.0);
                            width.SetValue(stage,blocks*32); height.SetValue(stage,blocks*9);
                            stage.Draw((start+k)/(double)fps,false);
                            width.SetValue(stage,w); height.SetValue(stage,h);
                            stage.Capture(pixels);
                            output.Write(pixels,0,pixels.Length);
                        }
                        Console.WriteLine("{0}: t={1:F3}, {2} frames, {3:F2}s",name,(start+offset)/(double)fps,count,watch.Elapsed.TotalSeconds);
                    }
                }
                encoder.WaitForExit();
                if(encoder.ExitCode!=0)throw new Exception("Encoder failed: "+encoder.ExitCode);
            }
        }
        return 0;
    }
}
