using System;
using System.IO;
using System.Reflection;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    public static volatile bool EfficientGraphics;
    readonly bool efficient=EfficientGraphics;
    IP ground,cached,skyProgram,pup,swim,shore,boundPixel;
    IP skyView,skyTarget;
    int skyTick=-1;
    const int SkyHz=15;
    int skyWidth,skyHeight,skyScreenWidth,skyScreenHeight;
    bool skyPanorama;
    float skyLeft,skySpan,skyLod;
    BindProgram setProgram;
    SetTargets setTargets;
    Viewport setViewport;
    Use makeMips;
    void LoadShaders(){
        var a=Assembly.GetExecutingAssembly();
        using(var stream=a.GetManifestResourceStream("Scene.shaders"))
        using(var reader=new BinaryReader(stream)){
            while(stream.Position<stream.Length){
                string name=reader.ReadString();
                int length=reader.ReadInt32();
                if(length<=0 || length>stream.Length-stream.Position)throw new InvalidDataException(name);
                var data=reader.ReadBytes(length);
                IP obj;
                fixed(byte* p=data)
                    Check(Method<MakeShader>(device,name=="Vertex"?12:15)(device,(IP)p,(IP)data.Length,Nil,out obj),name);
                switch(name){
                    case "Vertex":vs=obj;break;
                    case "SpritePixel":ps=obj;break;
                    case "BackgroundPixel":ground=obj;break;
                    case "CachedPixel":cached=obj;break;
                    case "SkyPixel":skyProgram=obj;break;
                    case "PupPixel":pup=obj;break;
                    case "SwimPixel":swim=obj;break;
                    case "ShorePixel":shore=obj;break;
                    default:Drop(ref obj);throw new InvalidDataException(name);
                }
            }
        }
        if(vs==Nil||ps==Nil||ground==Nil||cached==Nil||skyProgram==Nil||pup==Nil||swim==Nil||shore==Nil)
            throw new InvalidDataException("Incomplete embedded shaders");
        setProgram=Method<BindProgram>(context,9);
        setTargets=Method<SetTargets>(context,33);
        setViewport=Method<Viewport>(context,44);
        makeMips=Method<Use>(context,54);
    }
    void SelectPixel(IP program){
        if(program==boundPixel)return;
        setProgram(context,program,Nil,0);
        boundPixel=program;
    }
    IP PixelFor(int n){
        if(n==1)return skyView!=Nil?cached:ground;
        if(n==24)return shore;
        if(n>=16 && n<=19)return swim;
        if((n>=6 && n<=11)||n>=25)return pup;
        return ps;
    }
    // Cache the visible horizontal interval plus a guard band for water.
    // In painting pixels ripple.x is bounded by 46, so the reflected offset
    // is at most .66*46+4. Leave room for the low-resolution mip footprint.
    void ConfigureSky(){
        if(width==skyScreenWidth && height==skyScreenHeight && skyPanorama==Panorama)return;
        skyScreenWidth=width;skyScreenHeight=height;skyPanorama=Panorama;
        double zoom=Panorama?Math.Min(width/7680.0,height/2160.0):Math.Max(width/7680.0,height/2160.0);
        double density=Math.Min(1,zoom);
        int full=(int)Math.Ceiling(7680*density);
        int margin=Math.Max(8,(int)Math.Ceiling(64*density));
        int w=Math.Min(full,(int)Math.Ceiling(width*density/zoom-1e-8)+2*margin);
        int h=(int)Math.Ceiling(576*density);
        skySpan=w==full?7680:(float)(w/density);
        skyLeft=(7680-skySpan)*.5f;
        skyLod=Math.Max(0,lod);
        skyTick=-1;
        if(w==skyWidth && h==skyHeight && skyView!=Nil)return;
        IP unbound=Nil;bind(context,8,1,&unbound);
        Drop(ref skyView);Drop(ref skyTarget);
        skyWidth=w;skyHeight=h;
        Tex desc=new Tex{w=w,h=h,levels=0,array=1,fmt=87,samples=1,bind=40,misc=1};
        IP tex=Nil;
        try{
            Check(Method<Create>(device,5)(device,&desc,null,out tex),"Sky buffer");
            Check(Method<NewView>(device,9)(device,tex,Nil,out skyTarget),"Sky target");
            Check(Method<NewView>(device,7)(device,tex,Nil,out skyView),"Sky view");
        }catch(InvalidOperationException){
            Drop(ref skyTarget);Drop(ref skyView);
            if(!DeviceHealthy)throw;
        }finally{Drop(ref tex);}
    }
    void Target(IP target,int w,int h){
        setTargets(context,1,&target,Nil);
        float* vp=stackalloc float[6];vp[0]=vp[1]=vp[4]=0;vp[2]=w;vp[3]=h;vp[5]=1;
        setViewport(context,1,vp);
    }
    // Cache the world-space sky, not the moving water. Key on scene time,
    // including seeks and wraps, rather than on number of rendered frames.
    void UpdateSky(double seconds){
        if(!efficient || Software)return;
        ConfigureSky();
        if(skyView==Nil)return;
        double local=(seconds%SkyPeriod+SkyPeriod)%SkyPeriod;
        int tick=(int)Math.Floor(local*SkyHz+1e-7)%(int)(SkyPeriod*SkyHz);
        if(tick==skyTick)return;
        IP v=Nil;bind(context,8,1,&v);
        Target(skyTarget,skyWidth,skyHeight);
        SelectPixel(skyProgram);
        float* p=stackalloc float[36];
        for(int i=0;i<36;i++)p[i]=0;
        p[2]=15360;p[3]=4320;
        p[6]=p[10]=p[11]=p[16]=p[17]=1;
        p[18]=skyLod;p[19]=(float)(tick/(SkyPeriod*SkyHz));
        p[20]=skyLeft;p[21]=skySpan;
        update(context,constant,0,Nil,p,0,0);issue(context,4,0);
        Target(rt,width,height);
        makeMips(context,skyView);
        v=skyView;bind(context,8,1,&v);
        skyTick=tick;
    }
    void ReleasePasses(){
        Drop(ref skyView);Drop(ref skyTarget);Drop(ref ground);Drop(ref cached);
        Drop(ref skyProgram);Drop(ref pup);Drop(ref swim);Drop(ref shore);
    }
}
