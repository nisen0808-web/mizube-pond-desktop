using System;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    // At 1:1 Ground uses SV_Position and Load, so splitting its quad cannot
    // change UVs. The opaque RGB plate first becomes visible at row 576.
    // The red mask of matte.png starts at x=941 and y=1017. Leave a guard
    // on both edges and test these bounds against the embedded artwork.
    const int Bank64=576,WaterX64=928,WaterY64=1008;
    const int WaterW64=7680-WaterX64,WaterH64=2160-WaterY64;
    IP plate64,water64;
    CopyRegion32 copy64;
    bool failed64;
    int idle64;
    WaterClock64 clock64;
#if PROBE49
    bool forceLayers64;
    int banks64,hits64;
#endif
    enum Water64 { Live, Save, Reuse }
    struct WaterClock64 {
        double last,lastSky,saved;
        int consecutive;
        bool seen,valid;
        internal Water64 Next(double time,double sky,bool protect){
            double dt=time-last;
            bool fast=seen && dt>0 && dt<=1.0/90 && Math.Abs(sky-lastSky-dt)<1e-6;
            seen=true;last=time;lastSky=sky;
            if(!fast || protect){
                valid=false;consecutive=0;
                return Water64.Live;
            }
            // Wait for sustained high refresh before spending any VRAM.
            if(consecutive<3){consecutive++;return Water64.Live;}
            // Leave headroom for the next present. This avoids alternating
            // two and three frames on a slightly jittery 120 Hz clock.
            if(valid && time-saved<1.0/75)return Water64.Reuse;
            valid=true;saved=time;
            return Water64.Save;
        }
    }
    static bool Protect64(double t){
        Pass tr=At(t);
        return tr.active || tr.alert>0 || tr.lower>0 || ShoreDistance56(t)<=.25;
    }
    void FreeLayers64(){
        Drop(ref water64);Drop(ref plate64);
        clock64=new WaterClock64();failed64=false;idle64=0;
    }
    void Region64(IP dst,int x,int y,IP src,int left,int top,int w,int h){
        int* box=stackalloc int[6];
        box[0]=left;box[1]=top;box[2]=0;box[3]=left+w;box[4]=top+h;box[5]=1;
        copy64(context,dst,0,(uint)x,(uint)y,0,src,0,(IP)box);
    }
    bool DrawLayers64(double t,double sky,bool vsync){
        bool live=swap!=Nil && vsync;
#if PROBE49
        live|=forceLayers64;
#endif
        if(!live || !efficient || Software || width!=7680 || height!=2160 ||
           skyView==Nil || scaleX!=1 || scaleY!=1 || RequestedBc7 || Pressure36){
            if(plate64!=Nil)FreeLayers64();
            return false;
        }
        if(plate64==Nil){
            Method<GetResource32>(textures["plate"],7)(textures["plate"],out plate64);
            copy64=Method<CopyRegion32>(context,46);
        }
        // Clouds retain 15 Hz endpoints with per-frame interpolation.
        // The distant bank and dry left margin need no pixel shader.
        Sprite("plate",0,0,15360,2*Bank64);
        Region64(screen,0,Bank64,plate64,0,Bank64,width,WaterY64-Bank64);
        Region64(screen,0,WaterY64,plate64,0,WaterY64,WaterX64,WaterH64);
#if PROBE49
        banks64++;
#endif
        Water64 mode=failed64?Water64.Live:clock64.Next(t,sky,Protect64(t));
        if(mode!=Water64.Live)idle64=0;
        else if(water64!=Nil && ++idle64>=60)Drop(ref water64);
        if(mode==Water64.Reuse && water64!=Nil){
            Region64(screen,WaterX64,WaterY64,water64,0,0,WaterW64,WaterH64);
#if PROBE49
            hits64++;
#endif
            return true;
        }
        Sprite("plate",2*WaterX64,2*WaterY64,2*WaterW64,2*WaterH64);
        if(mode!=Water64.Save)return true;
        // Save just the uncomposited lake, never the previous swap buffer.
        // Trains, mirrored sprites, animals and vegetation are drawn later.
        if(water64==Nil){
            Tex desc=new Tex{w=WaterW64,h=WaterH64,levels=1,array=1,fmt=87,samples=1};
            int hr=Method<Create>(device,5)(device,&desc,null,out water64);
            if(hr<0){
                failed64=true;Drop(ref water64);
                if(!DeviceHealthy)Check(hr,"Water buffer");
                return true;
            }
        }
        Region64(water64,0,0,screen,WaterX64,WaterY64,WaterW64,WaterH64);
        return true;
    }
}
