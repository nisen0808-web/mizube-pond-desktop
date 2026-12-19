using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;

// GDI reads the top-down DIB directly from the executable's mapped resource.
// Never allocate another full-size bitmap, decoder, timer or rendering device.
internal static class Poster67 {
    internal const int W=7680,H=2160;
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public uint Size;
        public int Width,Height;
        public ushort Planes,Bits;
        public uint Compression,Bytes;
        public int X,Y;
        public uint Colors,Important;
    }
    [DllImport("gdi32.dll",ExactSpelling=true)]
    static extern int StretchDIBits(IntPtr dc,int x,int y,int w,int h,int sx,int sy,int sw,int sh,
        IntPtr data,ref Header info,uint usage,uint op);
    [DllImport("gdi32.dll",ExactSpelling=true)]
    static extern int SetStretchBltMode(IntPtr dc,int mode);
    internal static unsafe bool Paint(Graphics g,Rectangle bounds){
        if(bounds.Width<=512 || bounds.Height<=144)return false;
        using(var stream=typeof(Poster67).Assembly.GetManifestResourceStream("Poster67.bgr")){
            var data=stream as UnmanagedMemoryStream;
            if(data==null || data.Length!=W*H*3)return false;
            double scale=Math.Min(bounds.Width/(double)W,bounds.Height/(double)H);
            int w=(int)Math.Round(W*scale),h=(int)Math.Round(H*scale);
            if(w!=bounds.Width || h!=bounds.Height)g.Clear(Color.Black);
            var info=new Header{Size=40,Width=W,Height=-H,Planes=1,Bits=24,Bytes=W*H*3};
            var dc=g.GetHdc();
            try{
                int prior=(w==W && h==H)?0:SetStretchBltMode(dc,4);
                int lines=StretchDIBits(dc,bounds.X+(bounds.Width-w)/2,bounds.Y+(bounds.Height-h)/2,w,h,
                    0,0,W,H,(IntPtr)data.PositionPointer,ref info,0,0x00CC0020);
                if(prior!=0)SetStretchBltMode(dc,prior);
                return lines>0;
            }finally{g.ReleaseHdc(dc);GC.KeepAlive(stream);}
        }
    }
}
