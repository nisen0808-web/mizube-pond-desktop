using System;

public sealed partial class Renderer
{
    // Interpolate the registered volumes on each branch of the turn. Both end
    // poses match the adjoining walking cycle, including the eyes and every toe.
    public struct RedPose {
        public double x,y,lift,tilt,index;
        public bool left;
    }
    static readonly double[] TailStart = {4.65,8.67,16.08,20.30,23.03,26.43,29.51};
    static readonly double[] TailLength= {1.90,2.46,1.75,2.57,3.16,2.97,2.36};
    public static RedPose RedAt(double seconds) {
        double cycle=seconds/300.0,angle=cycle*GroveTau;
        double clock=9*cycle+.046*Math.Sin(3*angle)+.025*Math.Sin(7*angle);
        double t=(clock-Math.Floor(clock))*32;
        int j=1;
        while (j<GroveHopTimes.Length-1 && t>GroveHopTimes[j]) ++j;
        double q=GroveUnit((t-GroveHopTimes[j-1])/(GroveHopTimes[j]-GroveHopTimes[j-1]));
        double move=GroveHopPos[j]-GroveHopPos[j-1];
        double d=GroveHopPos[j-1]+move*(.43*q+.57*GroveEase(q));
        int m=1;
        while(m<GroveBranchX.Length-1 && d>GroveBranchX[m])++m;
        double along=(d-GroveBranchX[m-1])/(GroveBranchX[m]-GroveBranchX[m-1]);
        double y=532+GroveBranchY[m-1]+along*(GroveBranchY[m]-GroveBranchY[m-1]);
        double lift=0;
        bool left=t>=8.62&&t<20.23;
        double frame=258;
        if(move!=0){
            lift=21*Math.Pow(Math.Max(0,Math.Sin(Math.PI*q)),1.54);
            frame=193+64*q;
        } else if(t>=6.60 && t<8.62) frame=192*(t-6.60)/2.02;
        else if(t>=18.06 && t<20.23) frame=192*(t-18.06)/2.17;
        else for(int i=0;i<TailStart.Length;i++) {
            double f=(t-TailStart[i])/TailLength[i];
            if(f>=0 && f<1){frame=258+108*f;break;}
        }
        return new RedPose{x=3244+d,y=y,lift=lift,tilt=.117*d/658,left=left,index=frame};
    }
    void GroveSquirrel(double seconds) {
        RedPose s=RedAt(seconds);
        double r=96-s.lift*.74;
        Sprite("gshadow",s.x+4,s.y-2,r*2,r*.30,.89-s.lift*.014,s.tilt,.5,.5);
        Atlas25(s.left?"branch251":"branch250",s.x,s.y-s.lift,608,352,s.tilt,.5,324.0/352,s.index,16,23);
    }
}
