using System;

// Articulated sparrow. The 192 views of the turn are samples of one
// depth-tested 3D pivot. The eye, bill, feet and tail move on distinct arcs.
// Pose 191 is the exact left profile, matching the first resting frame there.
public sealed partial class Renderer
{
    static double PerchFlight(double f)
    {
        double bell=Math.Sin(Math.PI*f);
        return bell*bell*(.78+.22*Math.Cos(GroveTau*(1.95*f-.10)));
    }

    void GrovePerch(double t)
    {
        double a=GroveUnit((t-7.50)/.78), b=GroveUnit((t-23.15)/.80);
        double outArc=4*a*(1-a), inArc=4*b*(1-b);
        double hop=GroveEase(a)-GroveEase(b);
        double wing=Math.Max(Math.Max(PerchFlight(a),PerchFlight(b)),
                              .68*GroveBell(t,17.51,.86));
        double look=.54*GroveBell(t,2.67,.55)+.36*GroveBell(t,4.97,.42)+
                    .86*GroveBell(t,9.61,.6)+.42*GroveBell(t,10.66,.35)+
                    .95*GroveBell(t,14.67,.59)+.52*GroveBell(t,20.55,.47)+
                    .64*GroveBell(t,26.87,.62);
        double squat=.075*(GroveBell(t,7.365,.135)+GroveBell(t,8.445,.165)+
                            GroveBell(t,23.015,.135)+GroveBell(t,24.12,.17));
        double height=1-squat+.008*Math.Sin(GroveTau*t*12/32);
        double width=1+.28*squat;
        double angle=-.052*hop+.095*outArc-.09*inArc;
        double x=1313-482*hop;
        double y=2759+165*hop-147*outArc-150*inArc;
        double contact=1-Math.Max(outArc,inArc);
        Sprite("gshadow",x,y,124,12,.78*contact,angle,.5,.5);
        // Reflect the complete action only at matching profiles. The changing
        // view through each pivot is native, with no horizontal compression.
        double face=1;
        double index=wing>0?224+63*wing:192+31*look;
        if(t>=5.60&&t<7.20) index=191*(t-5.60)/1.60;
        else if(t>=7.20&&t<22.85) {
            face=-1;
            if(t>=21.25) index=191*(t-21.25)/1.60;
        }
        Atlas25("perch25",x,y,368*face*width,368*height,angle,.5,165.0/184,index,16,18);
    }
}
