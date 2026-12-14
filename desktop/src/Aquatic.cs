using System;

// All positions are registered to the 15360 by 4320 illustration. A movement
// clock drives placement independently of monitor refresh and rendering rate.
public sealed partial class Renderer
{
    private const double AquaTau = 2 * Math.PI;

    private static double AquaEase(double x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        return x * x * (3 - 2 * x);
    }

    private void Aquatic(double seconds)
    {
        double t = seconds - 300 * Math.Floor(seconds / 300);
        AquaKoi(t, false);
        AquaKoi(t, true);
        AquaSwimmer(t);
        AquaClimber(t);
    }

    private void AquaKoi(double t, bool second)
    {
        // Two sheltered lanes. The fish turn below the visible surface in
        // staggered passes. No 2D squash, backwards swimming or upside-down poses.
        double k = AquaTau * t / 300;
        double q = 10*k + (second ? 0.87 : -0.67)
                   + 0.159*Math.Sin((second ? 13 : 17)*k)
                   + 0.054*Math.Sin((second ? 29 : 23)*k);
        double sn = Math.Sin(q), cs = Math.Cos(q);
        double visible = AquaEase((Math.Abs(cs)-0.034)/0.361);
        if (visible < 0.0001) return;
        double sign = cs >= 0 ? 1 : -1;
        double a = second ? 475 : 655, b = second ? 89 : 94;
        double beat = (second ? 218 : 247)*k + (second ? 1.63 : 0)
                      + 0.83*Math.Sin((second ? 37 : 41)*k)
                      + 0.36*Math.Sin((second ? 65 : 71)*k);
        double wave = Math.Sin(beat) *
            (0.67 + 0.33*Math.Sin(k*(second ? 47 : 38) + Math.Sin(q)));
        double x = (second ? 9940 : 8240) - a*sn + 2.3*cs*Math.Sin(beat*2);
        double y = (second ? 3889 : 3753) + b*cs + 8*Math.Sin(2*q)
                   + 6*Math.Sin((second ? 23 : 28)*k) + 1.4*wave;
        double slope = Math.Atan2(-b*sn + 16*Math.Cos(2*q), a*(0.14 + Math.Abs(cs)));
        double rotation = sign*((second ? 0.398 : 0.404) - slope + 0.019*wave);
        double shadeY = y + (second ? 159 : 194) + 15*visible;
        Sprite(second ? "ashade1" : "ashade0", x+40, shadeY,
               sign*(second ? 740 : 670), second ? 250 : 225,
               0.80*visible, rotation*0.5, 0.405, 0.45);
        // The 49 poses form an open interval, never interpolate 48 back to 0.
        double tail=Math.Max(0,Math.Min(48,24+24*wave));
        double sheen = 0.955 + 0.042*Math.Sin(3*q + 0.62*Math.Sin(7*k));
        Atlas25(second ? "akoi1" : "akoi0",x,y,sign*(second ? 478 : 498),
                second ? 286 : 298,rotation,.5,.5,tail,7,7,visible*sheen);
    }

    // Side view of a freshwater swimmer. The route and cadence have their
    // own smooth clocks. Each has an integral winding number over 300 seconds.
    struct SwimPose
    {
        public double x, line, y, dir, phase, tilt, neck, show, surface, steer;
    }
    const int SwimCycles = 139;
    static double SwimBeat(double k)
    {
        return SwimCycles*(k+.018*Math.Sin(31*k)+.016*Math.Sin(11*k))+.71;
    }
    static SwimPose SwimAt(double t)
    {
        double k=AquaTau*t/300, f=SwimBeat(k);
        // The acceleration peak precedes the end of the power stroke.
        // A slow second modulation lets the body coast while the legs fold.
        double q=6*k-.72+.074*Math.Sin(31*k-.47)+.061*Math.Sin(11*k-.24)
                 +.0092*Math.Sin(2*f-3.28);
        double sn=Math.Sin(q), cs=Math.Cos(q), dir=cs>0?1:-1;
        double x=11944-769*sn, line=3707-71*cs+13*Math.Sin(2*q);
        // The far apex of each turn is fully underwater. The projected
        // tangent keeps rotating while obscured, including across the reversal.
        double arc=Math.Abs(cs), show=AquaEase((arc-.18)/.31);
        double tangent=Math.Atan2(71*sn+26*Math.Cos(2*q),769*Math.Max(.31,arc));
        double pitch=-dir*tangent+.013*dir*Math.Sin(f-.35)+.006*Math.Cos(2*f);
        // A smaller dip periodically wets the crown between the deep turns.
        double breath=31*k-.25+.27*Math.Sin(13*k);
        double dip=AquaEase((Math.Cos(breath)-.51)/.49);
        double depth=(1-AquaEase((arc-.21)/.38))*103+dip*30;
        double lift=Math.Sin(2*f-.23)*1.33+Math.Sin(breath+.8)*2.9;
        double neck=-.245+.078*Math.Sin(breath+.15)+.022*Math.Sin(f-.92)
                    -.10*dip-.14*sn*cs*(1-show);
        return new SwimPose{x=x, line=line, y=line-14+depth+lift, dir=dir,
            phase=f, tilt=pitch, neck=neck, show=show,
            surface=1-AquaEase((depth-7)/48),steer=sn*sn*sn};
    }
    private void AquaWave(int frame, double x, double y, double w, double h, double opacity)
    {
        if (opacity < 0.001) return;
        Sprite("arings", x, y, w, h, opacity, 0, 0.5, 0.5,
               0, (frame & 3)*0.25, 1, 0.25);
    }

    // Ripple origins are sampled once, when the two diagonal feet finish
    // their push. They stay fixed in the pond, even as the turtle speeds up.
    struct SwimPulse {public double time, x, y, dir, strength;}
    static readonly SwimPulse[] SwimPulses=MakeSwimPulses();
    static SwimPulse[] MakeSwimPulses()
    {
        var pulses=new SwimPulse[SwimCycles*2];
        for(int i=0;i<pulses.Length;i++){
            double target=(i+.68)*Math.PI, lo=0, hi=AquaTau;
            for(int j=0;j<40;j++){
                double mid=(lo+hi)*.5;
                if(SwimBeat(mid)<target)lo=mid;else hi=mid;
            }
            double t=lo*300/AquaTau;
            SwimPose p=SwimAt(t);
            pulses[i]=new SwimPulse{ time=t,x=p.x,y=p.line,dir=p.dir,
                strength=p.show*(.26+.74*p.surface) };
        }
        return pulses;
    }
    void AquaWake(double t)
    {
        int last=(int)Math.Floor(SwimBeat(t*AquaTau/300)/Math.PI-.68);
        for(int n=last;n>last-8;--n){
            int index=n<0?n+SwimPulses.Length:n;
            SwimPulse pulse=SwimPulses[index];
            double a=t-pulse.time+(n<0?300:0);
            if(a>4.5)break;
            double energy=pulse.strength*AquaEase(a/.29)*Math.Exp(-.53*a)*AquaEase(4.5-a);
            double side=(n&1)==0?1:-1;
            double x=pulse.x+1.8*a, y=pulse.y+.83*a, dir=pulse.dir;
            AquaWave(index,x+dir*153,y-side*16,122+117*a,16+26*a,.54*energy);
            AquaWave(index+1,x-dir*87,y+side*17,91+104*a,14+21*a,.43*energy);
        }
    }

    // The power arc occupies the first 37% of a cycle. During recovery the
    // elbow folds inward, the wrist trails and the webbing turns edge-on.
    static double SwimPush(double phase)
    {
        double u=phase-Math.Floor(phase);
        return AquaEase(u/.37)-AquaEase((u-.46)/.54);
    }
    void SwimLegs(SwimPose p, bool near)
    {
        double side=near?1:-1, dir=p.dir;
        double phase=p.phase/AquaTau+(near?0:.5);
        double push=SwimPush(phase), wrist=SwimPush(phase-.067);
        double recovery=phase-Math.Floor(phase);
        double folding=AquaEase((recovery-.46)/.26)*AquaEase((1-recovery)/.28);
        double alpha=p.show*(near?.95:.51);
        double ax=p.x-dir*116, ay=p.y+17+side*6-dir*116*p.tilt;
        // The front limb is articulated at shoulder and wrist. The two
        // overlapping texture regions meet at source coordinate (28,18).
        double a=-.34-(1.91+.095*side*p.steer)*push+.21*folding;
        double full=116-25*folding;
        double thick=51-10*folding;
        double cs=Math.Cos(a), sn=Math.Sin(a);
        double px=-25*full/63, py=6*thick/35;
        double bx=ax+dir*(cs*px-sn*py), by=ay+sn*px+cs*py;
        Sprite("awfront",ax,ay,dir*full*41/63,thick,alpha,dir*a,31.0/41,12.0/35,
               22.0/63,0,41.0/63,1);
        double b=-.08-2.33*wrist-.62*folding;
        Sprite("awfront",bx,by,dir*(56-17*folding),50-23*folding,alpha,dir*b,
               28.0/33,18.0/35,0,0,33.0/63,1);
        // Opposite hind foot drives at the same instant. It sculls further
        // on the outside of the bend, with a slight delay after the shoulder.
        double kick=SwimPush(phase+.46);
        double returning=phase+.46-Math.Floor(phase+.46);
        double tuck=AquaEase((returning-.46)/.26)*AquaEase((1-returning)/.28);
        double leg=-.08-(1.31+.18*side*p.steer)*kick+.14*tuck;
        Sprite("awhind", p.x+dir*103, p.y+14+side*7+dir*103*p.tilt,
               dir*(49-13*tuck),94-25*tuck,alpha,dir*leg,14.0/35,8.0/50);
    }
    private void AquaSwimmer(double t)
    {
        AquaWake(t);
        SwimPose p=SwimAt(t);
        if(p.show<.00001)return;
        double dir=p.dir, contact=p.surface*p.show, x=p.x;
        double neckX=x-dir*(130+5*Math.Sin(p.phase-.54));
        double neckY=p.y-129*dir*p.tilt+1.8*Math.Cos(p.phase-.19);
        double neckAngle=p.tilt+dir*p.neck;
        const double hx=127.0/151, hy=80.0/105;
        // Register the waterline to the pond, not to the bobbing animal.
        float saved=dogValue;
        dogValue=(float)p.line;
        layer=19;
        Sprite("awshell",x,2*p.line-p.y,346*dir,-88,.55*contact,-p.tilt,.5,.61);
        Sprite("awhead",neckX,2*p.line-neckY,151*dir,-105,.54*contact,-neckAngle,hx,hy);
        layer=0;
        AquaWave(3,x-136*dir,p.line+2,299,39,.36*contact);
        AquaWave(1,x+32*dir,p.line+2,401,46,.4*contact);
        layer=18;
        SwimLegs(p,false);
        SwimLegs(p,true);
        layer=16;
        Sprite("awhead",neckX,neckY,151*dir,105,p.show,neckAngle,hx,hy);
        layer=17;
        Sprite("awshell",x,p.y,346*dir,88,p.show,p.tilt,.5,.61);
        layer=0;
        dogValue=saved;
        AquaWave(2,x-dir*234,p.line+1,127,16,.42*contact);
        AquaWave(0,x+24*dir,p.line+4,359,27,.24*contact);
    }

// Periodic, slope-aware movement. The six values at each key are seconds,
// foot plane in the painting, yaw, pitch, and waterline height at its center.
// Camera-facing turns traverse real intermediate views and always remain lit.
    static readonly double[,] ShorePath={
        {  0,5458,4167, 3.35, .30,-58},
        {  5,5361,4112, 3.44, .25,-96},
        { 10,5265,4067, 3.55, .17,-96},
        { 18,5082,3978, 3.57, .24,-96},
        { 27,4873,3872, 3.61, .14,-96},
        { 34,4709,3798, 3.44, .17,-96},
        { 41,4546,3747, 3.25, .10,-96},
        { 44,4498,3740, 3.15, .03,-96},
        { 47,4498,3740, 3.15, .03,-96},
        { 51,4457,3763, 1.57, .01,-96},
        { 55,4501,3785,  .08, .02,-96},
        { 58,4501,3785,  .08, .02,-96},
        { 65,4660,3817,  .26, .08,-96},
        { 73,4854,3889,  .43, .14,-96},
        { 82,5077,3990,  .38, .21,-96},
        { 90,5272,4070,  .26, .22,-96},
        { 95,5400,4124,  .38, .24,-96},
        { 98,5473,4177,  .54, .30,-30},
        {100,5528,4215,  .26, .16, 20},
        {103,5624,4246,  .06, .00, 29},
        {113,6042,4250, -.12, .00, 27},
        {118,6216,4217, -.44, .00, 31},
        {121,6279,4175,-1.57, .00, 32},
        {124,6210,4144,-2.99, .00, 28},
        {130,5991,4148,-3.27, .00, 32},
        {139,5722,4199,-3.44, .00, 28},
        {144,5598,4217,-3.21, .00, 27},
        {147,5523,4207,-2.87, .14, 17},
        {150,5458,4167, 3.35-AquaTau, .30,-58}
    };
    static readonly int ShoreCount=ShorePath.GetLength(0)-1;
    static double ShoreKey(int i,int j){
        if(i<0)return ShorePath[ShoreCount-1,j]+(j==0?-150:j==3?AquaTau:0);
        if(i>ShoreCount)return ShorePath[1,j]+(j==0?150:j==3?-AquaTau:0);
        return ShorePath[i,j];
    }
    static double ShoreTangent(int i,int j){
        double left=(ShoreKey(i,j)-ShoreKey(i-1,j))/(ShoreKey(i,0)-ShoreKey(i-1,0));
        double right=(ShoreKey(i+1,j)-ShoreKey(i,j))/(ShoreKey(i+1,0)-ShoreKey(i,0));
        // Monotone Hermite. The stride eases to a complete stop to bask.
        return left*right<=0?0:2*left*right/(left+right);
    }
    static double ShoreEval(double t,int i,int j){
        double dt=ShoreKey(i+1,0)-ShoreKey(i,0);
        double a=(t-ShoreKey(i,0))/dt,b=1-a;
        return b*b*(1+2*a)*ShoreKey(i,j)+a*a*(1+2*b)*ShoreKey(i+1,j)+a*b*dt*(b*ShoreTangent(i,j)-a*ShoreTangent(i+1,j));
    }
    private void AquaClimber(double seconds)
    {
        double t=seconds%150;
        int i=0;while(i+1<ShoreCount&&ShorePath[i+1,0]<t)++i;
        double x=ShoreEval(t,i,1),y=ShoreEval(t,i,2),yaw=ShoreEval(t,i,3),
               pitch=ShoreEval(t,i,4),water=ShoreEval(t,i,5);
        double drive=1-AquaEase((t-41.8)/2.2)+AquaEase((t-47)/1.2)-AquaEase((t-53.8)/1.2)+AquaEase((t-58)/2);
        double stroke=.5*t+.07*Math.Sin(t*AquaTau*13/150);
        double gait=stroke+drive*.013*Math.Sin(2*stroke*AquaTau);
        double beat=AquaTau*gait;
        double neck=.41+.09*Math.Sin(t*AquaTau*34/150)+.27*(1-drive)+.06*Math.Sin(t*AquaTau*13/150);
        double head=.11*Math.Sin(t*AquaTau*17/150)+.36*(1-drive)*Math.Sin(t*AquaTau*23/150)
                   -.64*AquaEase((t-46)/2)*AquaEase((55-t)/2);
        double wet=AquaEase((water+18)/43);
        double turn=Math.Sin(yaw);
        double tilt=pitch+.015*drive*Math.Cos(beat);
        x+=1.1*Math.Cos(yaw)*drive*Math.Sin(2*beat);
        y+=wet*1.7*Math.Sin(beat)-drive*1.4*Math.Cos(2*beat);
        water+=wet*1.4*Math.Sin(beat);
        // Keep the contact patch under the shell on land. The shadow diffuses
        // below the water; surface ripples stay registered to the shore.
        Sprite("acontact",x+2,y+wet*41,181-35*turn*turn,59+17*turn*turn+wet*13,
               .90-.57*wet,tilt,.5,.5);
        AquaWave(2,x,y-water,208,39,.53*wet);
        AquaWave(1,x-32*Math.Cos(yaw),y-water,236,47,.28*wet);
        float prior=dogValue;
        layer=24; dogValue=(float)gait;
        Sprite("plate",x,y,252,232,.5+.5*head,tilt,.5,.5,
               yaw+.019*drive*Math.Sin(beat),drive,water,neck);
        layer=0;dogValue=prior;
        AquaWave(0,x,y-water+3,171,26,.42*wet);
    }
}


