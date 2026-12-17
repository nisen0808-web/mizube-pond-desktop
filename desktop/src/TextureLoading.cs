using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using IP=System.IntPtr;
public sealed unsafe partial class Renderer {
    sealed class Decoded : IDisposable {
        Stream stream;
        Bitmap pixels;
        public BitmapData data;
        public string id;
        public CellCrop plan;
        public void Read(Assembly a,string file,bool pack){
            id=file.Substring(0,file.Length-4);
            stream=a.GetManifestResourceStream(file);
            if(stream==null)throw new InvalidDataException(file);
            pixels=new Bitmap(stream,false);
            if(pack){
                var smaller=CompactAtlas(id,pixels,out plan);
                if(smaller!=null){
                    pixels.Dispose();pixels=smaller;
                }else plan=null;
            }
            data=pixels.LockBits(new Rectangle(Point.Empty,pixels.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        }
        // transfer is owned by this slot until upload or cancellation. No
        // WIC object crosses from the decoder to the rendering thread.
        IP transfer;
        public void ReadImage(Assembly a,string file,bool pack){
            id=file.Substring(0,file.Length-4);
            // Only these sheets need the full bitmap for per-cell alpha checks.
            if(pack && plans.ContainsKey(id)){Read(a,file,true);return;}
            using(var source=a.GetManifestResourceStream(file)){
                if(source==null)throw new InvalidDataException(file);
                if(NativePng.TryRead(source as UnmanagedMemoryStream,out data)){
                    transfer=data.Scan0;
                    return;
                }
            }
            Read(a,file,false);
        }
        public void Dispose(){
            if(transfer!=IP.Zero){
                System.Runtime.InteropServices.Marshal.FreeHGlobal(transfer);
                transfer=IP.Zero;data=null;
                return;
            }
            if(data!=null)pixels.UnlockBits(data);
            if(pixels!=null)pixels.Dispose();
            if(stream!=null)stream.Dispose();
        }
    }
    void LoadTextures(Func<bool> cancelled,bool preferTiles){
        var assembly=Assembly.GetExecutingAssembly();
        var names=new List<string>();
        foreach(var n in assembly.GetManifestResourceNames())
            if(n!="SaverPreview.png" && n.EndsWith(".png",StringComparison.Ordinal))names.Add(n);
        if(preferTiles){
            TryTiles(names,cancelled);
            if(tiles!=null)return;
        }
        // Bound simultaneous decodes; only the owning thread touches D3D.
        int max=Math.Max(1,Math.Min(3,Environment.ProcessorCount));
        for(int start=0;start<names.Count;start+=max){
            if(cancelled!=null && cancelled())throw new OperationCanceledException();
            var batch=new Decoded[Math.Min(max,names.Count-start)];
            try{
                Parallel.For(0,batch.Length,delegate(int index){
                    var d=batch[index]=new Decoded();
                    d.ReadImage(assembly,names[start+index],efficient);
                });
                foreach(var d in batch){
                    if(cancelled!=null && cancelled())throw new OperationCanceledException();
                    textures.Add(d.id,UploadOptional(d.id,d.data));
                    if(d.plan!=null)croppedCells.Add(d.id,d.plan);
                }
            }finally{foreach(var d in batch)if(d!=null)d.Dispose();}
        }
    }
    // The immediate context may stage an entire UpdateSubresource. Keep the
    // size of each copy small, also on wake. Flush issues work asynchronously;
    // it does not impose a limit on driver allocations or wait for completion.
    const int BandBytes=512*1024, BatchBytes=2*1024*1024;
    // Narrow rectangles otherwise leave a large staging allocation cached
    // for each distinct upload size on some drivers. Use 64 KiB bands only
    // for the native tiled scene. Ordinary textures keep the original limits.
    const int TileBand=64*1024, TileBatch=4*TileBand;
    int queuedBytes;
    Reset flushCopies;
    void UploadPixels(IP texture,BitmapData data,int firstRow=0,bool tiled=false){
        if(flushCopies==null)flushCopies=Method<Reset>(context,111);
        UploadRows(context,texture,data,update,flushCopies,ref queuedBytes,firstRow,tiled:tiled);
    }
    static void UploadRows(IP ctx,IP texture,BitmapData data,Update write,Reset flush,ref int queued,int firstRow=0,
                           int left=0,int right=0,int bottom=0,bool tiled=false){
        int w=data.Width,h=data.Height,stride=data.Stride;
        if(right==0)right=w;
        if(bottom==0)bottom=h;
        if(w<1 || h<1 || w>16384 || h>16384 || firstRow<0 || firstRow>=h || data.Scan0==Nil ||
           left<0 || right<=left || right>w || bottom<=firstRow || bottom>h ||
           stride==int.MinValue || Math.Abs(stride)<w*4)throw new InvalidDataException("Invalid BGRA layout.");
        // D3D takes an unsigned source pitch. Send bottom-up inputs one row
        // at a time in logical order. All shipped PNGs have positive stride.
        int pitch=stride>0?stride:w*4;
        int rows=stride>0?Math.Max(1,(tiled?TileBand:BandBytes)/pitch):1;
        int* box=stackalloc int[6]; // D3D11_BOX, right/bottom/back exclusive
        box[0]=left;box[2]=0;box[3]=right;box[5]=1;
        for(int y=firstRow;y<bottom;y+=rows){
            box[1]=y;box[4]=Math.Min(bottom,y+rows);
            byte* src=(byte*)data.Scan0+(long)y*stride+4*left;
            write(ctx,texture,0,y==0 && box[4]==h && left==0 && right==w?Nil:(IP)box,src,(uint)pitch,0);
            queued+=(box[4]-y)*(right-left)*4;
            if(queued>=(tiled?TileBatch:BatchBytes)){flush(ctx);queued=0;}
        }
    }
    IP Upload(BitmapData data){
        Tex t=new Tex{w=data.Width,h=data.Height,levels=0,array=1,fmt=87,samples=1,bind=40,misc=1};
        IP image=Nil,view=Nil;
        try{
            Check(Method<Create>(device,5)(device,&t,null,out image),"Texture "+t.w+"x"+t.h);
            UploadPixels(image,data);
            Check(Method<NewView>(device,7)(device,image,Nil,out view),"Texture resource");
            makeMips(context,view);
            return view;
        }finally{Drop(ref image);}
    }
}
