using System;

// Screen x/y follow the original six orbits. A third coordinate gives the
// direction of flight even where the screen x velocity passes through zero.
public sealed partial class Renderer
{
    static readonly double[] SwallowScales={1,1.38,.84,.85,.36,.5};
    void GroveSwallows(double a)
    {
        layer=23;
        for(int k=0;k<6;++k) {
            int i=GroveOrder[k];
            double p=GroveFlight[i,4], r=GroveFlight[i,2], height=GroveFlight[i,3];
            double turn=a*GroveFlight[i,5]+p+.22*Math.Sin(3*a+i);
            double rate=GroveFlight[i,5]+.66*Math.Cos(3*a+i);
            double sn=Math.Sin(turn),cs=Math.Cos(turn);
            double x=GroveFlight[i,0]+r*sn+142*Math.Sin(2*a+p)+43*Math.Sin(7*a-i);
            double y=GroveFlight[i,1]+height*cs+18*Math.Sin(2*turn+i)+12*Math.Sin(8*a+i);
            double vx=r*cs*rate+284*Math.Cos(2*a+p)+301*Math.Cos(7*a-i);
            double vy=(-height*sn+36*Math.Cos(2*turn+i))*rate+96*Math.Cos(8*a+i);
            double vz=.64*r*sn*rate;
            double yaw=Math.Atan2(vz,vx);
            double pitch=Math.Atan2(-vy,Math.Sqrt(vx*vx+vz*vz));
            double bank=.42+.42*sn*sn+.15*Math.Sin(2*turn+p)+.09*Math.Cos(11*a+i);
            double beat=a*GroveFlight[i,6]+p+.6*Math.Sin(17*a-p);
            double glide=GroveEase((Math.Sin(a*GroveFlight[i,7]+i)+.42)*1.2);
            double stroke=Math.Sin(beat), exertion=.045+.955*glide;
            double elbow=.09+.83*stroke*exertion;
            // The wrist trails the shoulder on each power stroke and recovery.
            double wrist=.07+1.065*Math.Sin(beat-.61)*exertion;
            y+=3*stroke*glide;
            double span=SwallowScales[i]*(.963-.077*cs)*176;
            dogValue=(float)wrist;
            Sprite("gsky",x,y,span,span,i>=4?.78:.96,0,.5,.5,yaw,pitch,bank,elbow);
        }
        dogValue=0;
        layer=0;
    }
}
