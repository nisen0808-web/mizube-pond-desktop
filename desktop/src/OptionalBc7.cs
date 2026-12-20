using System;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using IP=System.IntPtr;

// Opt-in lossy mode. PNGs are never rewritten or cached on disk. Protect the
// main painting, masks, textural sky, train details and articulated animals.
public sealed unsafe partial class Renderer {
    public static volatile bool UseBc7;
    readonly bool requestBc7=UseBc7;
    public int Bc7Textures {get;private set;}
    public long Bc7BytesSaved {get;private set;}
    const int Bc7Format=98; // DXGI_FORMAT_BC7_UNORM, linear RGBA
    delegate int FeatureLevel(IP dev);
    delegate int CheckFormat(IP dev,int format,out uint flags);
    bool? supportsBc7;
    bool SupportsBc7() {
        if(!supportsBc7.HasValue){
            uint flags;
            const uint required=0x20|0x200|0x1000; // Texture2D, sample, mip
            supportsBc7=!Software && Method<FeatureLevel>(device,37)(device)>=0xb000 &&
                Method<CheckFormat>(device,29)(device,Bc7Format,out flags)>=0 &&
                (flags&required)==required;
        }
        return supportsBc7.Value;
    }
    static bool Eligible(string name,int w,int h) {
        if(((w|h)&3)!=0 || w<4 || h<4 || w>8192 || h>8192)return false;
        switch(name){
            case "branch250": case "branch251": case "house25down":
            case "house25east": case "desk27type": case "perch25":return true;
            default:return false;
        }
    }
    IP UploadOptional(string id,BitmapData image){
        if(!requestBc7 || !Eligible(id,image.Width,image.Height) || !SupportsBc7())
            return Upload(image);
        IP view=TryBc7(image);
        return view==Nil?Upload(image):view;
    }

    // Windows PArgb is little-endian BGRA. Fit one premultiplied RGBA line
    // per block with two farthest-point sweeps, giving opacity extra weight.
    static uint Far(uint* pixels,uint origin,int alphaWeight){
        int r=(int)(origin>>16)&255,g=(int)(origin>>8)&255,b=(int)origin&255,a=(int)(origin>>24);
        int max=0;uint far=origin;
        for(int i=0;i<16;i++){
            uint v=pixels[i];
            int dr=((int)(v>>16)&255)-r,dg=((int)(v>>8)&255)-g,db=((int)v&255)-b,da=(int)(v>>24)-a;
            int d=dr*dr+dg*dg+db*db+alphaWeight*da*da;
            if(d>max){max=d;far=v;}
        }
        return far;
    }
    // Mode 6 stores 7 bits per channel plus one shared low bit per endpoint.
    // Keep alpha exact. RGB then differs by at most one at each endpoint,
    // never exceeds alpha, and preserves transparent black exactly.
    static ulong EndpointBits(uint a,uint b){
        return 0x40UL |
            ((ulong)((a>>17)&127)<<7)  | ((ulong)((b>>17)&127)<<14) |
            ((ulong)((a>>9)&127)<<21)  | ((ulong)((b>>9)&127)<<28) |
            ((ulong)((a>>1)&127)<<35)  | ((ulong)((b>>1)&127)<<42) |
            ((ulong)(a>>25)<<49) | ((ulong)(b>>25)<<56) |
            ((ulong)(a>>24)<<63);
    }
    static readonly int[] Weight4={0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64};
    static readonly int[] Weight3={0,9,18,27,37,46,55,64};
    static readonly int[] Weight2={0,21,43,64};
    static int Lerp64(int a,int d,int f){return a+((d*f+32)>>6);}
    // Squared error after compositing on a neutral backdrop plus an alpha
    // penalty for other backdrop colours. Avoid high-contrast impulses.
    static int Cost(uint v,int r,int g,int b,int a){
        int da=(int)(v>>24)-a;
        int dr=2*(((int)(v>>16)&255)-r)-da;
        int dg=2*(((int)(v>>8)&255)-g)-da;
        int db=2*(((int)v&255)-b)-da;
        return dr*dr+dg*dg+db*db+2*da*da;
    }
    static void EncodeBlock(uint* p,ulong* output){
        uint a=Far(p,p[0],2),b=Far(p,a,2);
        int r=(int)(a>>16)&255,g=(int)(a>>8)&255,blue=(int)a&255,alpha=(int)(a>>24);
        int dr=((int)(b>>16)&255)-r,dg=((int)(b>>8)&255)-g;
        int db=((int)b&255)-blue,da=(int)(b>>24)-alpha;
        float factor=15f/(dr*dr+dg*dg+db*db+2*da*da);
        ulong indices=0;int error=0,peak=0;
        for(int i=15;i>=0;i--){
            uint v=p[i];
            int dot=(((int)(v>>16)&255)-r)*dr+(((int)(v>>8)&255)-g)*dg+
                (((int)v&255)-blue)*db+2*((int)(v>>24)-alpha)*da;
            int k=Math.Max(0,Math.Min(15,(int)(dot*factor+.5f)));
            indices=(indices<<4)|(uint)k;
            int f=Weight4[k];
            int e=Cost(v,Lerp64(r,dr,f),Lerp64(g,dg,f),Lerp64(blue,db,f),Lerp64(alpha,da,f));
            error+=e;peak=Math.Max(peak,e);
        }
        // Texel zero is the anchor: only its lower three bits are stored.
        if((indices&8)!=0){uint temp=a;a=b;b=temp;indices=~indices;}
        output[0]=EndpointBits(a,b);
        output[1]=(indices&~15UL)|((indices&7)<<1)|((b>>24)&1);
        if(peak>4096){
            // At cut-out edges, RGB and alpha often vary independently.
            // Try the two independent-index layouts of BC7 mode 4.
            uint c=Far(p,p[0],0),d=Far(p,c,0);
            int lo=255,hi=0;
            for(int i=0;i<16;i++){
                int value=(int)(p[i]>>24);lo=Math.Min(lo,value);hi=Math.Max(hi,value);
            }
            int best=error+peak*3;
            TrySeparate(p,output,c,d,lo,hi,true,ref best);
            TrySeparate(p,output,c,d,lo,hi,false,ref best);
        }
    }
    static int Expand5(int v){
        int n=(v*31+127)/255;return (n<<3)|(n>>2);
    }
    static int Expand6(int v){
        int n=(v*63+127)/255;return (n<<2)|(n>>4);
    }
    static void SwapPair(ref int x,ref int y){int tmp=x;x=y;y=tmp;}
    static void TrySeparate(uint* p,ulong* output,uint c,uint d,int lo,int hi,bool rgb3,ref int best){
        int r=Expand5((int)(c>>16)&255),g=Expand5((int)(c>>8)&255),b=Expand5((int)c&255);
        int R=Expand5((int)(d>>16)&255),G=Expand5((int)(d>>8)&255),B=Expand5((int)d&255);
        lo=Expand6(lo);hi=Expand6(hi);
        int dr=R-r,dg=G-g,db=B-b,da=hi-lo;
        int colorBits=rgb3?3:2,alphaBits=5-colorBits;
        int kc=(1<<colorBits)-1,ka=(1<<alphaBits)-1;
        float fc=kc/(float)Math.Max(1,dr*dr+dg*dg+db*db),fa=ka/(float)Math.Max(1,da);
        var cw=rgb3?Weight3:Weight2;var aw=rgb3?Weight2:Weight3;
        int error=0,peak=0;
        ulong color=0,alpha=0;
        for(int i=15;i>=0;i--){
            uint v=p[i];
            int dot=(((int)(v>>16)&255)-r)*dr+(((int)(v>>8)&255)-g)*dg+(((int)v&255)-b)*db;
            int ic=Math.Max(0,Math.Min(kc,(int)(dot*fc+.5f)));
            int ia=Math.Max(0,Math.Min(ka,(int)(((int)(v>>24)-lo)*fa+.5f)));
            int f=cw[ic],a=Lerp64(lo,da,aw[ia]);
            int rr=Lerp64(r,dr,f),gg=Lerp64(g,dg,f),bb=Lerp64(b,db,f);
            // The blend state expects premultiplied colour. If the independent
            // indices break RGB <= alpha, refit this texel using only legal pairs.
            if((v>>24)==0 && (a|rr|gg|bb)!=0)return;
            int e;
            if(rr>a || gg>a || bb>a){
                e=int.MaxValue;
                for(int ci=0;ci<=kc;ci++){
                    int cr=Lerp64(r,dr,cw[ci]),cg=Lerp64(g,dg,cw[ci]),cb=Lerp64(b,db,cw[ci]);
                    int needed=Math.Max(cr,Math.Max(cg,cb));
                    for(int ai=0;ai<=ka;ai++){
                        int ca=Lerp64(lo,da,aw[ai]);
                        if(ca<needed)continue;
                        int cost=Cost(v,cr,cg,cb,ca);
                        if(cost<e){e=cost;ic=ci;ia=ai;}
                    }
                }
                if(e==int.MaxValue)return;
            }else e=Cost(v,rr,gg,bb,a);
            error+=e;peak=Math.Max(peak,e);
            if(error+peak*3>=best)return;
            color=(color<<colorBits)|(uint)ic;
            alpha=(alpha<<alphaBits)|(uint)ia;
        }
        best=error+peak*3;
        if((color&(ulong)(1<<(colorBits-1)))!=0){
            SwapPair(ref r,ref R);SwapPair(ref g,ref G);SwapPair(ref b,ref B);
            color=~color;
        }
        if((alpha&(ulong)(1<<(alphaBits-1)))!=0){SwapPair(ref lo,ref hi);alpha=~alpha;}
        ulong two=rgb3?alpha:color,three=rgb3?color:alpha;
        two=(two&1)|((two&0xfffffffcUL)>>1);
        three=(three&3)|((three&0xfffffffffff8UL)>>1);
        output[0]=0x10UL|(rgb3?128UL:0UL)|
            ((ulong)(r>>3)<<8)|((ulong)(R>>3)<<13)|
            ((ulong)(g>>3)<<18)|((ulong)(G>>3)<<23)|
            ((ulong)(b>>3)<<28)|((ulong)(B>>3)<<33)|
            ((ulong)(lo>>2)<<38)|((ulong)(hi>>2)<<44)|(two<<50);
        output[1]=(two>>14)|(three<<17);
    }
    static void EncodeRow(uint* data,int stride,int w,int h,int y,ulong* dst){
        uint* p=stackalloc uint[16];
        for(int x=0;x<w;x+=4,dst+=2){
            uint v=data[y*stride+x],diff=0;
            for(int j=0;j<4;j++){
                uint* line=data+Math.Min(h-1,y+j)*stride+x;
                for(int i=0;i<4;i++){
                    uint s=line[Math.Min(i,w-1-x)];
                    p[j*4+i]=s;diff|=v^s;
                }
            }
            if(diff==0){
                dst[0]=EndpointBits(v,v);dst[1]=(v>>24)&1;
            }else EncodeBlock(p,dst);
        }
    }
    static readonly ParallelOptions Bc7Options=new ParallelOptions{
        MaxDegreeOfParallelism=Math.Max(1,Math.Min(6,Environment.ProcessorCount/2))
    };
    static void EncodeLevel(uint* src,int stride,int w,int h,byte* dst,int rowPitch){
        if(h<128){
            for(int y=0;y<h;y+=4)EncodeRow(src,stride,w,h,y,(ulong*)(dst+(y/4)*rowPitch));
        }else Parallel.For(0,(h+3)/4,Bc7Options,delegate(int row){
            EncodeRow(src,stride,w,h,row*4,(ulong*)(dst+row*rowPitch));
        });
    }
    static uint Mix(uint a,uint b,uint t){
        const uint mask=0x00ff00ff;
        uint lo=(((a&mask)*(256-t)+(b&mask)*t+0x00800080)>>8)&mask;
        uint hi=((((a>>8)&mask)*(256-t)+((b>>8)&mask)*t+0x00800080)&0xff00ff00);
        return lo|hi;
    }
    // Downsample uncompressed premultiplied pixels, never a lossy parent
    // block. For odd dimensions the filter centres track the full extent.
    static void NextMip(uint* data,int stride,int w,int h,uint* target){
        int nw=Math.Max(1,w/2),nh=Math.Max(1,h/2);
        for(int y=0;y<nh;y++){
            int fy=(int)((2L*y+1)*h*128/nh)-128;
            uint* a=data+(fy>>8)*stride;
            uint* b=h>1?a+stride:a;
            for(int x=0;x<nw;x++){
                int fx=(w&1)==0?x*512+128:(int)((2L*x+1)*w*128/nw)-128;
                int left=fx>>8,right=w>1?left+1:left;
                *target++=Mix(Mix(a[left],a[right],(uint)fx&255),Mix(b[left],b[right],(uint)fx&255),(uint)fy&255);
            }
        }
    }
    static int Layout68(int w,int h,out int levels,out long before){
        levels=0;before=0;
        int total=0;
        for(;;){
            levels++;before+=4L*w*h;total+=((w+3)/4)*((h+3)/4)*16;
            if(w==1&&h==1)return total;
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
    }
    // The build helper and the original fallback share every encoder operation.
    static byte[] EncodeChain68(BitmapData data){
        int w=data.Width,h=data.Height,levels;
        long before;
        byte[] bytes=new byte[Layout68(w,h,out levels,out before)];
        int capacity=(w/2)*(h/2);
        fixed(byte* blocks=bytes)
        fixed(uint* scratch=new uint[capacity*2]){
            uint* src=(uint*)data.Scan0;
            int stride=data.Stride/4;
            byte* cursor=blocks;
            for(int level=0;level<levels;level++){
                int pitch=((w+3)/4)*16,span=((h+3)/4)*pitch;
                EncodeLevel(src,stride,w,h,cursor,pitch);
                if(level+1==levels)break;
                uint* next=scratch+(level&1)*capacity;
                NextMip(src,stride,w,h,next);
                // NextMip writes the smaller plane tightly, without parent padding.
                w=Math.Max(1,w/2);h=Math.Max(1,h/2);
                src=next;stride=w;cursor+=span;
            }
        }
        return bytes;
    }
    IP TryBc7(BitmapData data){return UploadChain68(data.Width,data.Height,EncodeChain68(data));}
    IP UploadChain68(int width,int height,byte[] bytes){
        int levels;
        long before;
        if(bytes.Length!=Layout68(width,height,out levels,out before))return Nil;
        Sub* slices=stackalloc Sub[levels];
        IP image=Nil,view=Nil;
        try {
            fixed(byte* blocks=bytes){
                int w=width,h=height;
                byte* cursor=blocks;
                for(int level=0;level<levels;level++){
                    int pitch=((w+3)/4)*16,span=((h+3)/4)*pitch;
                    slices[level]=new Sub{data=(IP)cursor,pitch=pitch,slice=span};
                    cursor+=span;w=Math.Max(1,w/2);h=Math.Max(1,h/2);
                }
                Tex desc=new Tex{w=width,h=height,levels=levels,array=1,fmt=Bc7Format,samples=1,usage=1,bind=8};
                if(Method<Create>(device,5)(device,&desc,slices,out image)<0)return Nil;
            }
            if(Method<NewView>(device,7)(device,image,Nil,out view)<0){Drop(ref view);return Nil;}
            Bc7Textures++;Bc7BytesSaved+=before-bytes.Length;
            return view;
        }finally{Drop(ref image);}
    }
}
