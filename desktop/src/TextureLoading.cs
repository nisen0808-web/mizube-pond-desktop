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
        public void ReadTile(Assembly a,string file){
            id=file.Substring(0,file.Length-4);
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
                    d.Read(assembly,names[start+index],efficient);
                });
                foreach(var d in batch){
                    if(cancelled!=null && cancelled())throw new OperationCanceledException();
                    textures.Add(d.id,UploadOptional(d.id,d.data));
                    if(d.plan!=null)croppedCells.Add(d.id,d.plan);
                }
            }finally{foreach(var d in batch)if(d!=null)d.Dispose();}
        }
    }
    IP Upload(BitmapData data){
        Tex t=new Tex{w=data.Width,h=data.Height,levels=0,array=1,fmt=87,samples=1,bind=40,misc=1};
        IP image=Nil,view=Nil;
        try{
            Check(Method<Create>(device,5)(device,&t,null,out image),"Texture "+t.w+"x"+t.h);
            update(context,image,0,Nil,(void*)data.Scan0,(uint)data.Stride,0);
            Check(Method<NewView>(device,7)(device,image,Nil,out view),"Texture resource");
            makeMips(context,view);
            return view;
        }finally{Drop(ref image);}
    }
}
