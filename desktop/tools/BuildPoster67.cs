using System;
using System.IO;
// Render an exact, lossless native frame at build time, never on a paused desktop.
// Format B8G8R8, top-down. Row stride is 4-byte aligned at this width.
internal static class BuildPoster67 {
    [STAThread] static void Main(){
        const int W=Poster67.W,H=Poster67.H;
        Renderer.ForceSoftware=true;
        byte[] pixels;
        using(var r=new Renderer(IntPtr.Zero,W,H)){
            r.Draw(385.2,false);
            pixels=r.Capture();
        }
        if(pixels.Length!=W*H*4)throw new InvalidDataException("Unexpected native frame size");
        byte[] row=new byte[W*3];
        using(var f=File.Create(@"obj\Poster67.bgr")){
            int i=0;
            for(int y=0;y<H;y++){
                for(int x=0;x<row.Length;x+=3,i+=4){
                    row[x]=pixels[i];row[x+1]=pixels[i+1];row[x+2]=pixels[i+2];
                }
                f.Write(row,0,row.Length);
            }
            if(f.Position!=W*H*3)throw new InvalidDataException();
        }
        Console.WriteLine("PASS RC67 native poster 7680x2160, 24-bit BGR");
    }
}
