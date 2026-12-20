using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using IP=System.IntPtr;
using Marshal=System.Runtime.InteropServices.Marshal;

// Compatible desktops retire one backing pool per long pause. The native
// saver also uses this layout. Native efficient mode supports the cropped
// layout. Preview, WARP and BC7 retain their ordinary texture paths.
public sealed unsafe partial class Renderer {
    sealed partial class TileScene : IDisposable {
        const int TileBytes=65536, PoolFlag=0x20000, TiledFlag=0x40000, ReuseOne=4;
        const int HiddenRows=512, HiddenTiles=(HiddenRows/128)*60;
        delegate int Feature(IP device,int feature,int* data,int size);
        delegate void Layout(IP device,IP texture,out int count,IP mips,IP shape,IP n,int first,IP ranges);
        delegate int Remap(IP context,IP texture,int regions,IP start,IP size,IP pool,
                           int ranges,int* flags,int* offsets,int* counts,int options);
        delegate void Barrier(IP context,IP before,IP after);
        sealed class Image {
            public IP texture;
            public int count,offset,w,h,levels,skip;
            public string cells;
            public bool crop;
            public int saved;
            public int[] flags,starts,lengths;
        }
        readonly Dictionary<string,Image> images=new Dictionary<string,Image>();
        readonly Renderer owner;
        readonly List<string> files;
        IP d2,c2,placeholder,storage;
        int tiles,loaded;
        // Bound the sum of raw BGRA image sizes, including decoded images
        // waiting on the owner thread. This excludes driver and codec scratch.
        // Plan already rejects any single image larger than InitialBudget.
        const long PixelBudget=InitialBudget;
        internal const long InitialBudget=96L*1024*1024;
        sealed class Slot { public string file; public Image image; public long bytes,cost; public Task<Decoded> task; }
        readonly List<Slot> order=new List<Slot>();
        readonly List<Slot> active=new List<Slot>();
        readonly int parallelism=Math.Min(4,Environment.ProcessorCount);
        long reserved;
        readonly List<Slot> pending=new List<Slot>();
        Task draining;
        // Each queue has its own flag. A new refill cannot revive abandoned
        // work, even if the thread pool starts a retired task late.
        sealed class DecodeRun67 {internal volatile bool stopped;}
        DecodeRun67 run67;
        Remap map;
        Barrier barrier;
        internal bool Restoring {get{return storage!=Nil || active.Count!=0;}}
        internal bool ReadyToMap {get;private set;}
        internal bool Primed {get;private set;}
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
                // Reserve the original decoder plane, even when the texture
                // on the GPU will contain only the verified cell interiors.
                long bytes=4L*item.w*item.h;
                if(bytes>InitialBudget)return false;
                if(owner!=null && owner.nativeTiles){
                    item.levels=NativeLevels(id);
                    CellCrop plan;
                    if(owner.efficient && plans.TryGetValue(id,out plan)){
                        if(item.w!=plan.Cols*plan.W || item.h!=plan.Rows*plan.H)return false;
                        item.crop=true;
                        item.w=plan.Cols*plan.Width;item.h=plan.Rows*plan.Height;
                    }
                }
                images.Add(id,item);
                order.Add(new Slot{file=file,image=item,bytes=bytes,cost=bytes+6*encoded});
            }
            // Start expensive PNGs early. Do not change draw order or texture IDs.
            order.Sort((a,b)=>b.cost.CompareTo(a.cost));
            return true;
        }
        // Only native desktop mip 0. Ground first reads plate on row 576.
        // The earliest train lookup in matte reaches row 544 including
        // filtering. Water, shore and the glint mips read further down.
        // Reject packed or unexpected D3D11_SUBRESOURCE_TILING layouts.
        struct Grid {public uint width;public ushort height,depth;public uint start;}
        void PlanTiles(Layout layout,Image item,string file){
            if(!owner.nativeTiles || owner.Software)return;
            bool trim=item.w==7680 && item.h==2160 && (file=="matte.png" || file=="plate.png");
            string cells=disableUniform?null:UniformTiles.Lookup(file,item.w,item.h);
            if(!trim && cells==null)return;
            int* shape=stackalloc int[3];shape[0]=shape[1]=shape[2]=0;
            Grid grid=new Grid();
            int n=1,count;
            layout(d2,item.texture,out count,Nil,(IP)shape,(IP)(&n),0,(IP)(&grid));
            int cols=(item.w+127)/128,rows=(item.h+127)/128;
            if(n!=1 || count!=item.count || count<cols*rows ||
               shape[0]!=128 || shape[1]!=128 || shape[2]!=1 ||
               grid.start!=0 || grid.width!=cols || grid.height!=rows || grid.depth!=1)return;
            if(trim)item.skip=HiddenTiles;
            if(cells!=null && cells.Length==cols*rows)PlanUniform(item,cells);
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
                PlanTiles(layout,item,file);
                // Tier 1 must have valid mappings even for unread texels.
                // Give each trimmed texture its own single padding tile.
                tiles+=item.count-item.skip+(item.skip==0?0:1)-item.saved;
            }
            Pool(1,out placeholder);
            Allocate();
            return true;
        }
        void MapAll(IP pool,bool empty){
            barrier(c2,Nil,Nil);
            int* flags=stackalloc int[2];int* offsets=stackalloc int[2];int* counts=stackalloc int[2];
            foreach(var item in images.Values){
                if(!empty && item.cells!=null){
                    fixed(int* f=item.flags,s=item.starts,n=item.lengths)
                        Check(map(c2,item.texture,1,Nil,Nil,pool,item.flags.Length,f,s,n,0),"Map uniform tiles");
                    continue;
                }
                int skip=empty?0:item.skip;
                int last=skip==0?0:1;
                if(skip!=0){flags[0]=ReuseOne;offsets[0]=item.offset;counts[0]=skip;}
                flags[last]=empty?ReuseOne:0;
                offsets[last]=empty?0:item.offset+last;
                counts[last]=item.count-skip;
                Check(map(c2,item.texture,1,Nil,Nil,pool,last+1,flags,offsets,counts,0),"UpdateTileMappings");
            }
            barrier(c2,Nil,Nil);
        }
        void Allocate(){
            Pool(tiles,out storage);
            MapAll(storage,false);
        }
        void ResetQueue(){
            loaded=0;reserved=0;
            pending.Clear();pending.AddRange(order);
        }
        static readonly byte[] padding=new byte[TileBytes];
        void ClearPadding(Image item){
            // Initialize through ONE virtual tile only. All other aliases
            // are read-only, including during generation of the lower mips.
            int* box=stackalloc int[6];
            box[0]=box[1]=box[2]=0;box[3]=box[4]=128;box[5]=1;
            fixed(byte* blank=padding)
                owner.update(owner.context,item.texture,0,(IP)box,blank,128*4,0);
            barrier(c2,Nil,Nil);
        }
        internal void Upload(Decoded data,bool initial){
            var item=images[data.id];
            if(storage==Nil || item.crop!=(data.plan!=null) || item.w!=data.data.Width ||
               (data.originY!=0 && (item.skip==0 || data.originY!=HiddenRows)) ||
               item.h-data.originY!=data.data.Height)
                throw new InvalidOperationException("Tiled image mismatch");
            if(initial){
                IP view;
                Check(Method<NewView>(owner.device,7)(owner.device,item.texture,Nil,out view),"Tiled view");
                try{owner.textures.Add(data.id,view);}
                catch{Drop(ref view);throw;}
                if(item.crop)owner.croppedCells.Add(data.id,data.plan);
            }
            if(item.skip!=0)ClearPadding(item);
            if(item.cells!=null)UploadUniform(item,data.data,data.originY);
            else owner.UploadPixels(item.texture,data.data,item.skip==0?0:HiddenRows,owner.nativeTiles,data.originY);
            if(item.levels!=1)owner.makeMips(owner.context,owner.textures[data.id]);
        }
        // Workers only use snapshots. Cancellation may dispose the scene
        // and clear its image dictionary while a decode is still running.
        static Decoded Decode(string file,string cells,int skip,bool crop,DecodeRun67 run){
            if(run.stopped)throw new OperationCanceledException();
            var d=new Decoded();
            try{
                // PlanTiles only sets skip after validating native tile layout.
                // Keep full-size reservations so GDI+ retry always fits.
                d.ReadImage(Assembly.GetExecutingAssembly(),file,crop,skip==0?0:HiddenRows);
                if(crop && d.plan==null)throw new InvalidDataException("Atlas no longer fits tiled layout.");
                if(cells!=null && !run.stopped)CheckUniform(cells,skip,d.data,d.originY);
                return d;
            }
            catch{d.Dispose();throw;}
        }
        internal bool InterruptMapped(){
            if(storage==Nil)return false;
            // Called between Fill steps on the owner thread. Retain only
            // completed uploads. Reschedule unfinished slots after the
            // cancelled decoders have disposed their results.
            pending.AddRange(active);
            Cancel();
            pending.Sort((a,b)=>b.cost.CompareTo(a.cost));
            return true;
        }
        void Cancel(){
            if(run67!=null){run67.stopped=true;run67=null;}
            Primed=false;
            ReadyToMap=false;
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
        void Schedule(long budget,int limit=4){
            while(active.Count<parallelism && active.Count<limit && pending.Count!=0){
                int at=0;
                while(at<pending.Count && reserved+pending[at].bytes>budget)at++;
                if(at==pending.Count)return;
                var slot=pending[at];
                pending.RemoveAt(at);
                string name=slot.file,cells=slot.image.cells;
                int skip=slot.image.skip;
                bool crop=slot.image.crop;
                var run=run67??(run67=new DecodeRun67());
                slot.task=Task.Run(()=>Decode(name,cells,skip,crop,run));
                active.Add(slot);
                reserved+=slot.bytes;
            }
        }
        // During the existing clear-window confirmation, overlap exactly one
        // decode with the wait. No D3D work, mapping or pixel publication here.
        internal bool Prime(){
            if(storage!=Nil || active.Count!=0 || ReadyToMap)return false;
            if(draining!=null){
                // Never wait for a cancelled worker on the UI thread.
                if(draining.Status!=TaskStatus.RanToCompletion)return false;
                draining=null;
            }
            ResetQueue();
            Schedule(InitialBudget,1);
            Primed=active.Count==1;
            return Primed;
        }
        internal void CancelPrime(){if(Primed)Cancel();}
        // The initial upload already runs synchronously in the constructor.
        // Only decode and pixel checks run on workers. A cancelled constructor must not
        // leave bitmap locks behind for the next renderer or the fallback.
        internal void LoadFirst(Action<Decoded,bool> submit,Func<bool> cancelled){
            ResetQueue();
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
            bool wasPrimed=Primed;
            Primed=false;
            if(draining!=null){
                if(!draining.IsCompleted)return false;
                draining.GetAwaiter().GetResult();
                draining=null;
            }
            // Decode into the existing bounded queue before committing any
            // video memory. Give the host a visibility check at the boundary.
            if(storage==Nil){
                if(active.Count==0 || wasPrimed){
                    if(!wasPrimed)ResetQueue();
                    Schedule(PixelBudget);
                    if(active.Count==0)throw new InvalidDataException("Invalid texture budget.");
                }
                if(!ReadyToMap){
                    foreach(var slot in active){
                        if(!slot.task.IsCompleted)continue;
                        slot.task.GetAwaiter().GetResult();
                        ReadyToMap=true;
                        break;
                    }
                    return false;
                }
                ReadyToMap=false;
                Allocate();
            }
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
        // The efficient non-native route restores a full chain from each
        // PNG. Retire the previous plate reference and atlas transforms first.
        FreeLayers64();croppedCells.Clear();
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
    static volatile bool disableTiles,disableUniform,disableEfficientTiles70;
    internal bool Pooled {get{return tiles!=null;}}
    internal bool PoolLoading {get{return tiles!=null && tiles.Restoring && Parked;}}
    internal bool InterruptMapped(){return Parked && tiles!=null && tiles.InterruptMapped();}
    internal bool CheckBeforeMap {get{return Parked && tiles!=null && tiles.ReadyToMap;}}
    internal bool WindowDecodePending {get{return tiles!=null && tiles.Primed;}}
    internal bool PrimeWindowDecode(){
        return Parked && nativeTiles && tiles!=null && MatchesSettings && tiles.Prime();
    }
    internal void CancelWindowDecode(){if(tiles!=null)tiles.CancelPrime();}
    static bool PoolFailure(Exception e){
        // Await each decode directly. Preserve explicit cancellation
        // and let a lost device go through the ordinary recovery path.
        return e is InvalidOperationException || e is InvalidDataException ||
               e is IOException || e is OverflowException || e is OutOfMemoryException;
    }
    void TryTiles(List<string> files,Func<bool> cancelled){
        if(Software || requestBc7 || disableTiles ||
           (efficient && (!nativeTiles || disableEfficientTiles70 || disableUniform)))return;
        try{LoadTileBank(files,cancelled);}
        catch(UniformMismatchException){
            if(!DeviceHealthy)throw;
            // Rebuild once without aliases. The original pool was sized for
            // sharing and cannot safely take extra unique pages in-place.
            if(efficient){DisableBank70();return;}
            disableUniform=true;
            Method<Reset>(context,111)(context);
            LoadTileBank(files,cancelled);
        }
    }
    void LoadTileBank(List<string> files,Func<bool> cancelled){
        var bank=new TileScene(this,files);
        try{
            if(bank.Initialize(cancelled)){
                bank.LoadFirst(bank.Upload,cancelled);
                if(!DeviceHealthy)throw new InvalidOperationException("Device lost during upload.");
                tiles=bank;bank=null;
            }
            else DisableBank70();
        }catch(Exception e){
            if(e is UniformMismatchException || !PoolFailure(e) || !DeviceHealthy)throw;
            DisableBank70();
        }finally{
            if(bank!=null){
                // The new views have not been bound yet. A failed or cancelled
                // initial load must leave an empty table for ordinary textures.
                foreach(var pair in textures)Marshal.Release(pair.Value);
                textures.Clear();croppedCells.Clear();
                bank.Dispose();
            }
        }
    }
    void DisableBank70(){
        if(efficient)disableEfficientTiles70=true;
        else disableTiles=true;
    }
    internal void DropPool(){
        if(!Parked || tiles==null)return;
        try{tiles.Park();}
        catch(InvalidOperationException){
            // Pause may be entered from a Windows notification. Defer the
            // ordinary-device fallback to the next wake, outside WndProc.
            DisableBank70();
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
            if(!efficient && e is UniformMismatchException)disableUniform=true;
            else DisableBank70();
            ReleaseScene();
            if(!DeviceHealthy)throw;
            return false;
        }
    }
}
