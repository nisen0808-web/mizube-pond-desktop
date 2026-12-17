using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using IP=System.IntPtr;
using Marshal=System.Runtime.InteropServices.Marshal;

// On adapters that accumulate handles per texture, keep the texture objects
// and retire one backing pool per long pause. This is never needed by the
// preview, the saver, WARP or the two optional image processing modes.
public sealed unsafe partial class Renderer {
    sealed class TileScene : IDisposable {
        const int TileBytes=65536, PoolFlag=0x20000, TiledFlag=0x40000, ReuseOne=4;
        delegate int Feature(IP device,int feature,int* data,int size);
        delegate void Layout(IP device,IP texture,out int count,IP mips,IP shape,IP n,int first,IP ranges);
        delegate int Remap(IP context,IP texture,int regions,IP start,IP size,IP pool,
                           int ranges,int* flags,int* offsets,int* counts,int options);
        delegate void Barrier(IP context,IP before,IP after);
        sealed class Image {
            public IP texture;
            public int count,offset,w,h;
        }
        readonly Dictionary<string,Image> images=new Dictionary<string,Image>();
        readonly Renderer owner;
        readonly List<string> files;
        IP d2,c2,placeholder,storage;
        int tiles,loaded;
        Task<Decoded[]> decoding;
        Task draining;
        Remap map;
        Barrier barrier;
        internal bool Restoring {get{return storage!=Nil;}}
        internal TileScene(Renderer r,List<string> names){owner=r;files=names;}

        static int Dimension(byte[] p,int i){
            int value=p[i]<<24 | p[i+1]<<16 | p[i+2]<<8 | p[i+3];
            if(value<1 || value>16384)throw new InvalidDataException("Invalid PNG size.");
            return value;
        }
        void Pool(int count,out IP buffer){
            int* desc=stackalloc int[6];
            desc[0]=checked(count*TileBytes);desc[1]=desc[2]=desc[3]=desc[5]=0;desc[4]=PoolFlag;
            Check(Method<Create>(owner.device,3)(owner.device,desc,null,out buffer),"Create tile pool");
        }
        internal bool Initialize(Func<bool> cancelled){
            int* options=stackalloc int[4];
            if(Method<Feature>(owner.device,33)(owner.device,10,options,16)<0 || options[0]<1)return false;
            var dev=new Guid("9d06dffa-d1e5-4d07-83a8-1bb123f2f841");
            var ctx=new Guid("420d5b32-b90c-4da4-bef0-359f6a24a83a");
            if(Marshal.QueryInterface(owner.device,ref dev,out d2)!=0 ||
               Marshal.QueryInterface(owner.context,ref ctx,out c2)!=0)return false;
            var layout=Method<Layout>(d2,52);
            map=Method<Remap>(c2,134);
            barrier=Method<Barrier>(c2,139);
            var assembly=Assembly.GetExecutingAssembly();
            foreach(string file in files){
                if(cancelled!=null && cancelled())throw new OperationCanceledException();
                byte[] h;
                using(var input=new BinaryReader(assembly.GetManifestResourceStream(file)))h=input.ReadBytes(24);
                if(h.Length!=24)return false;
                var item=new Image{w=Dimension(h,16),h=Dimension(h,20),offset=tiles};
                string id=file.Substring(0,file.Length-4);
                images.Add(id,item);
                Tex desc=new Tex{w=item.w,h=item.h,array=1,fmt=87,samples=1,bind=40,misc=TiledFlag|1};
                Check(Method<Create>(owner.device,5)(owner.device,&desc,null,out item.texture),"Create tiled texture");
                layout(d2,item.texture,out item.count,Nil,Nil,Nil,0,Nil);
                if(item.count<1 || item.count>32767-tiles)return false;
                tiles+=item.count;
            }
            Pool(1,out placeholder);
            Allocate();
            return true;
        }
        void MapAll(IP pool,bool empty){
            barrier(c2,Nil,Nil);
            foreach(var item in images.Values){
                int flags=empty?ReuseOne:0,offset=empty?0:item.offset,count=item.count;
                Check(map(c2,item.texture,1,Nil,Nil,pool,1,&flags,&offset,&count,0),"UpdateTileMappings");
            }
            barrier(c2,Nil,Nil);
        }
        void Allocate(){
            Pool(tiles,out storage);
            MapAll(storage,false);
            loaded=0;
        }
        internal void Upload(Decoded data,bool initial){
            var item=images[data.id];
            if(storage==Nil || item.w!=data.data.Width || item.h!=data.data.Height)
                throw new InvalidOperationException("Tiled image mismatch");
            if(initial){
                IP view;
                Check(Method<NewView>(owner.device,7)(owner.device,item.texture,Nil,out view),"Tiled view");
                owner.textures.Add(data.id,view);
            }
            owner.update(owner.context,item.texture,0,Nil,(void*)data.data.Scan0,(uint)data.data.Stride,0);
            owner.makeMips(owner.context,owner.textures[data.id]);
            ++loaded;
        }
        static void Free(Decoded[] batch){
            foreach(var d in batch)if(d!=null)d.Dispose();
        }
        // Workers only decode embedded PNGs. They never touch D3D, the HWND
        // or the presentation clock. An abandoned batch owns its own cleanup.
        static Decoded[] Decode(List<string> names,int start){
            int n=Math.Min(Math.Min(3,Environment.ProcessorCount),names.Count-start);
            var batch=new Decoded[n];
            try{
                Parallel.For(0,n,delegate(int i){
                    var d=batch[i]=new Decoded();
                    d.Read(Assembly.GetExecutingAssembly(),names[start+i],false);
                });
                return batch;
            }catch{Free(batch);throw;}
        }
        void Cancel(){
            var task=decoding;decoding=null;
            if(task!=null)draining=task.ContinueWith(t=>{
                if(t.Status==TaskStatus.RanToCompletion)Free(t.Result);
                else if(t.IsFaulted)GC.KeepAlive(t.Exception);
            },TaskScheduler.Default);
        }
        internal bool Fill(){
            // Never stack another group of full-size bitmaps on a cancelled
            // batch that has not yet released its locks and streams.
            if(draining!=null){
                if(!draining.IsCompleted)return false;
                draining.GetAwaiter().GetResult();
                draining=null;
            }
            if(storage==Nil)Allocate();
            if(decoding!=null){
                if(!decoding.IsCompleted)return false;
                var task=decoding;decoding=null;
                var batch=task.GetAwaiter().GetResult();
                try{foreach(var data in batch)Upload(data,false);}
                finally{Free(batch);}
            }
            if(loaded==files.Count)return true;
            int at=loaded;
            var names=files;
            decoding=Task.Run(()=>Decode(names,at));
            return false;
        }
        internal void Park(){
            Cancel();
            if(storage==Nil)return;
            // No shader can read or write these aliases. Never present until
            // the entire scene has unique backing and every mip is rebuilt.
            IP* unbound=stackalloc IP[8];
            for(int i=0;i<8;i++)unbound[i]=Nil;
            owner.bind(owner.context,0,8,unbound);
            owner.last=Nil;
            MapAll(placeholder,true);
            Drop(ref storage);
            Method<Reset>(owner.context,111)(owner.context);
        }
        public void Dispose(){
            Cancel();
            foreach(var item in images.Values)Drop(ref item.texture);
            images.Clear();
            Drop(ref storage);Drop(ref placeholder);Drop(ref c2);Drop(ref d2);
        }
    }
    TileScene tiles;
    static volatile bool disableTiles;
    internal bool Pooled {get{return tiles!=null;}}
    internal bool PoolLoading {get{return tiles!=null && tiles.Restoring && Parked;}}
    static bool PoolFailure(Exception e){
        // Parallel.For wraps decoding errors. Preserve explicit cancellation
        // and let a lost device go through the ordinary recovery path.
        return e is InvalidOperationException || e is AggregateException || e is InvalidDataException ||
               e is IOException || e is OverflowException || e is OutOfMemoryException;
    }
    void TryTiles(List<string> files,Func<bool> cancelled){
        if(Software || efficient || requestBc7 || disableTiles)return;
        var bank=new TileScene(this,files);
        try{
            if(bank.Initialize(cancelled)){tiles=bank;bank=null;}
            else disableTiles=true;
        }catch(Exception e){
            if(!PoolFailure(e))throw;
            disableTiles=true;
            if(!DeviceHealthy)throw;
        }finally{if(bank!=null)bank.Dispose();}
    }
    internal void DropPool(){
        if(!Parked || tiles==null)return;
        try{tiles.Park();}
        catch(InvalidOperationException){
            // Pause may be entered from a Windows notification. Defer the
            // ordinary-device fallback to the next wake, outside WndProc.
            disableTiles=true;
            ReleaseScene();
        }
    }
    internal bool Refill(){
        if(!Parked || tiles==null)throw new InvalidOperationException("No parked pool");
        try{
            if(!tiles.Fill())return false;
            BindScene();
            Parked=false;
            return true;
        }catch(Exception e){
            if(!PoolFailure(e))throw;
            disableTiles=true;
            ReleaseScene();
            if(!DeviceHealthy)throw;
            return false;
        }
    }
}
