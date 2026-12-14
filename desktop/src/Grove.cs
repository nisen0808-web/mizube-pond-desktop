using System;

// All tracks use the original painting space (15360 by 4320).
// Pose atlases hold the hand-registered features, never a stretched screen capture.
public sealed partial class Renderer
{
    const double GroveTau = 2 * Math.PI;

    static double GroveUnit(double a)
    {
        return a < 0 ? 0 : a > 1 ? 1 : a;
    }

    static double GroveEase(double a)
    {
        a = GroveUnit(a);
        return a * a * (3 - 2 * a);
    }

    static double GroveBell(double t, double center, double width)
    {
        double x = (t - center) / width;
        if (x <= -1 || x >= 1) return 0;
        return .5 + .5 * Math.Cos(Math.PI * x);
    }

    // Each part has its own rhythm and remains continuous across the five-minute seam.
    // Phase modulation changes the time spent at rest on successive trips.
    private void Grove(double seconds)
    {
        double cycle = seconds / 300.0;
        double a = cycle * GroveTau;
        GroveSwallows(a);
        House(seconds);
        double flutter = seconds * (256.0 * 9 / 300) + 3.2 * Math.Sin(7 * a) + 1.7 * Math.Sin(17 * a);
        GroveCurtain("gup", flutter, 13599, 938, 124, 80);
        GroveCurtain("gdown", flutter, 13304, 1476, 66, 150);

        GroveSquirrel(seconds);
        GroveLeaves(a);
        double q = 8 * cycle + .069 * Math.Sin(2 * a) - .018 * Math.Sin(5 * a);
        GrovePerch((q - Math.Floor(q)) * 32);
    }

    // Centre and orbit radii in painting pixels,
    // phase offset, orbits, number of wing cycles, glide bursts, facing of original art.
    static readonly double[,] GroveFlight = {
        { 8660,410,553,101, .35,25,1092, 57, 1 },
        { 8760,251,733, 93,2.68,21,1027, 51,-1 },
        { 9270,361,491, 63, .76,31,1177, 69, 1 },
        { 9180,177,683, 57,-.29,22,1098, 46, 1 },
        { 8870,523,286, 42,2.88,24,1042, 63,-1 },
        { 9325,475,422, 51, .44,23,1236, 58, 1 }
    };
    static readonly int[] GroveOrder = { 4, 5, 2, 3, 0, 1 };

    // The padding within a cell affects its sampled extent, never the stride
    // to its neighbour. Curtain 255 loops to zero; leaf 14 holds at the end.
    float groveU,groveV,groveMix;
    int PairCells(double frame,int cols,int rows,bool loop)
    {
        int count=cols*rows;
        int whole=(int)Math.Floor(frame), i=whole%count;
        int next=i+1<count ? i+1 : loop ? 0 : i;
        groveU=(float)(next%cols-i%cols)/cols;
        groveV=(float)(next/cols-i/cols)/rows;
        groveMix=(float)(frame-whole);
        return i;
    }
    void GrovePair(string id,double frame,double x,double y,int w,int h,
                   int cols,int rows,double du,double dv,bool loop)
    {
        int i=PairCells(frame,cols,rows,loop);
        Sprite(id,x,y,w,h,1,0,0,0,(i%cols)/(double)cols+du,(i/cols)/(double)rows+dv,
               1.0/cols-2*du,1.0/rows-2*dv);
    }

    void GroveCurtain(string id, double frame, double x, double y, int w, int h)
    {
        layer=21;
        GrovePair(id,frame,x,y,w,h,16,16,2.0/(w+4)/16,2.0/(h+4)/16,true);
        layer=0;
    }

    static readonly int[,] GroveHanging = {
        {0,400,443,620}, {456,390,657,660}, {3730,719,724,431}, {4360,333,1160,654},
        {5555,30,720,506}, {6259,0,761,635}, {7135,0,1015,455}
    };
    static readonly string[] GroveGroups = { "gcan0", "gcan1", "gcan2", "gcan3", "gcan4", "gcan5", "gcan6" };

    void GroveLeaves(double a)
    {
        layer=5;
        for (int i = 0; i < 7; ++i)
        {
            int x = GroveHanging[i,0], y = GroveHanging[i,1], w = GroveHanging[i,2], h = GroveHanging[i,3];
            double delay = (x + w * .5) * (.26 * GroveTau / 15360);
            double gust = .63 + .37 * Math.Sin(a * 19 - delay - 1.13);
            double wave = .41 * Math.Sin(a * 29 - delay - 1.44) +
                          .32 * Math.Sin(a * 47 - delay * 2.1 + .314 * i) +
                          .19 * Math.Sin(a * 67 - delay * 4.4 - .44 * i) +
                          .08 * Math.Sin(a * 113 - .44 * i);
            double f = 14 * GroveUnit(.5 + .67 * gust * wave);
            double du = 2.0 / (((w + 1) / 2 + 4) * 5);
            double dv = 2.0 / (((h + 1) / 2 + 4) * 3);
            GrovePair(GroveGroups[i],f,x,y,w,h,5,3,du,dv,false);
        }
        layer=0;
    }

    static readonly double[] GroveHopTimes =
        { 0, .35, .87, 1.46, 2.04, 2.63, 3.24, 3.88, 4.59, 11.5, 12.34, 12.91, 13.49, 14.08, 14.67, 15.28, 16.01, 32 };
    static readonly int[] GroveHopPos =
        { 0, 0, 77, 177, 284, 390, 505, 608, 658, 658, 602, 505, 394, 282, 178, 73, 0, 0 };
    static readonly int[] GroveBranchX = { 0, 68, 159, 260, 366, 485, 584, 658 };
    static readonly int[] GroveBranchY = { 0, -4, -2, 9, 27, 53, 72, 81 };

    static double GroveFlap(double t)
    {
        if (t <= 0 || t >= 1) return 0;
        return Math.Pow(Math.Sin(Math.PI * t), .82) * (.65 + .35 * Math.Cos(GroveTau * (1.8 * t - .1)));
    }
}
