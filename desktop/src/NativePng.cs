using System;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    // Read only embedded scene PNGs. One output buffer
    // per slot; COM objects and the source stream stay on the decode thread.
    static class NativePng {
        [DllImport("ole32.dll")] static extern int CoInitializeEx(IP unused,uint mode);
        [DllImport("ole32.dll")] static extern void CoUninitialize();
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls,IP outer,uint context,ref Guid iid,out IP value);
        [DllImport("windowscodecs.dll",ExactSpelling=true)]
        static extern int WICConvertBitmapSource(ref Guid format,IP frame,out IP view);
        delegate int NewStream(IP factory,out IP stream);
        delegate int FromMemory(IP stream,byte* start,int length);
        delegate int Initialize(IP decoder,IP stream,int options);
        delegate int Frame(IP decoder,int index,out IP frame);
        delegate int Size(IP frame,out int width,out int height);
        delegate int Pixels(IP frame,IP rect,int pitch,int bytes,IP dest);

        internal static bool TryRead(UnmanagedMemoryStream source,out BitmapData data,int firstRow=0){
            data=null;
            if(source==null || source.Length<29 || source.Length>int.MaxValue || source.Position!=0)return false;
            // Stick to the RGB and RGBA formats used by the shipped assets.
            // Other PNG variants retain the established GDI+ decode path.
            byte* p=source.PositionPointer;
            if(p[24]!=8 || (p[25]!=6 && p[25]!=2) || p[28]!=0)return false;
            try{return Copy(p,(int)source.Length,firstRow,out data);}
            catch(DllNotFoundException){return false;}
            catch(EntryPointNotFoundException){return false;}
            catch(COMException){return false;}
            finally{GC.KeepAlive(source);}
        }
        static bool Copy(byte* start,int length,int firstRow,out BitmapData data){
            data=null;
            int hr=CoInitializeEx(Nil,0);
            if(hr<0 && hr!=unchecked((int)0x80010106))return false; // already STA
            IP factory=Nil,stream=Nil,decoder=Nil,frame=Nil,view=Nil,dst=Nil;
            try{
                // WIC factory, built-in Windows PNG decoder and 32bppPBGRA.
                var cls=new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
                var iid=new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
                var png=new Guid("e018945b-aa86-4008-9bd4-6777a1e40c11");
                var dec=new Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf");
                var pargb=new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910");
                // IWICImagingFactory::CreateStream, IWICStream::InitializeFromMemory,
                // IWICBitmapDecoder::Initialize / GetFrame, IWICBitmapSource::GetSize / CopyPixels.
                if(CoCreateInstance(ref cls,Nil,1,ref iid,out factory)<0 ||
                   Method<NewStream>(factory,14)(factory,out stream)<0 ||
                   Method<FromMemory>(stream,16)(stream,start,length)<0 ||
                   CoCreateInstance(ref png,Nil,1,ref dec,out decoder)<0 ||
                   Method<Initialize>(decoder,4)(decoder,stream,0)<0 ||
                   Method<Frame>(decoder,13)(decoder,0,out frame)<0)return false;
                int w,h;
                if(Method<Size>(frame,3)(frame,out w,out h)<0 || w<1 || h<1 ||
                    w>16384 || h>16384 || 4L*w*h>TileScene.InitialBudget)return false;
                if(WICConvertBitmapSource(ref pargb,frame,out view)<0)return false;
                // Copy only the part with real backing. Scan0 always points to
                // the start of the allocation, never to an imaginary row zero.
                if(firstRow<0 || firstRow>=h)return false;
                int rows=h-firstRow,pitch=checked(w*4),bytes=checked(pitch*rows);
                int* rect=stackalloc int[4]; // WICRect: X, Y, Width, Height
                rect[0]=0;rect[1]=firstRow;rect[2]=w;rect[3]=rows;
                dst=Marshal.AllocHGlobal(bytes);
                if(Method<Pixels>(view,7)(view,firstRow==0?Nil:(IP)rect,pitch,bytes,dst)<0)return false;
                data=new BitmapData{Width=w,Height=rows,Stride=pitch,PixelFormat=PixelFormat.Format32bppPArgb,Scan0=dst};
                dst=Nil;
                return true;
            }finally{
                if(dst!=Nil)Marshal.FreeHGlobal(dst);
                Drop(ref view);Drop(ref frame);Drop(ref decoder);Drop(ref stream);Drop(ref factory);
                if(hr>=0)CoUninitialize();
            }
        }
    }
}
