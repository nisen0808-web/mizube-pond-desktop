using System;

// 兔兔. A visit to the left ear starts each wake sequence. The same contact
// transform drives the insect's feet and the rotating ear. No per-frame timers.
public sealed partial class Renderer
{
    const double DogX=2400, DogY=3110, DogUnit=1.08;
    float dogValue;
    // The meadow spans three train timetables. Keep the visitor sequence and
    // quiet gaps intact through train changes, screen sleep and reattachment.
    public const int MeadowPeriod=900;
    static readonly double[] Landings={65,209,382,515,677,818};
    static readonly double[] WakePace={1,.92,1.13,.96,1.08,1.02};
    static readonly int[] Callers={0,3,1};
    static double DogEase(double t,double a,double b){
        return Smooth((t-a)/(b-a));
    }
    static double DogPulse(double t,double a,double b,double c,double d){
        return DogEase(t,a,b)*(1-DogEase(t,c,d));
    }
    public struct Pup {
        public double breath,look,jaw,raise,tilt,lean,ear,tongue,elapsed;
        public double yaw,flap,fore,rear,shoulderWave,hipWave,standTime,shake;
        public double farFlap,whiskers,dip,transfer;
        public int response;
        public bool perched;
        public int visitor;
        public double EarX, EarY;
    }
    // A short rotation about the cervical axis. Preload to one side before
    // releasing the first turn. Each reversal loses energy and slows down.
    // Always use absolute time, including when sampling a delayed ear tip.
    static double NeckRoll(double u){
        if(u<=-.23||u>=1.09)return 0;
        double windup=-.121*DogPulse(u,-.23,-.041,-.015,.10);
        double phase=Tau*(4.62*u-.79*u*u);
        double gain=DogPulse(u,-.035,.105,.43,1.09);
        double asym=1+.063*Math.Sin(phase-.44);
        return windup+.49*gain*asym*Math.Exp(-.61*Math.Max(0,u))*Math.Sin(phase);
    }
    static double EarInertia(double u,double lag,double baseRoll){
        double follow=.76*NeckRoll(u-lag)+.36*NeckRoll(u-1.72*lag)-.12*NeckRoll(u-3.65*lag);
        return .79*(follow-baseRoll);
    }
    public static Pup SchnauzerAt(double seconds) {
        double time=(seconds%MeadowPeriod+MeadowPeriod)%MeadowPeriod;
        double loop=Tau*(time%300)/300;
        double beat=82*loop+.49*Math.Sin(9*loop)+.19*Math.Sin(17*loop+.13);
        double breath=.50-.43*Math.Cos(beat)-.07*Math.Cos(beat*2+.18);
        int n=0;
        while(n+1<Landings.Length&&time>=Landings[n+1]-6.0)++n;
        double contact=time-Landings[n];
        // Antennae settle before the first ear flick. A twitch sends the visitor
        // back towards the irises. Only this contact timeline can open the eyes.
        double ear=.185*DogPulse(contact,.49,.64,.67,.844)
                  -.067*DogPulse(contact,.70,.85,.88,1.04)
                  +.098*DogPulse(contact,1.01,1.14,1.165,1.36);
        double t=(contact-.59)/WakePace[n];
        double eyes=DogPulse(t,.55,1.65,4.18,5.03);
        eyes*=1-DogPulse(t,2.54,2.78,2.81,3.13);
        double attentive=DogPulse(t,.43,1.96,4.05,5.0);
        double yawning=DogPulse(t,4.78,6.41,7.45,8.96);
        double mouth=DogPulse(t,5.03,6.64,7.22,8.83)
                    *(1-.024*DogPulse(t,6.66,6.95,7.0,7.38));
        double tongue=DogPulse(t,5.4,6.79,7.19,8.65);
        double awake=DogPulse(t,.36,1.91,8.50,10.75);
        double settle=DogPulse(t,9.83,10.76,10.86,11.86);
        double side=(n%2==0?1:-1);
        Pup p=new Pup {
            response=n%3,standTime=t,
            breath=breath+.69*DogPulse(t,5.06,6.45,7.06,8.69),
            look=eyes,jaw=mouth,ear=ear,tongue=tongue,elapsed=contact,
            perched=contact>=0&&contact<=.71, visitor=Callers[n%Callers.Length],
            raise=54*awake-16+5*attentive+30*yawning-3.9*settle+2.0*breath,
            tilt=.079*(1-awake)-.07*side*DogPulse(t,1.65,2.74,3.68,4.71)
                    + .023*side*yawning+.008*Math.Sin(beat+.81),
            lean=4.6*side*attentive-3.0*yawning+.54*Math.Cos(beat)
        };
        if (p.response!=0 && t>3.13) {
            p.jaw=p.tongue=0;
            p.breath=breath;
            if(p.response==1) {
                // Forepaws and chest stay down. The neck braces, the lids close,
                // and the skull rolls around an axis just below the eyes.
                double u=t-3.78;
                double brace=DogPulse(u,-.64,-.18,.93,1.52);
                double roll=side*NeckRoll(u);
                double follow=side*NeckRoll(u-.026);
                double baseRoll=NeckRoll(u);
                double glance=DogPulse(u,1.27,1.75,2.10,3.16);
                p.look=DogPulse(t,2.9,3.13,3.22,3.50)+.53*glance;
                p.shake=DogPulse(u,-.23,.065,.71,1.27);
                p.yaw=-.35*follow-.065*roll+.083*side*glance;
                p.flap=side*EarInertia(u,.050,baseRoll);
                p.farFlap=side*EarInertia(u,.059,baseRoll);
                p.whiskers=.69*(side*NeckRoll(u-.026)-roll);
                p.dip=brace*.38+.39*roll*roll;
                p.tilt+=roll-.023*side*yawning+.047*side*glance;
                p.lean+=3*yawning+23*Math.Sin(roll)+5*follow;
                p.raise+=14*brace-24*(1-Math.Cos(roll))-30*yawning
                         -8*DogPulse(u,1.04,1.42,1.51,1.97);
            } else {
                // The dog pulls its paws underneath, leads with the shoulders,
                // straightens the hocks and only then rolls the coat from head to tail.
                // Shift weight onto the elbows before moving the feet. The
                // continuous support curve also drives the coat at ground contact.
                p.transfer=LoadCycle(t,3.16,4.04,15.67,16.67);
                double u=t-7.92, env=LoadCycle(u,0,.75,2.17,3.43);
                double a=ShakePhase(u);
                double bow=LoadCycle(t,4.17,5.68,5.88,7.32);
                double rise=LoadCycle(t,3.16,4.45,4.58,5.94);
                // One continuous push. The forequarters never come to a halt
                // mid-stride. The hips settle first on the way back down.
                p.fore=.27*LoadCycle(t,3.55,5.90,13.37,16.00)
                      +.73*LoadCycle(t,4.24,7.54,12.42,15.79);
                p.rear=LoadCycle(t,4.39,7.32,12.00,15.18);
                p.shake=env;
                p.shoulderWave=ShakeWave(u-.068);
                p.hipWave=ShakeWave(u-.163);
                // The neck turns first. Ear flaps, beard, shoulder, hip and
                // tail have separate delays rather than moving as one piece.
                double turn=env*Math.Sin(a),roll=ShakeWave(u-.023);
                double glance=LoadCycle(t,11.00,11.94,12.44,13.70);
                p.yaw=.342*turn+.13*glance;
                p.flap=.267*ShakeWave(u-.085);
                p.farFlap=.252*ShakeWave(u-.098);
                p.whiskers=.113*ShakeWave(u-.121);
                p.dip=.21*env+.28*bow;
                p.look=DogPulse(t,2.9,3.13,4.06,4.97)
                       +.88*LoadCycle(t,5.84,7.31,7.64,8.14)
                       +.71*LoadCycle(t,11.00,11.92,12.89,14.52);
                double alert=LoadCycle(t,.36,1.91,14.69,16.88);
                double sink=LoadCycle(t,15.30,16.82,16.94,17.84);
                double tuck=LoadCycle(t,12.43,13.95,14.18,15.98);
                p.breath+=.35*LoadCycle(t,6.35,7.5,7.77,8.49);
                p.raise=54*alert-16+5*attentive+2*breath+285*p.fore-31*bow
                       +17*rise+env*(4*Math.Cos(a*2)-16)-6.8*sink-10*tuck;
                p.tilt=.079*(1-alert)-.07*side*DogPulse(t,1.65,2.74,3.68,4.71)
                       +.008*Math.Sin(beat+.81)+.208*roll+.054*bow-.039*glance;
                p.lean=4.6*side*attentive+.54*Math.Cos(beat)+25*bow-44*p.fore
                       +14*turn+5*p.shoulderWave+12*rise-11*tuck;
            }
        }
        // Head coordinates. The ear rotates at (145,94); its rim is at (91,35).
        double ex=145-54*Math.Cos(ear)+59*Math.Sin(ear)-211;
        double ey=94-54*Math.Sin(ear)-59*Math.Cos(ear)-169;
        p.EarX=DogX+DogUnit*(837+p.lean+ex*Math.Cos(p.tilt)-ey*Math.Sin(p.tilt));
        p.EarY=DogY+DogUnit*(164-p.raise+ex*Math.Sin(p.tilt)+ey*Math.Cos(p.tilt));
        return p;
    }
    void Schnauzer(Pup p) {
        // Overlapping translucent ground shadows under the flanks, chest and toes.
        layer=9;dogValue=0;
        Sprite("dog",DogX+DogUnit*8,DogY+DogUnit*302,DogUnit*1198,DogUnit*188,1-.44*(p.fore+p.rear)*.5);
        if(p.transfer>0) {
            // A single solid neck behind the rib cage and upper legs.
            layer=27;
            skeleton[0]=(float)p.fore; skeleton[1]=(float)p.rear;
            skeleton[2]=(float)(617+12*p.shoulderWave+14*p.fore);
            skeleton[3]=(float)(193-FrontLift*p.fore-8*p.shoulderWave);
            skeleton[4]=(float)(808+p.lean);skeleton[5]=(float)(199-p.raise);
            skeleton[6]=1; skeleton[7]=(float)p.transfer;
            Sprite("dog",DogX+DogUnit*452,DogY-DogUnit*425,DogUnit*590,DogUnit*852);
            Stand27(p);
        }
        else {
        layer=6;dogValue=(float)p.raise;
        Sprite("dog",DogX,DogY,DogUnit*1199,DogUnit*456,1,0,0,0,0,0,1,456.0/1312);
        // A separate, anchored thorax cel sits behind the forelegs.
        layer=7;
        Sprite("dog",DogX+DogUnit*606,DogY+DogUnit*(282-p.breath*5.2),
               DogUnit*1199,DogUnit*456,1,.006*p.breath,606.0/1199,282.0/456,
               0,0,1,456.0/1312);
        }
        // The neck fills the foreshortened gap between the moving jaw and scapula.
        double support=Math.Max(p.shake,Math.Max(p.fore,Math.Abs(p.flap)));
        if(support>0 && p.transfer<=0){
            layer=27;
            skeleton[6]=0;
            skeleton[0]=(float)p.fore; skeleton[1]=(float)p.rear;
            skeleton[2]=(float)(637+13*p.shoulderWave+9*p.fore);
            skeleton[3]=(float)(176-FrontLift*p.fore-10*p.shoulderWave);
            skeleton[4]=(float)(828+p.lean);skeleton[5]=(float)(215-p.raise);
            Sprite("dog",DogX+DogUnit*452,DogY-DogUnit*425,
                   DogUnit*590,DogUnit*852,Smooth(support*6));
        }
        layer=8;
        dogValue=(float)(p.jaw>0?-p.jaw:p.look*2);
        headTurn=(float)p.yaw;earDrag=(float)p.flap;
        bool wide=p.transfer>0 || Math.Abs(p.yaw)+Math.Abs(p.flap)+Math.Abs(p.farFlap)+Math.Abs(p.whiskers)+p.dip>.00001;
        skeleton[0]=(float)p.farFlap; skeleton[1]=(float)p.whiskers;
        skeleton[2]=(float)p.dip; skeleton[3]=p.transfer>0?1:0;
        // Head pivots through the neck; the muzzle clears the toes before the jaw opens.
        Sprite("dog",DogX+DogUnit*(837+p.lean),DogY+DogUnit*(164-p.raise),
               DogUnit*(wide?552:408),DogUnit*(wide?532:448),1,p.tilt,
               wide?283.0/552:211.0/408,wide?211.0/532:169.0/448,
               p.ear,p.tongue,wide?552.0/408:1,wide?532.0/448:1);
        layer=0;headTurn=earDrag=0;
    }
}
