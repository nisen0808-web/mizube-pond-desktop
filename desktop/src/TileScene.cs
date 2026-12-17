using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using IP=System.IntPtr;
using Marshal=System.Runtime.InteropServices.Marshal;

// On compatible adapters, keep the texture objects from the first desktop frame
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
            public int count,offset,w,h,levels;
        }
        readonly Dictionary<string,Image> images=new Dictionary<string,Image>();
        readonly Renderer owner;
        readonly List<string> files;
        IP d2,c2,placeholder,storage;
        int tiles,loaded;
        long initialUploads;
        // Bound the sum of raw BGRA image sizes, including decoded images
        // waiting on the owner thread. This excludes driver and codec scratch.
        const long PixelBudget=140L*1024*1024;
        internal const long InitialBudget=96L*1024*1024;
        sealed class Slot { public string file; public long bytes,cost; public Task<Decoded> task; }
        readonly List<Slot> order=new List<Slot>();
        readonly List<Slot> active=new List<Slot>();
        readonly int parallelism=Math.Min(4,Environment.ProcessorCount);
        long reserved;
        readonly List<Slot> pending=new List<Slot>();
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
        static void CheckCancel(Func<bool> cancelled){
            if(cancelled!=null && cancelled())throw new OperationCanceledException();
        }
        // Size and order the actual embedded images before creating any textures.
        internal bool Plan(Func<bool> cancelled){
            var assembly=Assembly.GetExecutingAssembly();
            foreach(string file in files){
                CheckCancel(cancelled);
                byte[] h;
                long encoded;
                var stream=assembly.GetManifestResourceStream(file);
                if(stream==null)throw new InvalidDataException(file);
                using(var input=new BinaryReader(stream)){
                    encoded=input.BaseStream.Length;
                    h=input.ReadBytes(24);
                }
                if(h.Length!=24)return false;
                var item=new Image{w=Dimension(h,16),h=Dimension(h,20),offset=0};
                string id=file.Substring(0,file.Length-4);
                if(owner!=null && owner.nativeTiles)item.levels=NativeLevels(id);
                images.Add(id,item);
                long bytes=4L*item.w*item.h;
                if(bytes>InitialBudget)return false;
                order.Add(new Slot{file=file,bytes=bytes,cost=bytes+6*encoded});
            }
            // Start expensive PNGs early. Do not change draw order or texture IDs.
            order.Sort((a,b)=>b.cost.CompareTo(a.cost));
            return true;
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
            if(!Plan(cancelled))return false;
            foreach(string file in files){
                CheckCancel(cancelled);
                var item=images[file.Substring(0,file.Length-4)];
                item.offset=tiles;
                bool single=item.levels==1;
                Tex desc=new Tex{w=item.w,h=item.h,levels=item.levels,array=1,fmt=87,samples=1,
                                 bind=single?8:40,misc=single?TiledFlag:(TiledFlag|1)};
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
            ResetQueue();
        }
        void ResetQueue(){
            loaded=0;reserved=0;
            pending.Clear();pending.AddRange(order);
        }
        internal void Upload(Decoded data,bool initial){
            var item=images[data.id];
            if(storage==Nil || item.w!=data.data.Width || item.h!=data.data.Height)
                throw new InvalidOperationException("Tiled image mismatch");
            if(initial){
                IP view;
                Check(Method<NewView>(owner.device,7)(owner.device,item.texture,Nil,out view),"Tiled view");
                try{owner.textures.Add(data.id,view);}
                catch{Drop(ref view);throw;}
            }
            owner.update(owner.context,item.texture,0,Nil,(void*)data.data.Scan0,(uint)data.data.Stride,0);
            if(item.levels!=1)owner.makeMips(owner.context,owner.textures[data.id]);
            // Issue pending copies periodically so large startup transfers don't
            // accumulate in the immediate context. No fence or GPU wait.
            if(initial){
                initialUploads+=4L*item.w*item.h;
                if(initialUploads>=160L*1024*1024){
                    Method<Reset>(owner.context,111)(owner.context);
                    initialUploads=0;
                }
            }
        }
        // Only PNG decode runs off-thread. Never touch D3D from a worker.
        static Decoded Decode(string file){
            var d=new Decoded();
            try{d.ReadTile(Assembly.GetExecutingAssembly(),file);return d;}
            catch{d.Dispose();throw;}
        }
        void Cancel(){
            if(active.Count==0)return;
            var done=new List<Task>();
            foreach(var slot in active){
                done.Add(slot.task.ContinueWith(t=>{
                    if(t.Status==TaskStatus.RanToCompletion)t.Result.Dispose();
                    else if(t.IsFaulted)GC.KeepAlive(t.Exception);
                },TaskScheduler.Default));
                slot.task=null;
            }
            active.Clear();reserved=0;
            draining=Task.WhenAll(done);
        }
        void Schedule(long budget){
            while(active.Count<parallelism && pending.Count!=0){
                int at=0;
                while(at<pending.Count && reserved+pending[at].bytes>budget)at++;
                if(at==pending.Count)return;
                var slot=pending[at];
                pending.RemoveAt(at);
                string name=slot.file;
                slot.task=Task.Run(()=>Decode(name));
                active.Add(slot);
                reserved+=slot.bytes;
            }
        }
        // The initial upload already runs synchronously in the constructor.
        // Only CPU decoding runs on workers. A cancelled constructor must not
        // leave bitmap locks behind for the next renderer or the fallback.
        internal void LoadFirst(Action<Decoded,bool> submit,Func<bool> cancelled){
            ResetQueue();initialUploads=0;
            try{
                CheckCancel(cancelled);
                Schedule(InitialBudget);
                while(loaded<files.Count){
                    CheckCancel(cancelled);
                    if(!Consume(submit,true,cancelled)){
                        if(active.Count==0)throw new InvalidDataException("Invalid texture budget.");
                        var tasks=new Task[active.Count];
                        for(int i=0;i<tasks.Length;i++)tasks[i]=active[i].task;
                        Task.WaitAny(tasks);
                        continue;
                    }
                    CheckCancel(cancelled);
                    Schedule(InitialBudget);
                }
            }finally{
                Cancel();
                if(draining!=null){
                    draining.GetAwaiter().GetResult();
                    draining=null;
                }
                reserved=0;
            }
        }
        bool Consume(Action<Decoded,bool> submit,bool initial,Func<bool> cancelled){
            int i=0;
            while(i<active.Count && !active[i].task.IsCompleted)i++;
            if(i==active.Count)return false;
            var slot=active[i];
            active.RemoveAt(i);
            var task=slot.task;slot.task=null;
            try{
                using(var data=task.GetAwaiter().GetResult()){
                    CheckCancel(cancelled);
                    submit(data,initial);
                    ++loaded;
                }
            }finally{reserved-=slot.bytes;}
            return true;
        }
        internal bool Fill(){
            if(draining!=null){
                if(!draining.IsCompleted)return false;
                draining.GetAwaiter().GetResult();
                draining=null;
            }
            if(storage==Nil)Allocate();
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            Schedule(PixelBudget);
            while(loaded<files.Count){
                if(!Consume(Upload,false,null))return false;
                Schedule(PixelBudget);
                // Yield to visibility and saver checks between uploads.
                if(loaded<files.Count && System.Diagnostics.Stopwatch.GetTimestamp()-start>=
                    System.Diagnostics.Stopwatch.Frequency/125)return false;
            }
            return true;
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
    bool nativeTiles;
    internal bool NeedsFullChains(int w,int h){
        return nativeTiles && tiles!=null && (w!=7680 || h!=2160);
    }
    // Native desktop only. Matte uses explicit LOD zero. The walking sheets
    // map one texel per pixel. Allow trilinear filtering for the rotated
    // squirrel, bird and half-size typist. Zero means the entire chain.
    static int NativeLevels(string id){
        switch(id){
            case "matte": case "house25east": case "house25down":return 1;
            case "branch250": case "branch251": case "perch25":return 2;
            case "desk27type":return 3;
            // Native TrainPixel and the water reflection both request level 0.
            case "train0": case "train1": case "train2": case "train3":
            case "mirror0": case "mirror1": case "mirror2": case "mirror3":return 1;
            // Largest field footprint is 128/76. Leaf cells are ceil(size/2).
            case "field0": case "field1": case "field2":
            case "gcan0": case "gcan1": case "gcan2": case "gcan3":
            case "gcan4": case "gcan5": case "gcan6":return 2;
            // Ripple reflections use 1.10 for the skyline and 1.28 for the
            // sky, plus 0.32 for the mountain. Water glints sample 3.6.
            case "skyline": case "atmos": case "horizon": case "banks":
            case "scuds": case "fuji":return 3;
            case "plate":return 5;
            default:return 0;
        }
    }
    // A change of output size invalidates the native sampling bounds. Revert
    // once per device, before drawing; don't churn on repeated size changes.
    void RestoreFullChains(){
        if(Parked)throw new InvalidOperationException("Refill before resizing a parked pool.");
        nativeTiles=false;
        IP* unbound=stackalloc IP[8];
        for(int i=0;i<8;i++)unbound[i]=Nil;
        bind(context,0,8,unbound);last=Nil;
        foreach(var pair in textures)Marshal.Release(pair.Value);
        textures.Clear();
        tiles.Dispose();tiles=null;
        Method<Reset>(context,111)(context);
        LoadTextures(null,true);
        BindScene();
    }
    static volatile bool disableTiles;
    internal bool Pooled {get{return tiles!=null;}}
    internal bool PoolLoading {get{return tiles!=null && tiles.Restoring && Parked;}}
    static bool PoolFailure(Exception e){
        // Await each decode directly. Preserve explicit cancellation
        // and let a lost device go through the ordinary recovery path.
        return e is InvalidOperationException || e is InvalidDataException ||
               e is IOException || e is OverflowException || e is OutOfMemoryException;
    }
    void TryTiles(List<string> files,Func<bool> cancelled){
        if(Software || efficient || requestBc7 || disableTiles)return;
        var bank=new TileScene(this,files);
        try{
            if(bank.Initialize(cancelled)){
                bank.LoadFirst(bank.Upload,cancelled);
                if(!DeviceHealthy)throw new InvalidOperationException("Device lost during upload.");
                tiles=bank;bank=null;
            }
            else disableTiles=true;
        }catch(Exception e){
            if(!PoolFailure(e) || !DeviceHealthy)throw;
            disableTiles=true;
        }finally{
            if(bank!=null){
                // The new views have not been bound yet. A failed or cancelled
                // initial load must leave an empty table for ordinary textures.
                foreach(var pair in textures)Marshal.Release(pair.Value);
                textures.Clear();
                bank.Dispose();
            }
        }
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
