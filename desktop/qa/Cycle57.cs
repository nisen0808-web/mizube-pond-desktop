using System;

// The analytic sweep samples the actual pose and scheduling functions.
// A second, deliberately sparser sweep renders the full action spans.
// Neither sweep is a measurement of delivered hardware refresh.
public sealed unsafe partial class Renderer {
    static bool Changed57(byte[] a,byte[] b,int x0,int y0,int x1,int y1){
        for(int y=y0;y<y1;y++){
            for(int x=x0;x<x1;x++){
                int k=4*(480*y+x);
                if(a[k]!=b[k] || a[k+1]!=b[k+1] || a[k+2]!=b[k+2])return true;
            }
        }
        return false;
    }
    static void RenderCycle57(){
        int[,] spans={
            {0,16},{75,91},{150,156},{225,231},
            {65,78},{209,221},{382,403},
            {46,55},{98,103},{118,124},{144,150}
        };
        bool force=ForceSoftware,old=EfficientGraphics,fit=Panorama;
        int frames=0,pairs=0,mirrors57=0;
        try{
            ForceSoftware=true;EfficientGraphics=false;Panorama=false;
            using(var r=new Renderer(IntPtr.Zero,480,135,false,null,false)){
                if(!r.Software)throw new Exception("RC57 expected WARP");
                byte[] a=null,b=null;
                for(int j=0;j<spans.GetLength(0);j++){
                    int first=spans[j,0]*2,last=spans[j,1]*2;
                    for(int i=first;i<=last;i++){
                        double t=i*.5;
                        r.Draw(t,t,false);b=r.Capture(b);frames++;
                        if(i>first){
                            bool changed=j<4?Changed57(a,b,0,33,480,55):
                                j<7?Changed57(a,b,71,78,120,113):Changed57(a,b,132,111,202,135);
                            if(!changed)throw new Exception("RC57 frozen motion region t="+t);
                            if(j<4){
                                if(!Changed57(a,b,0,65,480,89))
                                    throw new Exception("RC57 frozen water region t="+t);
                                mirrors57++;
                            }
                            pairs++;
                        }
                        byte[] tmp=a;a=b;b=tmp;
                    }
                }
            }
        }finally{ForceSoftware=force;EfficientGraphics=old;Panorama=fit;}
        Console.WriteLine("PASS RC57 WARP 480x135 full action spans at 0.5s intervals: frames={0} regionPairs={1} trainWaterPairs={2}",frames,pairs,mirrors57);
    }
    internal static void TestCycle57(){
        int rail=0,fast=0,rest=0,dog=0,wet=0;
        int[] routes=new int[4];
        Pass prior=At(-1.0/120);
        Pup last=SchnauzerAt(-1.0/120);
        SwimPose prev=SwimAt(300-1.0/120);
        double oldYaw=ShoreEval(150-1.0/120,ShoreCount-1,3);
        for(int frame=0;frame<1800*120;frame++){
            double t=frame/120.0,phase57=t%150;
            Pass tr=At(t);
            Pup p=SchnauzerAt(t);
            SwimPose swim57=SwimAt(t%300);
            int segment=0;
            while(segment+1<ShoreCount && ShorePath[segment+1,0]<phase57)segment++;
            double yaw=ShoreEval(phase57,segment,3);
            double line=ShoreEval(phase57,segment,5);
            if(!(Math.Abs(Math.IEEERemainder(yaw-oldYaw,AquaTau))<.012 &&
                 Math.Abs(swim57.x-prev.x)<2 && Math.Abs(swim57.y-prev.y)<2 &&
                 Math.Abs(p.tilt-last.tilt)<.21 && Math.Abs(p.raise-last.raise)<8))
                throw new Exception("RC57 discontinuous pose at "+t);
            oldYaw=yaw;last=p;prev=swim57;
            if(tr.active){
                rail++;routes[tr.index]++;
                if(prior.active){
                    double step=(15360+tr.span)/(120*tr.duration)*(tr.index%2==0?1:-1);
                    if(Math.Abs(tr.left-prior.left-step)>1e-6)
                        throw new Exception("RC57 train displacement at "+t);
                }
            }
            prior=tr;
            bool alertDog=p.perched || p.look>0 || p.jaw>0 || p.shake>0 || p.transfer>0;
            bool shore=(line>-18 && line<20) || (phase57>=47 && phase57<=55) ||
                       (phase57>=119 && phase57<=123);
            if(alertDog)dog++;
            if(shore)wet++;
            int rate=QuietCap31(t,120,true,119.88);
            if((tr.active || tr.alert>0 || alertDog || shore) &&
               (rate!=120 || QuietCap31(t,120,false,120)!=120))
                throw new Exception("RC57 unprotected action t="+t);
            if(rate==120)fast++;
            else if(rate==48)rest++;
            else if(rate!=60)throw new Exception("RC57 tier");
            if(QuietCap31(t,30,true,120)!=30 || QuietCap31(t,60,false,120)!=60 ||
               QuietCap31(t,90,true,120)>90 || rate!=QuietCap31(t-1800,120,true,119.88))
                throw new Exception("RC57 lower limit or loop mismatch t="+t);
        }
        if(rail!=44*6*120 || fast<=rail || rest<180*120 || dog==0 || wet==0)
            throw new Exception("RC57 missing action or deep idle coverage");
        for(int i=0;i<4;i++)if(routes[i]!=6*120*(i<2?16:6))
            throw new Exception("RC57 missing train pass");
        Console.WriteLine("PASS RC57 simulated 1800s/120Hz policy and pose sweep: rail={0} dog={1} shore={2} high={3} deepQuiet={4}",rail,dog,wet,fast,rest);
        RenderCycle57();
    }
}
