using System;

// The origin of each pose is the thorax. Coordinates below are individual flower
// centres measured in the painting's 15360 x 4320 coordinate system.
public sealed partial class Renderer
{
    struct BflyBloom
    {
        public readonly double x, y, heading, rest, lift;
        public BflyBloom(int x, int y, int heading, int rest, int lift)
        {
            this.x=x; this.y=y; this.heading=heading*Tau/360;
            this.rest=rest*.01; this.lift=lift;
        }
    }

    sealed class BflyPath
    {
        public readonly string species;
        public readonly double span, offset, laps, beats;
        public readonly BflyBloom[] stops;
        public BflyPath(string species, int span, double offset, int laps, int beats, params BflyBloom[] stops)
        {
            this.species=species; this.span=span; this.offset=offset;
            this.laps=laps; this.beats=beats; this.stops=stops;
        }
    }

    // Draw in depth order. Per bloom: x, y, facing in degrees, percentage
    // of interval spent nectaring, then approximate height of the next arc.
    static readonly BflyPath[] BflyMeadow = {
        new BflyPath("bfly2", 97, 2.48, 11, 2342,
            new BflyBloom(2233,2600,  34,30,190), new BflyBloom(2448,2710, -25,14,205),
            new BflyBloom(3110,2820,  37,19,244), new BflyBloom(3616,2904, 138,29,260),
            new BflyBloom(3250,2850,-153,11,189), new BflyBloom(2876,2874,-142,26,194)),
        new BflyPath("bfly1", 119, 5.46, 9, 2023,
            new BflyBloom(4698,3076,  23,23,305), new BflyBloom(5236,3294,-134,22,224),
            new BflyBloom(4950,3162, 144,11,291), new BflyBloom(4465,3501,-131,31,214),
            new BflyBloom(4248,3406,-145,21,405), new BflyBloom(4020,2930,  51,18,355)),
        new BflyPath("bfly1", 114, .62, 10, 2127,
            new BflyBloom(1816,3532,  42,18,269), new BflyBloom(2106,3808, -36,12,194),
            new BflyBloom(3056,3989, 146,27,178), new BflyBloom(2348,3978,-151,17,303),
            new BflyBloom(2144,3716, 153,20,203), new BflyBloom(1755,3732, -41,32,188)),
        new BflyPath("bfly3", 101, 4.12, 10, 2593,
            new BflyBloom(4026,3816, -54,28,218), new BflyBloom(4094,3153,  47,18,312),
            new BflyBloom(4136,3360, 146,11,276), new BflyBloom(3796,3339, 121,24,222),
            new BflyBloom(3914,3896, 166,17,217), new BflyBloom(4260,3992,-127,35,196)),
        new BflyPath("bfly0", 159, .905, 8, 1619,
            new BflyBloom(3942,3890, -27,20,387), new BflyBloom(4372,3462,  42,22,362),
            new BflyBloom(4730,3896,-139,16,246), new BflyBloom(4293,3923,-123,29,459),
            new BflyBloom(4012,3410, 150,12,368), new BflyBloom(3860,3951,  49,27,263)),
        new BflyPath("bfly0", 193, 5.42, 8, 1751,
            new BflyBloom(386,4057, -39,27,267), new BflyBloom(762,3874,  27,13,238),
            new BflyBloom(1130,3980, -44,22,295), new BflyBloom(1745,4084, -33,24,374),
            new BflyBloom(2210,3878, 142,13,329), new BflyBloom(1472,3998, 153,19,227),
            new BflyBloom(865,4180,-133,31,315))
    };

    static double BflyTurn(double from, double to, double blend)
    {
        double d=to-from;
        return from+Math.Atan2(Math.Sin(d),Math.Cos(d))*Smooth(blend);
    }

    // A quadratic fillet keeps both position and velocity continuous where a
    // route curves round the dog's silhouette. Painting space is twice native.
    static double FlightFloor(double x,double edge,double margin) {
        double u=x-edge;
        if(u>=margin)return x;
        if(u<=-margin)return edge;
        return edge+(u+margin)*(u+margin)/(4*margin);
    }
    static double OverDog(double x,double y,Pup p,double size) {
        // Lift before the shoulders rise. Keep the lane open until the paws
        // have settled, including the raised tail and ear overshoot.
        double rising=p.response==2?DogPulse(p.standTime,1.42,4.24,15.89,19.62):0;
        double head=DogPulse(p.elapsed,.33,1.96,10.5,13.85);
        double side=Smooth((x-3740)/575);
        double roof=3025-.64*size-454*rising-78*head+1180*side;
        return -FlightFloor(-y,-roof,108);
    }

    public struct Visit {
        public double x,y,weight,contact;
    }
    public static Visit EarVisit(Pup puppy) {
        double d=puppy.elapsed;
        // Each caller leaves its own flower route and returns to it after takeoff.
        double influence=DogPulse(d,-5.95,-2.5,2.37,5.90);
        double approach=1-DogEase(d,-2.68,0);
        double depart=DogEase(d,.71,2.98);
        double side=puppy.visitor==1?-1:1;
        double offset=puppy.visitor*.74;
        double x=puppy.EarX + side*(approach*(-460+59*Math.Sin(d*4+offset)) + depart*(455+60*Math.Sin(d*4.3-offset)));
        double y=puppy.EarY - approach*(210+85*Math.Cos(d*3.9+offset))-depart*(301+54*Math.Sin(d*4.7-offset));
        // Finish vertically, feet first. Clear the ear before banking away.
        y-=124*Math.Sin(Math.PI*approach)+166*Math.Sin(Math.PI*depart);
        // Leave room for a full downstroke above the ear. Only fold and sink
        // through the last half-wingspan during the final landing phase.
        y-=57*DogPulse(d,-1.19,-.56,-.34,0)+46*DogPulse(d,.71,1.08,1.18,1.84);
        return new Visit{x=x,y=y,weight=influence,contact=DogPulse(d,-.32,0,.71,1.11)};
    }
    public static string CallerSpecies(Pup p) {return BflyMeadow[p.visitor].species;}
    private void Butterflies(double seconds,Pup pup,bool front)
    {
        double a=(seconds%300.0)*Tau/300;
        Visit v=EarVisit(pup);
        for(int i=0;i<BflyMeadow.Length;++i)
        {
            bool visitor=i==pup.visitor && v.weight>0;
            // Draw each insect once. It passes in front only near the ear.
            if(front!=(visitor && pup.elapsed>=-2.68 && pup.elapsed<=2.98))continue;
            BflyPath path=BflyMeadow[i];
            double seed=i*2.39996+.58;
            int count=path.stops.Length;
            // Slow drift changes travel and dwell times between visits. All oscillators
            // have an integral number of cycles per 300 s, including the wing timer.
            double progress=path.offset+path.laps*count*a/Tau+
                .123*Math.Sin(7*a+seed)+.036*Math.Sin(19*a-seed);
            int j=(int)Math.Floor(progress);
            BflyBloom start=path.stops[j%count], end=path.stops[(j+1)%count];
            double fraction=progress-j;
            double f=Math.Max(0,(fraction-start.rest)/(1-start.rest));
            double travel=Smooth(f);
            double arc=Math.Sin(.5*Tau*travel);
            double flying=Smooth(f/.082)*Smooth((1-f)/.112);
            double beat=path.beats*a+seed+1.86*Math.Sin(71*a+seed)+.6*Math.Sin(133*a-seed);
            double rush=(162+7*i)*a+seed+1.06*Math.Sin(29*a+seed);
            double sway=(77+i*5)*a-seed+.54*Math.Cos(17*a+seed);
            double dx=end.x-start.x, dy=end.y-start.y;
            double ground=start.y+dy*travel;
            double size=path.span*(.8+.000118*(ground-2540)+.044*arc*Math.Cos(sway));
            // Independent excursions in depth, with short checks and sideslips.
            double height=arc*(start.lift*(.87+.19*Math.Sin(13*a-seed))+
                51*Math.Cos(sway)+26*Math.Sin(rush)+10*Math.Cos(2*rush+seed));
            double x=start.x+dx*travel+arc*(112*Math.Sin(31*a+seed)+
                79*Math.Sin(sway)+23*Math.Cos(rush)+12*Math.Cos(3*sway-seed));
            double course=Math.Atan2(dy,dx);
            double heading=BflyTurn(course,start.heading,1-f/.23)+
                BflyTurn(course,end.heading,(f-.77)/.23)-course+
                flying*(.49*Math.Cos(sway)+.19*Math.Sin(rush));
            double bank=flying*(.215*Math.Sin(sway)+.105*Math.Sin(rush)-
                .25*Math.Cos(heading)*Math.Cos(.5*Tau*f));
            double glide=Smooth((Math.Cos(191*a+seed+.77*Math.Sin(31*a-seed))-.63)/.32)*arc;
            double stroke=Math.Sin(beat+.11*Math.Cos(beat));
            double air=(.51+.48*stroke)*(1-glide)+.335*glide;
            // Fold at rest, occasionally fanning slowly over the same flower.
            double rest=.825+.105*Math.Cos(121*a+seed)-.32*Smooth((Math.Cos(69*a-seed)-.67)/.31);
            double pose=rest+(air-rest)*flying;
            double y=ground-height-size*(.049+.023*flying*stroke*(1-glide));
            // A soft contact shadow fades quickly on takeoff. Tall irises are above
            // the meadow and only receive a small shadow directly on their petals.
            double close=1-Smooth(height/(size*1.24));
            // Routes are on distinct sides of the animal. Even the outside
            // wingtip clears the muzzle, paws, back and tail, not just the ear.
            double x0=x,y0=y;
            if(i==0)y=OverDog(x,y,pup,size);
            else if(i==2)y=FlightFloor(y,3200+(475+.68*size)*Smooth((x-1920)/360),89);
            else if(i==5)x=-FlightFloor(-x,-(2270-.68*size),91);
            else x=FlightFloor(x,3714+.68*size,112);
            double detour=Math.Abs(x-x0)+Math.Abs(y-y0);
            close*=1-Smooth(detour/27);
            pose+=(air-pose)*Smooth(detour/48);
            if(visitor){
                double d=pup.elapsed;
                size+=((i==0?139:i==3?146:151)-size)*v.weight;
                double alight=.71+.078*Math.Cos(d*11.1);
                double wing=.505+.475*Math.Sin(beat);
                pose+=(wing+(alight-wing)*v.contact-pose)*v.weight;
                double desiredAngle=-.23+pup.tilt+pup.ear;
                bank+=(desiredAngle*v.contact+.14*Math.Sin(4.9*d)*(1-v.contact)-bank)*v.weight;
                // Thorax is 5% of the wing span above the feet.
                double cross=i==0?v.weight:Smooth((v.weight-.26)/.74);
                x+=(v.x+size*.050*Math.Sin(bank)-x)*cross;
                y+=(v.y-size*.050*Math.Cos(bank)-y)*v.weight;
                // Never interpolate directly through the head when the caller
                // changes lanes. Descend only after reaching the ear's vertical.
                double cleared=DogPulse(d,-3.18,-2.35,2.58,3.22);
                double above=OverDog(Math.Min(3740,x),y,pup,size);
                y+=(above-y)*(1-cleared)*Smooth(v.weight/.26);
                close*=1-Smooth(Math.Abs(above-y0)/45);
                close*=1-v.weight;
                double aim=i==1?Math.PI-.26:.26;
                double yawTravel=6+12*Math.Asin(Math.Sin(heading))/Math.PI;
                double turn=v.weight;
                double goal=i==1?-1:1;
                double flip=Math.Cos(heading)<0?-1:1;
                double target=6+12*Math.Asin(Math.Sin(aim))/Math.PI;
                // Pass the end-on pose before changing the sign of the projected wing span.
                if(flip!=goal){
                    double narrow=yawTravel<6?0:12;
                    yawTravel=turn<.5?yawTravel+(narrow-yawTravel)*Smooth(2*turn)
                                       :narrow+(target-narrow)*Smooth(2*turn-1);
                    if(turn>=.5)flip=goal;
                } else yawTravel+=(target-yawTravel)*turn;
                heading=(flip<0?Math.PI:0)+flip*(yawTravel-6)*Math.PI/12;
                if(v.contact>0)
                    Sprite("bflyshade",pup.EarX,pup.EarY+4,64,19,.52*v.contact,desiredAngle,.5,.5);
            }
            double face=Math.Cos(heading)<0?-1:1;
            double yawValue=6+12*Math.Asin(Math.Sin(heading))/Math.PI;
            int yaw=Math.Min(11,Math.Max(0,(int)yawValue));
            if(close>0)
            {
                double radius=size*(.54+.40*flying+.33*(1-close));
                Sprite("bflyshade",x-height*.32,ground+2,radius,radius*.41,
                    .48*close,-.09,.5,.5);
            }
            double frame=16*pose;
            int flap=Math.Min(15,(int)frame);
            layer=12;dogValue=(float)(frame-flap);wingSide=(float)(yawValue-yaw);
            Sprite(path.species,x,y,face*size,size,1,bank,.5,.5,flap/17.0,yaw/13.0,1.0/17,1.0/13);
            layer=0;wingSide=0;
        }
    }
}
