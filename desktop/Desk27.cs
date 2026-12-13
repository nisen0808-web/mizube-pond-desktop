// Bake the articulated writer for the west bedroom. C#5, Windows .NET Framework.
// csc /nologo /optimize+ /platform:x64 /r:System.Drawing.dll Desk27.cs
// Desk27.exe
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using P=System.Drawing.PointF;
class Desk27 {
    const int SS=3;
    static Graphics g;
    const int ink=0x302934,hair=0x282430,skin=0xe5ae80,bright=0xffdb9f,
              shade=0x9f5e4b,cloth=0x346074,fold=0x233c52,rim=0x76a9ae;
    static Dictionary<int,SolidBrush> colors=new Dictionary<int,SolidBrush>();
    static SolidBrush B(int rgb) {
        SolidBrush b;
        if(!colors.TryGetValue(rgb,out b)) colors[rgb]=b=new SolidBrush(Color.FromArgb(unchecked((int)0xff000000)|rgb));
        return b;
    }
    static P[] Points(float[] a){
        P[] p=new P[a.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new P(a[i*2],a[i*2+1]);
        return p;
    }
    static void F(int c,params float[] a){g.FillPolygon(B(c),Points(a));}
    static void L(int c,float w,params float[] a){
        using(Pen p=new Pen(B(c),w)){
            p.StartCap=p.EndCap=LineCap.Round;
            p.LineJoin=LineJoin.Round;
            g.DrawLines(p,Points(a));
        }
    }
    static void O(int c,float x,float y,float rx,float ry){g.FillEllipse(B(c),x-rx,y-ry,2*rx,2*ry);}
    static void Bone(int c,float ax,float ay,float bx,float by,float a,float b){
        float x=bx-ax,y=by-ay;
        float inv=1f/(float)Math.Sqrt(x*x+y*y);
        float nx=-y*inv,ny=x*inv;
        F(c,ax+nx*a,ay+ny*a,bx+nx*b,by+ny*b,bx-nx*b,by-ny*b,ax-nx*a,ay-ny*a);
        O(c,ax,ay,a,a);O(c,bx,by,b,b);
    }
    static float S(double a){return (float)Math.Sin(a);}
    static float Ease(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));}
    static float Hold(double t,double a,double b,double c,double d){return Ease((t-a)/(b-a))*Ease((d-t)/(d-c));}
    static void Room(){
        F(ink,315,530,337,531,338,537,335,537,334,534,317,534);
        L(ink,2.4f,323,534,323,548);
        L(0x745640,.8f,324,534,324,548);
        F(0x292d3c,302,546,305,529,309,524,322,523,336,523,337,532,310,531,307,546);
        F(0x52586a,305,538,306,529,310,526,325,525,319,529,309,529);
        F(ink,332,532,335,499,340,495,344,495,342,532);
        L(0x805336,3.1f,334,532,336.5f,504,338,498,341,496);
        L(0xffc68b,.7f,332.5f,532,335,503,337,498,340,496);
        F(fold,321,517,337,515,336,528,320,527);
        F(0x21202d,292,518,321,517,321,524,319,525,319,545,316,545,316,525,292,526);
        F(0x714331,292,519,320.4f,518,320.4f,523,318.6f,524,318.6f,546,316.9f,546,316.9f,523,292,525);
        F(0xe8ac68,292,518,318,516.8f,321,519.2f,292,520.4f);
        L(0xf2b36c,.85f,317,525,317,546);
        // Angled display, charcoal bezel and the sunlit edge of the stand.
        F(0x253042,291.8f,486,295,485,306,488,306.7f,509,304,509.8f,294,507);
        L(0x19202d,2.4f,300,507,300.6f,517);
        L(0x737782,.8f,301,510,301.35f,516);
        F(0x272334,295,516.8f,301,515.9f,306,517,304,518,294,518.4f);
        L(0xb5b4ae,.7f,296,517.8f,305,517.4f);
        F(0x161b2b,294.5f,485.5f,305.5f,488.2f,306.5f,509.5f,295.5f,507.5f);
        F(0x306481,295.8f,487.1f,304.2f,489.1f,305,507.4f,296.5f,506.2f);
        F(0x78bad0,295.8f,487.1f,304.2f,489.1f,304.5f,496.2f,296.2f,501.3f);
        L(0xc9fcfc,.79f,297,489,304,490.5f);
        for(int j=0;j<6;j++){
            float y=491.4f+j*2.15f;
            L(j==3?0xffda82:0xc1edf2,.79f,297.7f,y,302+(j*7)%3,y+.83f);
        }
        L(0xb1d5d9,.66f,305.6f,488.4f,306.3f,508.4f);
        O(0x91ffff,304.3f,508.4f,.42f,.36f);
        F(0x282838,304,515.7f,317,515,320,517.9f,306,518.65f);
        for(int i=0;i<7;i++)L(0xa4b7bd,.69f,305.2f+1.92f*i,516.3f-.097f*i,306.3f+1.92f*i,516.1f-.097f*i);
        L(0x797882,.55f,306,518,319,517.2f);
    }
    static void Head(float x,float y,float pitch,float blink,float gaze){
        GraphicsState saved=g.Save();
        g.TranslateTransform(x,y); g.RotateTransform(-pitch);
        O(ink,.3f,-1,8.55f,8.5f);
        F(ink,-7.9f,-2.5f,-7.45f,.45f,-9.05f,2.47f,-7.62f,3.2f,-6.65f,7.41f,-5.79f,8.1f,-.41f,7.5f,3.2f,3.9f,5,-2,1,-6,-5,-6);
        F(skin,-7.3f,-3,-6.95f,.58f,-8.41f,2.4f,-7.08f,2.89f,-6.13f,7.17f,-5.5f,7.54f,-1,6.91f,4,3,4,-2,1,-5,-5,-5);
        F(bright,-7.32f,-3,-6.95f,.58f,-8.39f,2.43f,-7.04f,2.9f,-6.07f,7.1f,-4.83f,7.1f,-5,5,-2.45f,1.8f,-4.5f,-3);
        F(hair,-8,-3,-9.2f,-5.7f,-7.3f,-5.4f,-8,-8,-5.6f,-7.6f,-2.6f,-9.65f,.3f,-9,
             3,-10.1f,2.67f,-8.57f,6.21f,-8.6f,7.8f,-6.15f,9.32f,-4.87f,8.1f,-4.3f,9.21f,-1.8f,
             7.45f,3.6f,5.4f,6.9f,4.86f,5.4f,3.61f,6.74f,2,3.8f,.4f,1.37f,-.3f,-1.9f,-2.21f,-.51f,-2.76f,-3.5f,-5,-1.65f,-4.88f,-3.85f,-7.02f,-2.2f);
        F(0x60463f,-8.15f,-5.87f,-5.8f,-7.22f,-2.55f,-8.45f,.7f,-8.39f,-2.05f,-7.05f,-1.41f,-7,-4,-5.61f,-3.62f,-6.72f,-6.13f,-5.42f);
        L(0xc2885a,.72f,-8.49f,-5.84f,-6,-7.48f,-3,-8.68f);
        L(0x483944,.83f,1.24f,-6.95f,4,-6.62f,6.46f,-4.65f);
        L(0x563b38,.76f,-6.45f,-1.33f,-4.93f,-1.65f,-3.86f,-1.51f);
        O(shade,1.6f,2,1.85f,2.23f); O(skin,1.56f,1.79f,1.45f,1.93f);
        L(0xaa6349,.65f,1.22f,1.38f,2.13f,1.12f,1.74f,2.4f);
        L(ink,.6f,-6.3f,.37f+.58f*blink,-4.33f,.33f+.6f*blink);
        O(0x2e2633,-5.67f,.93f+.49f*gaze,.62f,.86f*(1-blink)+.04f);
        L(0x263246,.66f,-8.42f,-.21f,-7.78f,2.25f,-5.7f,2.45f,-4.37f,2,-3.95f,.05f,1.45f,.25f);
        L(0x332b39,.72f,-8.35f,-.38f,-4.28f,-.28f); L(0xb1eeeb,.74f,-7.59f,.17f,-7.2f,1.52f);
        L(0x864435,.58f,-6.68f,4.86f,-5.11f,4.93f);
        L(0xc88e67,.56f,-5.53f,6.86f,-3.76f,6.77f,-1.8f,5.49f);
        g.Restore(saved);
    }
    static void Arm(bool near,float sx,float sy,float active,double q,float rest){
        // Two-bone IK, with the elbow tucked to the lower of two intersections.
        float shift=near?0:1;
        sx-=4.5f*shift;sy-=1.1f*shift;
        float pulse=S(q*27+(near?-.8:2.25)+.42*S(5*q)+.24*S(11*q));
        float wx=(near?317.1f:312.65f)+1.31f*S(4*q+shift)*active+1.4f*rest;
        float wy=(near?514.34f:513.46f)-active*(.83f-.82f*pulse);
        float dx=wx-sx,dy=wy-sy;
        float d=(float)Math.Sqrt(dx*dx+dy*dy);
        float h=d*.5f+(15*15-13*13)/(2*d);
        float reach=(float)Math.Sqrt(Math.Max(0,15*15-h*h));
        float ex=sx+(dx*h+dy*reach)/d,ey=sy+(dy*h-dx*reach)/d;
        Bone(ink,ex,ey,wx,wy,3.57f,2.06f);
        Bone(near?skin:shade,ex,ey,wx,wy,3.06f,1.57f);
        L(near?bright:skin,1.13f,ex-1,ey-2.11f,wx,wy-1.09f);
        float mx=wx-2.95f,my=wy-.31f;
        Bone(ink,wx,wy,mx,my,1.88f,2.14f);
        Bone(near?skin:0xbd795d,wx,wy,mx,my,1.47f,1.62f);
        for(int i=0;i<3;i++){
            float phase=S(q*(27+(i==1?1:0))+(near?-.8:2.25)+i*1.92+.42*S(5*q)+.24*S(11*q));
            float bend=active*(.5f+.5f*phase);
            float tipx=mx-3.7f+i*1.36f-bend*.26f;
            float ty=(near?516.36f:515.64f)-active*(2.16f-2.05f*bend);
            float ky=Math.Min(ty-1.06f,my-.68f)+.22f*i;
            float knuckle=tipx+.51f+.44f*(1-bend);
            L(ink,1.56f,mx,my,knuckle,ky,tipx,ty);
            L(near?(i==2?skin:bright):0xdeaa76,.98f,mx,my,knuckle,ky,tipx,ty);
        }
        L(near?bright:skin,.92f,wx+.8f,wy-.96f,mx,my-1.15f,mx-2.54f,my-.63f);
        float cx=ex-.9f,cy=ey;
        Bone(ink,sx,sy,cx,cy,5.46f,4.11f);
        Bone(near?cloth:fold,sx,sy,cx,cy,4.98f,3.6f);
        F(fold,sx+1,sy-3,sx+4,sy-1,sx+4.73f,sy+2,cx+3,cy+1,cx+.62f,cy+2,sx+2,sy+3);
        if(near){
            L(rim,1.31f,sx-4.31f,sy+1,sx-3.9f,sy-1.6f,sx-2,sy-3.78f,sx+.5f,sy-4.06f);
            L(0x62919a,.78f,sx-3.83f,sy+4,cx-3.09f,cy-1);
            L(fold,.79f,cx-2,cy-2.1f,cx+1,cy-3.2f,cx-.3f,cy-2.15f);
            L(ink,1.78f,cx-3.35f,cy-2.15f,cx-3.92f,cy+2.42f);
            L(0xedc995,1.23f,cx-3.43f,cy-2.06f,cx-3.9f,cy+2.34f);
        }
    }
    static void Paint(double t){
        double q=t*Math.PI*2/10.8;
        float read=Hold(t,3.92,4.87,6.53,7.53);
        float peek=Hold(t,1,1.52,2.04,2.78)+Hold(t,7.9,8.24,8.47,9.17);
        float active=(1-Hold(t,3.78,4.27,6.48,7.05))*(1-Hold(t,8.84,9.17,9.45,9.78));
        float blink=Hold(t,2.44,2.53,2.56,2.69)+Hold(t,5.08,5.17,5.2,5.34)+Hold(t,9.28,9.37,9.42,9.52);
        float breathe=S(3*q+.32*S(q));
        float sx=328.9f+3.09f*read-1.19f*peek+.51f*S(2*q)+.27f*breathe;
        float sy=502.33f+1.12f*peek-1.35f*read+.49f*breathe+.23f*S(5*q);
        float hx=sx-4.15f+.85f*read+.4f*S(4*q+.15);
        float hy=sy-11.15f+.93f*peek-.62f*read+.25f*S(8*q);
        Arm(false,sx,sy,active,q,read);
        Bone(ink,sx-2,sy,hx+1,hy+4,4.87f,4);
        Bone(shade,sx-2,sy,hx+1,hy+4,4.31f,3.61f);
        F(ink,sx-3,sy-4,sx+4,sy-3,sx+7.9f,sy+1,337,516,337.35f,527,320,527,sx-9,sy+9,sx-8,sy+2);
        F(cloth,sx-2,sy-3.1f,sx+4,sy-2.36f,sx+7.39f,sy+1.25f,336.3f,516,336.8f,527,320.8f,527,sx-8.32f,sy+9,sx-7.13f,sy+2);
        F(fold,sx+2,sy-2,sx+6.8f,sy+1.32f,336,517,334,525,327,525,sx+2,sy+8);
        F(0xf5d698,sx-6,sy-2,sx-3,sy-2,sx-5.7f,sy+6,sx-7.82f,sy+10,sx-7.2f,sy+2);
        F(rim,sx-3,sy-4,sx+.6f,sy-5.7f,sx+3.36f,sy-3.6f,sx+1.3f,sy-2,sx-4,sy+2,sx-3,sy-1.3f,sx-5,sy-2.16f);
        Head(hx,hy,7.2f+15.6f*peek-8.4f*read+2.4f*S(5*q+.61),blink,peek);
        Arm(true,sx,sy,active,q,read);
    }
    static void Render(Bitmap output,int cols,int rows,int x,int y,bool actor) {
        int w=output.Width/cols,h=output.Height/rows;
        using(Bitmap tile=new Bitmap(w*SS,h*SS,PixelFormat.Format32bppPArgb))
        using(Graphics dst=Graphics.FromImage(output))
        using(Graphics draw=Graphics.FromImage(tile)){
            g=draw;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(2*SS,2*SS);
            g.TranslateTransform(-x,-y);
            dst.InterpolationMode=InterpolationMode.HighQualityBicubic;
            dst.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(GraphicsPath cut=new GraphicsPath()){
                cut.AddPolygon(new P[]{new P(302,448),new P(339,448),new P(339,519.5f),
                     new P(292,521.6f),new P(291.7f,504),new P(297,479)});
                if(!actor){
                    for(int i=0;i<4;i++){
                        float a=new float[]{291,304,318,330}[i]+1.55f;
                        float b=new float[]{304,318,330,340}[i]-1.45f;
                        cut.AddPolygon(new P[]{new P(a,528-i*.5f),new P(b,527.5f-i*.5f),new P(b,546),new P(a,546)});
                    }
                }
                g.SetClip(cut);
            }
            for(int i=0;i<cols*rows;i++){
                g.Clear(Color.Transparent);
                if(actor) Paint(i==cols*rows-1?0:10.8*i/(cols*rows-1));
                else Room();
                dst.DrawImage(tile,new Rectangle(i%cols*w,i/cols*h,w,h));
            }
        }
    }
    public static void Main(){
        using(Bitmap back=new Bitmap(128,160,PixelFormat.Format32bppPArgb))
        using(Bitmap type=new Bitmap(36*96,36*112,PixelFormat.Format32bppPArgb)){
            Render(back,1,1,284,472,false);
            Render(type,36,36,298,472,true);
            back.Save("assets/desk27room.png",ImageFormat.Png);
            type.Save("assets/desk27type.png",ImageFormat.Png);
        }
        foreach(SolidBrush b in colors.Values)b.Dispose();
    }
}
