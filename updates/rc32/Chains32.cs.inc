    // Short chains are for the ordinary texture path at 7680 x 2160 only.
    // Only include resources with explicit LOD bounds in Scene.hlsl. WARP
    // also has a sprite-based train path with implicit gradients.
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
    void Store32(Decoded d){
        int levels=Levels32(d.id);
        // Never shorten a remapped atlas or bypass an optional compressed asset.
        // The explicit allowlist above is disjoint from the BC7 candidates.
        if(d.plan!=null)levels=0;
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
