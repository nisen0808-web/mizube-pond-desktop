using System;
using IP=System.IntPtr;
public sealed unsafe partial class Renderer {
    const double Tau=Math.PI*2;
    public static bool Panorama;
    float phase,scaleX,scaleY,lod,wind,wingSide;
    int viewWidth39=-1,viewHeight39=-1;
    bool pano39;
#if PROBE41
    internal int ViewChanges39;
#endif
    int layer;
    static double Smooth(double t){
        t=Math.Min(1,Math.Max(0,t));return t*t*(3-2*t);
    }
    // Signed width is a horizontal mirror about a fixed joint. All sprites use premultiplied RGBA.
    void Sprite(string id,double x,double y,double width,double height,double alpha=1,double angle=0,double pivotX=0,double pivotY=0,double u=0,double v=0,double uw=1,double vh=1){
        if(alpha<.0001||width==0||height==0)return;
        SelectPixel(PixelFor(layer));
        // Layer 23 draws its swallows entirely in the shader. Leave the
        // current view and the binding cache in sync for the next sprite.
        if(layer!=23){
            IP view=textures[id];
            if(view!=last){bind(context,0,1,&view);last=view;}
        }
        float* p=stackalloc float[36];
        p[0]=(float)x;p[1]=(float)y;p[2]=(float)width;p[3]=(float)height;
        p[4]=(float)pivotX;p[5]=(float)pivotY;if(angle==0){p[6]=1;p[7]=(float)angle;}else{p[6]=(float)Math.Cos(angle);p[7]=(float)Math.Sin(angle);}
        p[8]=(float)u;p[9]=(float)v;p[10]=(float)uw;p[11]=(float)vh;
        p[12]=layer==12?wingSide:phase;p[13]=(float)alpha;p[14]=layer;p[15]=Panorama?1f:0f;
        p[16]=layer==4?1:scaleX;p[17]=layer==4?1:scaleY;p[18]=lod;p[19]=layer>=6?dogValue:wind;
        p[20]=headTurn;p[21]=earDrag;
        for(int j=0;j<14;++j)p[22+j]=skeleton[j];
        // The background and leaves do not use the character pose.
        if(layer==1 || layer==5){
            p[20]=skyLeft;p[21]=skyView==Nil?0:1/skySpan;p[22]=skyLod;p[23]=skyMix;
        }
        if(layer==4){
            p[20]=Math.Max(0f,.5f*scaleX-2f/this.width);
            p[21]=Math.Max(0f,.5f*scaleY-2f/this.height);
        }
        // Leaves and curtains use jointA for the second cell and mix.
        if(layer==5 || layer==21){
            p[24]=groveU;p[25]=groveV;p[26]=groveMix;
        }
        update(context,constant,0,Nil,p,0,0);issue(context,4,0);
    }
    // Premultiplied sample interpolation, including the last column of each row.
    void Atlas25(string id,double x,double y,double width,double height,double angle,
                 double px,double py,double index,int cols,int rows,double alpha=1) {
        int n=Math.Max(0,Math.Min(cols*rows-1,(int)index));
        int priorLayer=layer;float priorValue=dogValue;
        FitAtlas(id,ref width,ref height,ref px,ref py);
        layer=20;dogValue=(float)(index-n);
        Sprite(id,x,y,width,height,alpha,angle,px,py,(n%cols)/(double)cols,
               (n/cols)/(double)rows,1.0/cols,1.0/rows);
        layer=priorLayer;dogValue=priorValue;
    }
    static readonly double[] lengths={5468,5422,9152,9152};
    static readonly string[] trains={"train0","train1","train2","train3"};
    static readonly string[] mirrors={"mirror0","mirror1","mirror2","mirror3"};
    public struct Pass {
        public int index;
        public double seconds,duration,left,top,span,lower,alert;
        public bool active;
    }
    public static Pass At(double time){
        time=(time%300+300)%300;
        // The warning can begin before the next leftbound express enters.
        int i=(int)((time+5)/75)%4;
        double s=time-i*75;if(s>294)s-=300;
        double span=lengths[i], duration=i<2?16:6;
        bool right=(i%2==0);
        double speed=(15360+span)/duration;
        double x=right?-span+s*speed:15360-s*speed;
        double arrival=(right?11460:15360-11460)/speed;
        double tail=arrival+span/speed;
        return new Pass {index=i,seconds=s,span=span,duration=duration,left=x,top=1110+.00125*(x-6821),
            active=s>=0&&s<duration,
            lower=Smooth((s-arrival+3.8)/2.75)*(1-Smooth((s-tail-.85)/2.85)),
            alert=Smooth((s-arrival+4.7)/.26)*(1-Smooth((s-tail-3.75)/.26))};
    }
    void Railway(double seconds){
        Pass tr=At(seconds);int i=tr.index;
        if(tr.active){
            layer=2;
            Sprite(trains[i],tr.left,tr.top,tr.span,594);
            layer=3;
            if(i<2)Sprite(mirrors[i],tr.left+16,3308-tr.top,tr.span,542,.74);
            else Sprite(mirrors[i],tr.left-36,3291-tr.top,9224,600,.96);
            layer=0;
        }
        Sprite("railboom",11461,1641,684,49,1,-1.36*(1-tr.lower),9.0/684,30.0/49);
        Sprite("railpivot",11437,1621,45,49);
        double a=tr.alert*Smooth(.5+.94*Math.Cos(Tau*tr.seconds/1.12)), b=tr.alert-a;
        Sprite("raillamp0",11420,1278,59,57,1-a);Sprite("raillamp1",11263,1280,59,57,1-b);
        Sprite("raillamp2",11416,1377,59,57,1-a);Sprite("raillamp3",11264,1385,59,57,1-b);
        Sprite("railwater0",11260,2482,49,155,1-b);Sprite("railwater1",11419,2482,51,155,1-a);
    }
    public const double SkyPeriod=1800;
    public void Draw(double seconds,bool vsync){
        Draw(seconds,seconds,vsync);
    }
    public void Draw(double seconds,double skySeconds,bool vsync){
        if(swap==Nil){Draw38(seconds,skySeconds,vsync);return;}
        watch38.Begin();
        try{Draw38(seconds,skySeconds,vsync);}
        finally{watch38.End();}
    }
    void Draw38(double seconds,double skySeconds,bool vsync){
        if(Parked)throw new InvalidOperationException("Scene resources have been released.");
        if(nativeOrdinary32 && (width!=7680 || height!=2160))EnsureScale32(width,height);
        double t=Math.Round((seconds%300+300)%300,9)%300;
        bool viewPano39=Panorama;
        if(viewWidth39!=width || viewHeight39!=height || pano39!=viewPano39){
            if(plate64!=Nil)FreeLayers64();
            double k=viewPano39?Math.Min(width/15360.0,height/4320.0):Math.Max(width/15360.0,height/4320.0);
            scaleX=(float)(k*15360/width);scaleY=(float)(k*4320/height);
            // At twice the native scene size the dog's 1:1 face texture should
            // be sampled at its original detail, not from the half-size mipmap.
            double level=Math.Log(.5/k,2);
            lod=(float)(level<0 ? Math.Max(-1,level) : Math.Max(0,level-.16));
            viewWidth39=width;viewHeight39=height;pano39=viewPano39;
#if PROBE41
            ViewChanges39++;
#endif
        }
        phase=(float)(Tau*(t/30.0%1.0));
        wind=(float)(((skySeconds%SkyPeriod+SkyPeriod)%SkyPeriod)/SkyPeriod);
        // Both the cache and the background fully replace their pixels.
        // No destination read is needed until the first translucent sprite.
        setBlend(context,Nil,null,0xffffffffu);
        UpdateSky(skySeconds);
        if(scaleX<.99999||scaleY<.99999){layer=4;Sprite("plate",0,0,15360,4320);}
        layer=1;
        if(!DrawLayers64(t,skySeconds,vsync))Sprite("plate",0,0,15360,4320);
        setBlend(context,blend,null,0xffffffffu);
        layer=0;
        Field(t);
        Grove(t);
        Railway(t);
        Aquatic(t);
        double meadow=Math.Round((seconds%MeadowPeriod+MeadowPeriod)%MeadowPeriod,9)%MeadowPeriod;
        Pup pup=SchnauzerAt(meadow);
        Butterflies(t,pup,false);
        Schnauzer(pup);
        Butterflies(t,pup,true);
        if(swap!=Nil)Check(present(swap,vsync?1:0,0),"Present");
    }
}
// Mizube RC41
