using System;

// Deterministic check of the animation clock, independent of GPU throughput.
public static class DogCheck {
    static readonly int[] visits={65,209,382,515,677,818};
    static readonly string[] species={"bfly2","bfly3","bfly1"};
    static readonly string[] actions={"yawn","shake head","rise and shake coat"};
    const int Hz=120;
    static double t;
    static void Need(bool ok,string name) {
        if(!ok)throw new Exception(String.Format("{0} at {1:F6}s",name,t));
    }
    static bool Asleep(Renderer.Pup p) {
        return p.look==0 && p.jaw==0 && p.shake==0 && p.yaw==0 && p.flap==0 &&
               p.fore==0 && p.rear==0 && p.raise < -12;
    }
    static bool Same(Renderer.Pup a,Renderer.Pup b){
        return a.perched==b.perched && a.visitor==b.visitor && a.response==b.response &&
            Math.Abs(a.look-b.look)+Math.Abs(a.jaw-b.jaw)+Math.Abs(a.ear-b.ear)+
            Math.Abs(a.breath-b.breath)+Math.Abs(a.raise-b.raise)+Math.Abs(a.lean-b.lean)+
            Math.Abs(a.tilt-b.tilt)+Math.Abs(a.yaw-b.yaw)+Math.Abs(a.fore-b.fore)+
            Math.Abs(a.rear-b.rear)+Math.Abs(a.shake-b.shake)+Math.Abs(a.flap-b.flap)+
            Math.Abs(a.shoulderWave-b.shoulderWave)+Math.Abs(a.hipWave-b.hipWave)+
            Math.Abs(a.whiskers-b.whiskers)+Math.Abs(a.farFlap-b.farFlap)+Math.Abs(a.dip-b.dip)+
            Math.Abs(a.tongue-b.tongue)+Math.Abs(a.EarX-b.EarX)+Math.Abs(a.EarY-b.EarY)<1e-6;
    }
    public static int Main(){
        int period=Renderer.MeadowPeriod;
        Need(period==900,"meadow length");
        var plantMethod=typeof(Renderer).GetMethod("PawPlant",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        var plantar=(Func<double,bool,bool,double>)Delegate.CreateDelegate(
            typeof(Func<double,bool,bool,double>),plantMethod);
        int planted=0;
        var last=Renderer.SchnauzerAt(-1.0/Hz);
        int n=-1,contactFrames=0,yawns=0,headShakes=0,rises=0,rests=0;
        double minGap=period,maxGap=0,maxEye=0,maxJaw=0,maxLift=0,maxYaw=0,maxSide=0;
        int[] flags=new int[6],perch=new int[6],stand=new int[6],shaking=new int[6];
        int[] reversals=new int[6],direction=new int[6],lagged=new int[6];
        double maxRollStep=0,maxEarStep=0,peakRoll=0,peakLean=0;
        for(int frame=0;frame<=period*Hz;frame++){
            t=frame/(double)Hz;
            var p=Renderer.SchnauzerAt(t);
            Need(Same(p,Renderer.SchnauzerAt(t+period)),"repeat");
            Need(p.jaw>=0 && p.jaw<=1 && p.look>=0 && p.look<=1 && p.fore>=0 &&
                p.fore<=1.000001 && p.rear>=0 && p.rear<=1,"pose bounds");
            var b=Renderer.EarVisit(p);
            if(p.perched && !last.perched) {
                ++n;
                Need(n<visits.Length && t==visits[n] && Asleep(last),"landing");
                Need(Renderer.CallerSpecies(p)==species[n%3],"caller");
                double gap=n==0?t+period-visits[5]:t-visits[n-1];
                minGap=Math.Min(minGap,gap);maxGap=Math.Max(maxGap,gap);
            }
            double elapsed=n<0?-1:t-visits[n];
            Need(p.perched==(elapsed>=0&&elapsed<=.71),"perch length");
            if(p.perched) {
                Need(Asleep(p) && b.contact==1 && b.weight==1,"asleep on landing");
                Need(Math.Abs(p.EarX-b.x)+Math.Abs(p.EarY-b.y)<1e-8,"ear registration");
                perch[n]++;contactFrames++;
            }
            if(p.ear!=0)Need(elapsed>.48 && elapsed<1.37,"ear flick");
            if(elapsed<0||elapsed>=21)Need(Asleep(p),"unprompted wake");
            else {
                int response=n%3;
                Need(p.response==response,"reaction order");
                if(p.ear!=0)flags[n]|=1;
                if(p.look>0)Need(elapsed>1 && (flags[n]&1)!=0,"opens before ear flick");
                if(p.look>.99)flags[n]|=2;
                if(p.jaw>0||p.tongue>0){
                    Need(response==0 && p.look<.05 && (flags[n]&2)!=0,"unexpected yawn");
                    if(p.jaw>0&&last.jaw==0)yawns++;
                    if(p.jaw>.99&&p.tongue>.97)flags[n]|=4;
                    if(p.jaw>.003&&p.jaw<.965)Need(p.jaw!=last.jaw,"held jaw");
                }
                if(p.shake>0) {
                    Need(response!=0 && (flags[n]&2)!=0,"shake order");
                    if(response==1 && last.shake==0)headShakes++;
                    if(response==2){
                        Need(p.fore>.99 && p.rear>.99 && p.raise>300,"shake before stand");
                        for(int foot=0;foot<4;foot++){
                            Need(plantar(p.standTime,(foot&1)!=0,(foot&2)!=0)==1,"paw unplanted during shake");
                            planted++;
                        }
                    }
                    if(response==1) {
                        Need(p.fore==0&&p.rear==0&&p.look==0&&p.jaw==0,"head shake not braced");
                        Need(Math.Abs(p.lean)<19 && Math.Abs(p.yaw)<.23,"excess lateral travel");
                        peakRoll=Math.Max(peakRoll,Math.Abs(p.tilt));
                        peakLean=Math.Max(peakLean,Math.Abs(p.lean));
                        int turn=p.tilt>.13?1:p.tilt<-.13?-1:0;
                        if(turn!=0&&turn!=direction[n]){
                            if(direction[n]!=0)reversals[n]++;
                            direction[n]=turn;
                        }
                        if(Math.Abs(p.farFlap-p.flap)>.025&&Math.Abs(p.whiskers)>.025)lagged[n]++;
                    }
                    double rotation=response==1?p.tilt:p.yaw;
                    if(rotation>.33)flags[n]|=8;
                    if(rotation<-.33)flags[n]|=16;
                    if(Math.Abs(p.flap)>.24)flags[n]|=32;
                    if(Math.Abs(p.shoulderWave)>.7 && Math.Abs(p.hipWave-p.shoulderWave)>.75)flags[n]|=64;
                    shaking[n]++;
                }
                if(p.fore>0||p.rear>0){
                    Need(response==2 && (flags[n]&2)!=0,"unexpected rise");
                    if(last.fore==0&&p.fore>0)rises++;
                    if(p.fore>.06&&p.rear==0 && shaking[n]==0)flags[n]|=128;
                    if(p.fore>.99&&p.rear>.99)stand[n]++;
                    if(p.fore>.06&&p.rear==0 && shaking[n]>0)flags[n]|=256;
                }
                if(elapsed>20&&Asleep(p)&&(flags[n]&512)==0) {rests++;flags[n]|=512;}
            }
            maxEye=Math.Max(maxEye,Math.Abs(p.look-last.look));
            maxJaw=Math.Max(maxJaw,Math.Abs(p.jaw-last.jaw));
            maxLift=Math.Max(maxLift,Math.Abs(p.raise-last.raise));
            maxYaw=Math.Max(maxYaw,Math.Abs(p.yaw-last.yaw));
            maxSide=Math.Max(maxSide,Math.Abs(p.lean-last.lean));
            bool toss=p.response==1 && p.standTime>3.4 && p.standTime<5.3;
            double rollStep=Math.Abs(p.tilt-last.tilt);
            double earStep=Math.Max(Math.Abs(p.flap-last.flap),Math.Abs(p.farFlap-last.farFlap));
            maxRollStep=Math.Max(maxRollStep,rollStep);maxEarStep=Math.Max(maxEarStep,earStep);
            Need(maxEye<.06 && maxJaw<.009 && maxLift<2.7 && maxYaw<.055 && maxSide<4.5 &&
                 rollStep<(toss?.135:.03) && Math.Abs(p.fore-last.fore)<.009 &&
                 Math.Abs(p.rear-last.rear)<.009 && earStep<(toss?.18:.043) &&
                 Math.Abs(p.hipWave-last.hipWave)<.12 && Math.Abs(p.shoulderWave-last.shoulderWave)<.12,
                 "pose discontinuity");
            last=p;
        }
        Need(n==5&&yawns==2&&headShakes==2&&rises==2&&rests==6,"action counts");
        Need(minGap==133 && maxGap==173,"landing gaps");
        int[] required={1|2|4|512,1|2|8|16|32|512,1|2|8|16|32|64|128|256|512};
        for(int i=0;i<6;i++) {
            Console.WriteLine("{0}s {1} {2}: perch={3} stand={4} shake={5} flags={6}",
                visits[i],species[i%3],actions[i%3],perch[i],stand[i],shaking[i],flags[i]);
            Need(perch[i]==86&&flags[i]==required[i%3],"incomplete reaction "+i);
            Need(i%3!=2||stand[i]>=4*Hz,"standing too briefly");
            if(i%3==1) {
                Console.WriteLine("Head roll reversals={0}, asymmetrical lag + beard frames={1}",reversals[i],lagged[i]);
                Need(shaking[i]>Hz&&shaking[i]<2*Hz&&reversals[i]>=5&&reversals[i]<=9&&lagged[i]>20,"head dynamics");
            }
            if(i%3==2)Need(shaking[i]>2*Hz,"body shake too brief");
        }
        Console.WriteLine("PASS {0} poses including the repeated endpoint @ {1} Hz. Fully perched frames={2}, gaps {3}-{4}s incl. wrap. Yawns={5}, head shakes={6}, rises={7}, asleep again={8}.",
            period*Hz+1,Hz,contactFrames,minGap,maxGap,yawns,headShakes,rises,rests);
        Console.WriteLine("Max delta/step eye={0:F6} jaw={1:F6} lift={2:F4} yaw={3:F6} side={4:F4}",maxEye,maxJaw,maxLift,maxYaw,maxSide);
        Console.WriteLine("All four paw controls planted during {0} body-shake frames.",planted/4);
        Console.WriteLine("Peak head roll={0:F1}deg lean={1:F2} native px. Max roll and ear rad/frame={2:F3}, {3:F3}",peakRoll*180/Math.PI,peakLean*.54,maxRollStep,maxEarStep);
        return 0;
    }
}
