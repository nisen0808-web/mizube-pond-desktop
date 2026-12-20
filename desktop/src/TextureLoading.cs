using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using IP=System.IntPtr;
public sealed unsafe partial class Renderer {
    // Short chains are for the ordinary texture path at 7680 x 2160 only.
    // Levels32 covers resources with explicit LOD bounds in Scene.hlsl.
    // WARP also has a sprite-based train path with implicit gradients.
    bool nativeOrdinary32;
    readonly List<string> shortChains32=new List<string>();
    int Levels32(string id){
        if(!nativeOrdinary32)return 0;
        switch(id){
            case "train0": case "train1": case "train2": case "train3":
                return Software?0:NativeLevels(id);
            case "matte": case "plate": case "skyline": case "atmos":
            case "fuji": case "horizon": case "banks": case "scuds":
            case "mirror0": case "mirror1": case "mirror2": case "mirror3":
                return NativeLevels(id);
            default:return 0;
        }
    }
    // Native high-efficiency mode uses ordinary textures, even on tiled GPUs.
    // FitAtlas shrinks the drawn cell and its texel rectangle in proportion,
    // so the native tiled-path LOD bounds still hold for a verified crop.
    // Never truncate a BC7 candidate or its fallback. Unchanged sprite sizes
    // matter too: a higher resolution replacement may need deeper levels.
    static int SpriteLevels68(string id,int w,int h,bool cropped,bool bc7){
        if(cropped)return bc7?0:NativeLevels(id);
        switch(id){
            case "field0": case "field1": case "field2":
                return w==1024 && h==1024 ? NativeLevels(id) : 0;
            case "gcan0": case "gcan1": case "gcan2": case "gcan3":
            case "gcan4": case "gcan5": case "gcan6":
                int i=id[4]-'0';
                return w==((GroveHanging[i,2]+1)/2+4)*5 && h==((GroveHanging[i,3]+1)/2+4)*3
                    ? NativeLevels(id) : 0;
            default:return 0;
        }
    }
    void Store32(Decoded d){
        if(d.bc68!=null && StorePacked68(d))return;
        int levels=Levels32(d.id);
        if(d.plan!=null)levels=0;
        if(levels==0 && nativeOrdinary32 && efficient && !Software)
            levels=SpriteLevels68(d.id,d.data.Width,d.data.Height,d.plan!=null,requestBc7);
        IP view=levels==0?UploadOptional(d.id,d.data):Upload(d.data,levels);
        try{textures.Add(d.id,view);}
        catch{Drop(ref view);throw;}
        if(levels!=0)shortChains32.Add(d.id);
        if(d.plan!=null)croppedCells.Add(d.id,d.plan);
    }

    // ID3D11View::GetResource returns an owned reference. Copy only mip 0
    // while the old view is still valid. Rebuild lower levels on the GPU.
    delegate void GetResource32(IP view,out IP resource);
    delegate void Describe32(IP texture,out Tex desc);
    delegate void CopyRegion32(IP ctx,IP dst,uint dstSub,uint x,uint y,uint z,IP src,uint srcSub,IP box);
    IP FullView32(IP original){
        IP source=Nil,image=Nil,view=Nil;
        try{
            Method<GetResource32>(original,7)(original,out source);
            Tex desc;
            Method<Describe32>(source,10)(source,out desc);
            if(desc.fmt!=87 || desc.samples!=1 || desc.array!=1 || desc.usage!=0)
                throw new InvalidOperationException("Expected an ordinary BGRA image");
            desc.levels=0;desc.bind=40;desc.misc=1;
            Check(Method<Create>(device,5)(device,&desc,null,out image),"Restore mip chain");
            Method<CopyRegion32>(context,46)(context,image,0,0,0,0,source,0,Nil);
            Check(Method<NewView>(device,7)(device,image,Nil,out view),"Restore texture view");
            makeMips(context,view);
            IP result=view;view=Nil;
            return result;
        }finally{Drop(ref view);Drop(ref image);Drop(ref source);}
    }
    void EnsureScale32(int w,int h){
        if(!nativeOrdinary32 || (w==7680 && h==2160))return;
        if(shortChains32.Count!=0){
            IP* empty=stackalloc IP[8];
            for(int i=0;i<8;i++)empty[i]=Nil;
            bind(context,0,8,empty);last=Nil;
            try{
                // Commit one texture at a time. A failed allocation leaves
                // the current old view owned and the remaining work retryable.
                while(shortChains32.Count!=0){
                    int i=shortChains32.Count-1;
                    string id=shortChains32[i];
                    IP old=textures[id];
                    IP replacement=FullView32(old);
                    textures[id]=replacement;
                    shortChains32.RemoveAt(i);
                    Drop(ref old);
                }
            }finally{BindScene();}
        }
        nativeOrdinary32=false;
    }
    void DropSky32(){
        if(skyView!=Nil)UnbindSky();
        FreeSky();
        skyScreenWidth=skyScreenHeight=0;
        skyTick=-1;
    }
    sealed class Decoded : IDisposable {
        Stream stream;
        Bitmap pixels;
        public BitmapData data;
        public byte[] bc68;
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
        public int originY;
        // Compact WIC's private, top-down PBGRA plane in place. Every
        // destination starts at or before its source and CopyCells walks
        // rows and pixels forward. A stale gutter can be discovered after
        // earlier rows were moved: discard that plane and re-read the asset.
        bool Compact67(CellCrop crop){
            if(data.Width!=crop.W*crop.Cols || data.Height!=crop.H*crop.Rows ||
               data.Stride!=data.Width*4 || data.PixelFormat!=PixelFormat.Format32bppPArgb)return false;
            int w=crop.Width*crop.Cols,h=crop.Height*crop.Rows;
            var compact=new BitmapData{Width=w,Height=h,Stride=4*w,Scan0=transfer,PixelFormat=data.PixelFormat};
            if(!CopyCells(crop,data,compact))return false;
            data=compact;plan=crop;
            return true;
        }
        public void ReadImage(Assembly a,string file,bool pack,int firstRow=0){
            originY=0; // GDI+ fallback always returns a full image.
            id=file.Substring(0,file.Length-4);
            CellCrop crop=null;
            if(pack && plans.TryGetValue(id,out crop))firstRow=0;
            using(var source=a.GetManifestResourceStream(file)){
                if(source==null)throw new InvalidDataException(file);
                if(NativePng.TryRead(source as UnmanagedMemoryStream,out data,firstRow)){
                    originY=firstRow;
                    transfer=data.Scan0;
                    if(crop==null || Compact67(crop))return;
                    Dispose();
                }
            }
            Read(a,file,crop!=null);
        }
        public void Dispose(){
            bc68=null;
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
    // Budget the raw BGRA planes only. Driver, bitmap and atlas scratch
    // allocations are separate. Decode an oversized sheet by itself.
    const long DecodeBudget31=80L*1024*1024;
    static long Plane31(byte[] h){
        if(h.Length!=24 || h[0]!=137 || h[1]!=80 || h[2]!=78 || h[3]!=71 ||
           h[4]!=13 || h[5]!=10 || h[6]!=26 || h[7]!=10 ||
           h[8]!=0 || h[9]!=0 || h[10]!=0 || h[11]!=13 ||
           h[12]!=73 || h[13]!=72 || h[14]!=68 || h[15]!=82)throw new InvalidDataException("PNG IHDR");
        int w=h[16]<<24 | h[17]<<16 | h[18]<<8 | h[19];
        int t=h[20]<<24 | h[21]<<16 | h[22]<<8 | h[23];
        if(w<1 || w>16384 || t<1 || t>16384)throw new InvalidDataException("PNG dimensions");
        return 4L*w*t;
    }
    static long[] RawSizes31(Assembly a,List<string> names,Func<bool> cancelled){
        var sizes=new long[names.Count];
        for(int i=0;i<names.Count;i++){
            if(cancelled!=null && cancelled())throw new OperationCanceledException();
            using(var stream=a.GetManifestResourceStream(names[i])){
                if(stream==null)throw new InvalidDataException(names[i]);
                using(var r=new BinaryReader(stream))sizes[i]=Plane31(r.ReadBytes(24));
            }
        }
        return sizes;
    }
    static int BatchCount31(long[] sizes,int start,int max){
        long total=sizes[start];int n=1;
        while(n<max && start+n<sizes.Length && total+sizes[start+n]<=DecodeBudget31)
            total+=sizes[start+n++];
        return n;
    }
    void LoadTextures(Func<bool> cancelled,bool preferTiles){
        var assembly=Assembly.GetExecutingAssembly();
        var names=new List<string>();
        foreach(var n in assembly.GetManifestResourceNames())
            if(n!="SaverPreview.png" && n.EndsWith(".png",StringComparison.Ordinal))names.Add(n);
        if(preferTiles){
            TryTiles(names,cancelled);
            if(tiles!=null){nativeOrdinary32=false;return;}
        }
        // Bound simultaneous decodes; only the owning thread touches D3D.
        int max=Math.Max(1,Math.Min(3,Environment.ProcessorCount));
        long[] sizes31=RawSizes31(assembly,names,cancelled);
        LoadOrdinary67(assembly,names,sizes31,efficient,max,cancelled,Store32,requestBc7 && SupportsBc7());
    }
    static Decoded DecodeOrdinary67(Assembly a,string file,bool pack,bool packed68=false){
        var item=new Decoded();
        try{
            if(!packed68 || !ReadPacked68(item,a,file,pack))item.ReadImage(a,file,pack);
            return item;
        }
        catch{item.Dispose();throw;}
    }
    // Slide the same 80 MiB / three-image window by one after each
    // upload. The decoder no longer waits for the entire prior batch
    // to finish. Only the owning thread tests cancellation or calls D3D.
    static void LoadOrdinary67(Assembly a,List<string> names,long[] sizes,bool pack,int max,
                               Func<bool> cancelled,Action<Decoded> upload,bool packed68=false){
        int next=0;
        var jobs=new Task<Decoded>[max];
        try{
            for(int i=0;i<names.Count;i++){
                if(cancelled!=null && cancelled())throw new OperationCanceledException();
                int end=i+BatchCount31(sizes,i,max);
                while(next<end){
                    string file=names[next];
                    jobs[next%max]=Task.Run(()=>DecodeOrdinary67(a,file,pack,packed68));
                    ++next;
                }
                int slot=i%max;
                using(var image=jobs[slot].GetAwaiter().GetResult()){
                    jobs[slot]=null;
                    if(cancelled!=null && cancelled())throw new OperationCanceledException();
                    upload(image);
                }
            }
        }finally{
            // Fault and cancellation retain no worker-owned bitmaps. Observe
            // secondary failures without hiding the original exception.
            foreach(var job in jobs){
                if(job==null)continue;
                Decoded pending;
                try{pending=job.GetAwaiter().GetResult();}
                catch(Exception){continue;}
                pending.Dispose();
            }
        }
    }
    // The immediate context may stage an entire UpdateSubresource. Keep the
    // size of each copy small, also on wake. Flush issues work asynchronously;
    // it does not impose a limit on driver allocations or wait for completion.
    const int BandBytes=512*1024, BatchBytes=2*1024*1024;
    // Bound the copied payload on native tiled scenes. Source row spacing
    // can be much larger than the rectangle and is passed through to D3D.
    // This is not a bound on driver allocations.
    const int TileBand=64*1024, TileBatch=4*TileBand;
    int queuedBytes;
    Reset flushCopies;
    void UploadPixels(IP texture,BitmapData data,int firstRow=0,bool tiled=false,int originY=0){
        if(flushCopies==null)flushCopies=Method<Reset>(context,111);
        UploadRows(context,texture,data,update,flushCopies,ref queuedBytes,firstRow,tiled:tiled,originY:originY);
    }
    static void UploadRows(IP ctx,IP texture,BitmapData data,Update write,Reset flush,ref int queued,int firstRow=0,
                           int left=0,int right=0,int bottom=0,bool tiled=false,int originY=0){
        // Boxes use full texture coordinates. Only the CPU pointer is local.
        if(originY<0 || originY>=16384 || data.Height<1 || data.Height>16384-originY || firstRow<originY)
            throw new InvalidDataException("Invalid source row range.");
        int w=data.Width,h=data.Height+originY,stride=data.Stride;
        if(right==0)right=w;
        if(bottom==0)bottom=h;
        if(w<1 || h<1 || w>16384 || h>16384 || firstRow<0 || firstRow>=h || data.Scan0==Nil ||
           left<0 || right<=left || right>w || bottom<=firstRow || bottom>h ||
           stride==int.MinValue || Math.Abs(stride)<w*4)throw new InvalidDataException("Invalid BGRA layout.");
        // D3D takes an unsigned source pitch. Send bottom-up inputs one row
        // at a time in logical order. All shipped PNGs have positive stride.
        int pitch=stride>0?stride:w*4;
        int copyBytes=(right-left)*4;
        int rows=stride>0?Math.Max(1,tiled?TileBand/copyBytes:BandBytes/pitch):1;
        int* box=stackalloc int[6]; // D3D11_BOX, right/bottom/back exclusive
        box[0]=left;box[2]=0;box[3]=right;box[5]=1;
        for(int y=firstRow;y<bottom;y+=rows){
            box[1]=y;box[4]=Math.Min(bottom,y+rows);
            byte* src=(byte*)data.Scan0+(long)(y-originY)*stride+4*left;
            write(ctx,texture,0,y==0 && box[4]==h && left==0 && right==w?Nil:(IP)box,src,(uint)pitch,0);
            queued+=(box[4]-y)*copyBytes;
            if(queued>=(tiled?TileBatch:BatchBytes)){flush(ctx);queued=0;}
        }
    }
    IP Upload(BitmapData data){return Upload(data,0);}
    IP Upload(BitmapData data,int levels){
        Tex t=new Tex{w=data.Width,h=data.Height,levels=levels,array=1,fmt=87,samples=1,bind=levels==1?8:40,misc=levels==1?0:1};
        IP image=Nil,view=Nil;
        try{
            Check(Method<Create>(device,5)(device,&t,null,out image),"Texture "+t.w+"x"+t.h);
            UploadPixels(image,data);
            Check(Method<NewView>(device,7)(device,image,Nil,out view),"Texture resource");
            if(levels!=1)makeMips(context,view);
            IP result=view;view=Nil;
            return result;
        }finally{Drop(ref view);Drop(ref image);}
    }
}
