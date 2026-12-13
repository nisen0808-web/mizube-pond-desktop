using System;

// The masks in the two walking atlases are in screen space. The posts, door frames,
// reflected sky and railing remain still while the residents move behind them.
// Curtains and trains are drawn after this layer.
public sealed partial class Renderer
{
    struct RoomAction
    {
        public readonly string texture;
        public readonly int left, top, w, h, cols, rows;
        public readonly double[] starts;
        public RoomAction(string name,int x,int y,int width,int height,int columns,int lines,params double[] events){
            texture=name;left=x;top=y;w=width;h=height;cols=columns;rows=lines;starts=events;
        }
    }
    // Each pair is a start in seconds and the pace for that visit. Both ends
    // of a clip are fully masked by the walls, including the five-minute seam.
    // One track per family member. The left study is reserved for the seated
    // typist at all times. No wandering figure is ever drawn behind his chair.
    static readonly RoomAction[] homeLife={
        // Wife, upstairs at the right window.
        new RoomAction("house25east",6728,426,148,120,24,24,
            .85,1, 24,.98, 58.7,1.09, 88.4,.87, 139.3,1.03, 177.1,1.12, 223,.94, 277.6,.96),
        // Schoolboy, carrying a book past the ground-floor sliding door.
        new RoomAction("house25down",6642,686,180,128,24,20,
            1.36,1, 40,1, 58.2,1.06, 116.4,.92, 163.9,1.08, 180.2,1, 213.1,.97, 260.8,1.04)
    };
    private void House(double seconds)
    {
        foreach(var action in homeLife)
        {
            for(int i=0;i<action.starts.Length;i+=2)
            {
                double t=seconds-action.starts[i];
                if(t<0)break;
                double index=t*60*action.starts[i+1];
                if(index>=action.cols*action.rows-1)continue;
                Atlas25(action.texture,2*action.left,2*action.top,2*action.w,2*action.h,
                    0,0,0,index,action.cols,action.rows);
                break;
            }
        }
        // The seated typist stays behind the balcony rail and window jamb.
        // The end pose is duplicated, including hand movement, so the next
        // sample after frame 1294 always remains on this sheet.
        double q=Tau*seconds/300;
        double workday=27*seconds/300 + .021*Math.Sin(9*q) + .011*Math.Sin(17*q);
        Sprite("desk27room",12920,944,128,160);
        Atlas25("desk27type",12948,944,96,112,0,0,0,
                1295*(workday-Math.Floor(workday)),36,36);
    }
}
