using System;
public sealed partial class Renderer {
    float headTurn,earDrag;
    readonly float[] skeleton=new float[14];
    const double FrontLift=240,RearLift=222;
    // Quintic easing has zero velocity and acceleration at both endpoints.
    static double Weight(double t,double a,double b) {
        double u=Math.Max(0,Math.Min(1,(t-a)/(b-a)));
        return u*u*u*(10+u*(6*u-15));
    }
    static double LoadCycle(double t,double a,double b,double c,double d) {
        return Weight(t,a,b)*(1-Weight(t,c,d));
    }
    static double ShakePhase(double u) {
        return Tau*(2.23*u-.104*u*u)+.13*Math.Sin(3.9*u);
    }
    static double ShakeWave(double u) {
        return LoadCycle(u,0,.75,2.17,3.43)*Math.Sin(ShakePhase(u));
    }
    // Offset the feet in a diagonal pair before transferring the weight.
    static double PawPlant(double t,bool front,bool far) {
        double d=far?0:.23;
        return front ? LoadCycle(t,3.58+d,5.72+d,13.32+d,15.84+d)
                     : LoadCycle(t,4.07+d,6.17+d,12.56+d,14.87+d);
    }
    void Leg27(Pup p,bool front,bool far) {
        double s=front?p.fore:p.rear;
        double plant=PawPlant(p.standTime,front,far);
        // Covered by the folded coat at rest. Exposure is geometry, not alpha.
        double open=LoadCycle(p.standTime,front?3.35:3.82,front?4.53:5.24,
                              front?15.11:14.22,front?16.32:15.58);
        if(open<=0)return;
        double wave=front?p.shoulderWave:p.hipWave;
        double lift=front?FrontLift*s:RearLift*s;
        double arc=Math.Sin(Math.PI*plant);
        double footX=front?(far?1057-222*plant:872-204*plant)
                          :(far?350+29*plant:307-103*plant);
        double footY=front?(far?366-9*plant:388):(far?364-23*plant:374);
        footY-=arc*(front?(far?14:18):10);
        double anchorX=(front?(far?781:632):(far?310:221))+
                        (front?(far?1:8):(far?60:54))*s+wave*12;
        double anchorY=(front?239:242)-lift+(far?-14:0)
                     -p.breath*(front?3.1:.7)+(far?8:-9)*wave;
        // Keep the paws fixed once planted. The folded wrist travels
        // underneath the chest before extension, never through the grass.
        double wristX=footX-(front?36:43)-(front?83:71)*(1-s);
        double wristY=footY-(front?14:9)-(front?63:118)*s;
        double dx=wristX-anchorX,dy=wristY-anchorY;
        double len=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double reach=front?328:316;
        double gap=reach*reach-len*len;
        double curve=Math.Sqrt(.5*(gap+Math.Sqrt(gap*gap+36000000)))*.5;
        double bend=curve*(front?(.64-.36*s):(-.73-.03*s));
        double kx=anchorX+dx*.49-dy/len*bend;
        double ky=anchorY+dy*.49+dx/len*bend;
        double outwards=Weight(s+.27*plant,0,.82);
        double foldedX=anchorX+(front?-20:86);
        double foldedY=anchorY+(front?104:54);
        double kneeX=foldedX+(kx-foldedX)*outwards;
        double kneeY=foldedY+(ky-foldedY)*outwards;
        layer=9;
        Sprite("dog",DogX+DogUnit*(footX-119),DogY+DogUnit*(footY-5),
               DogUnit*227,DogUnit*84,.84*open);
        skeleton[2]=(float)anchorX; skeleton[3]=(float)anchorY;
        skeleton[4]=(float)kneeX; skeleton[5]=(float)kneeY;
        skeleton[6]=(float)wristX; skeleton[7]=(float)wristY;
        skeleton[8]=(float)footX; skeleton[9]=(float)footY;
        skeleton[10]=front?1:0;skeleton[11]=far?1:0;
        skeleton[12]=(float)wave;skeleton[13]=(float)open;
        double left=Math.Min(Math.Min(anchorX,kneeX),Math.Min(wristX,footX))-175;
        double right=Math.Max(Math.Max(anchorX,kneeX),Math.Max(wristX,footX))+175;
        double y=Math.Min(kneeY,anchorY)-184;
        layer=26;
        Sprite("dog",DogX+DogUnit*left,DogY+DogUnit*y,DogUnit*(right-left),DogUnit*(473-y));
    }
    void Stand27(Pup p) {
        skeleton[0]=(float)p.fore;skeleton[1]=(float)p.rear;
        if(p.rear>0) {
            double t=p.standTime;
            double arch=LoadCycle(t,4.37,7.56,12.18,15.05);
            double wag=arch*(.8*Math.Sin(3.52*t)+.21*Math.Sin(7.04*t));
            double ripple=ShakeWave(t-7.92-.248);
            double y=257-p.rear*290-p.hipWave*9;
            double root=195+15*p.rear+11*p.hipWave;
            // The tail uncoils behind the rump, then swings up on a constant
            // length arc. A straight interpolation would collapse midway.
            double reach=32+162*Weight(p.rear,.02,.94);
            double pitch=-.72+1.92*arch+.108*wag+.08*ripple;
            double basePitch=pitch-.78*arch+.036*ripple;
            skeleton[2]=(float)root;skeleton[3]=(float)y;
            skeleton[4]=(float)(root-.70*reach*Math.Cos(basePitch));
            skeleton[5]=(float)(y-.70*reach*Math.Sin(basePitch));
            skeleton[6]=(float)(root-reach*Math.Cos(pitch));
            skeleton[7]=(float)(y-reach*Math.Sin(pitch));
            layer=28;
            Sprite("dog",DogX-DogUnit*115,DogY-DogUnit*338,
                   DogUnit*426,DogUnit*751);
        }
        Leg27(p,false,true);Leg27(p,true,true);
        skeleton[2]=(float)p.shoulderWave;skeleton[3]=(float)p.hipWave;
        skeleton[4]=(float)p.breath;skeleton[5]=(float)p.raise;
        skeleton[6]=(float)PawPlant(p.standTime,false,false);
        skeleton[7]=(float)PawPlant(p.standTime,true,false);
        skeleton[8]=(float)LoadCycle(p.standTime,3.87,5.09,14.32,15.57);
        skeleton[9]=(float)PawPlant(p.standTime,true,true);
        skeleton[10]=(float)LoadCycle(p.standTime,3.69,4.77,14.95,16.02);
        skeleton[11]=(float)FrontLift;skeleton[12]=(float)RearLift;
        skeleton[13]=(float)p.transfer;
        layer=25;
        Sprite("dog",DogX-DogUnit*64,DogY-DogUnit*416,DogUnit*1312,DogUnit*880);
        Leg27(p,false,false);Leg27(p,true,false);
    }
}
