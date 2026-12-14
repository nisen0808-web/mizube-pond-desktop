using System;
public sealed partial class Renderer {
    // One 16x16 sheet per profile. The soil contact is 53 texels down each 64px cell.
    // Footfalls and pivots are baked into the sheet: the soil never moves in world space.
    private void FieldWorker(string id, double x, double soil, double size, double cycle) {
        // The sheet loops, including the last column of its last row.
        double frame=(cycle-Math.Floor(cycle))*256;
        int cell=PairCells(frame,16,16,true);
        layer=21;
        Sprite(id, x, soil, size, size, 1, 0, .5, 53.0 / 64.0,
               (cell & 15) / 16.0, (cell >> 4) / 16.0, 1.0 / 16.0, 1.0 / 16.0);
        layer=0;
    }

    private void Field(double seconds) {
        // All frequencies are integral over five minutes. Phase modulation changes
        // the length of each pause without reversing the direction of the gait.
        double t = seconds / 300.0;
        double a = Math.PI * 2 * t;
        double breeze = .064 * Math.Sin(7 * a);
        FieldWorker("field2", 4740, 1598,  76, 27*t + .380 + .108*Math.Sin(5*a) + breeze);
        FieldWorker("field0", 3970, 1651, 114, 23*t + .061 + .108*Math.Sin(3*a) + breeze);
        FieldWorker("field1", 4170, 1651, 106, 19*t + .185 + .108*Math.Sin(4*a) + breeze);
    }
}
