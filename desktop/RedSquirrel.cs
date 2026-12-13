// Offline fur renderer. Compile /unsafe /optimize+ /r:System.Drawing.dll RedSquirrel.cs
// Parametric articulated volumes in animal space. Z points towards the viewer.
// All positions, normals, depth tests and strand roots are evaluated in 3D.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
struct V {
    public double x,y,z;
    public V(double x,double y,double z=0){this.x=x;this.y=y;this.z=z;}
    public static V operator+(V a,V b){return new V(a.x+b.x,a.y+b.y,a.z+b.z);}
    public static V operator-(V a,V b){return new V(a.x-b.x,a.y-b.y,a.z-b.z);}
    public static V operator*(V a,double k){return new V(a.x*k,a.y*k,a.z*k);}
    public static V Mix(V a,V b,double t){return a+(b-a)*t;}
    public V around(double angle){return new V(x*Math.Cos(angle)-z*Math.Sin(angle),y,z*Math.Cos(angle)+x*Math.Sin(angle));}
    public V lean(double r){return new V(x*Math.Cos(r)-y*Math.Sin(r),y*Math.Cos(r)+x*Math.Sin(r),z);}
    public V unit(){return this*(1/Math.Sqrt(.00001+x*x+y*y+z*z));}
    public static V Cross(V a,V b){return new V(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
}
class RedSquirrel {
    const int W=304,H=176, S=4, X=W*S,Y=H*S;
    const double k=S*.5, pi=Math.PI;
    int[] color=new int[X*Y];float[] depth=new float[X*Y];
    static readonly V russet=new V(179,87,32), burnt=new V(135,63,24), cream=new V(249,225,177),
        toe=new V(151,71,28), black=new V(34,19,18), shine=new V(255,255,248);
    uint seed=4477885;
    double rng(){seed^=seed<<13; seed^=seed>>17;seed^=seed<<5;return seed*(1.0/4294967296.0);}
    static double sat(double t){return t<0?0:t>1?1:t;}
    static double ss(double l,double h,double t){double f=sat((t-l)/(h-l));return f*f*(3-2*f);}
    static double wave(double t){return Math.Sin(pi*t);}
    static int b8(double a){return (int)(a<0?0:a>255?255:a);}
    static int rgb(V c){return (b8(c.x)<<16)+(b8(c.y)<<8)+b8(c.z);}
    // Slightly elevated orthographic camera, so the toes separate in depth.
    static V view(V p){return new V((p.x+304)*k,(324-.995*p.y+.095*p.z)*k,p.z+.095*p.y+550);}
    void mark(V p,V q,double r,double end,V color0,V color1){
        p=view(p);q=view(q);V d=q-p;
        int n=Math.Max(1,(int)(Math.Max(Math.Abs(d.x),Math.Abs(d.y))/Math.Max(1,r*k*.32)) +1);
        for(int i=0;i<=n;++i){
            double t=i/(double)n;V c=p+d*t;double rad=Math.Max(.55,k*(r+(end-r)*t));
            int packed=rgb(V.Mix(color0,color1,t));
            for(int y=Math.Max(0,(int)(c.y-rad+.5));y<=Math.Min(Y-1,c.y+rad);++y){
                double z2=rad*rad-(y-c.y)*(y-c.y);if(z2<=0)continue;
                double dx=Math.Sqrt(z2);
                int last=Math.Min(X-1,(int)(c.x+dx));
                for(int x=Math.Max(0,(int)(c.x-dx+1));x<=last;x++){
                    int loc=y*X+x;
                    if(depth[loc]<=c.z){depth[loc]=(float)c.z;color[loc]=packed;}
                }
            }
        }
    }
    static V light(V c,V n,double y){
        double f=.46+.60*sat(.27-.31*n.x+.81*n.y+.43*n.z)+.13*n.z;
        double rim=Math.Pow(sat(n.y*.89-n.x*.37+.08),3.3);
        f*=.68+.32*ss(-1,65,y);
        return c*f+new V(73,57,39)*rim;
    }
    // Dense roots follow a low discrepancy spherical sequence. Tangential comb
    // direction runs from the muzzle to the neck, then back along the body.
    void oval(V at,V size,double angle,double pitch,V coat,int kind=0,double tuft=0){
        int n=(int)(1.24*(size.x*size.y+size.z*(size.x+size.y))+23);
        if(kind>=6)n*=2;
        double phase=rng()*6.28;
        for(int i=0;i<n;++i){
            double v=1-(2.0*i+1)/n, a=phase+i*2.39996323,s=Math.Sqrt(1-v*v);
            double u=s*Math.Cos(a),w=s*Math.Sin(a);
            V p=at+new V(u*size.x,v*size.y,w*size.z).lean(pitch).around(angle);
            V normal=new V(u/size.x,v/size.y,w/size.z).unit().lean(pitch).around(angle);
            double noise=rng(),noise2=rng(),noise3=rng();
            if(normal.z<-.35)continue;
            V col=coat;
            if(kind==1)col=V.Mix(coat,cream,1-ss(-.46,-.32,v-.14*u+.12*Math.Cos(w*3)+.06*noise));
            if(kind==2)col=V.Mix(coat,cream,1-ss(-.32,-.20,v+.025*Math.Cos(5*w)-.06*u));
            if(kind==3)col=V.Mix(coat,new V(223,114,62),ss(.47,.90,u)*(1-ss(.48,.82,Math.Abs(v))));
            if(kind==4)col=V.Mix(cream,burnt,ss(.05,.68,v));
            if(kind==5)col=V.Mix(coat,new V(222,141,69),ss(-.25,.82,v));
            if(kind>=6){
                if(kind==6)col=V.Mix(new V(59,31,17),new V(13,10,11),ss(-.79,.19,v));
                mark(p,p,.98,.98,col,col); continue;
            }
            V c=light(col,normal,p.y)*(.84+.28*noise);
            double length=tuft*(.52+.66*noise2);
            V axis=new V(-1.0-.24*v,-.4+.4*noise3,w*.15).lean(pitch).around(angle);
            if(kind==3)axis=new V(-.15,1,w*.14).around(angle);
            V tip=p+(axis+normal*.58)*length;
            mark(p,tip,1.95,.47,c*.85,c*1.10);
        }
    }
    void limb(V p,V q,double ra,double rb,V tone){
        V v=(q-p).unit();V n=V.Cross(v,new V(.01,.01,1)).unit(),b=V.Cross(v,n).unit();
        for(int j=0;j<65;j++){
            double theta=j*2*pi/65;
            V dir=n*Math.Cos(theta)+b*Math.Sin(theta);
            V c=light(tone,dir,(p.y+q.y)*.5)*(.82+.29*rng());
            mark(p+dir*ra,q+dir*rb,1.6,1,c,c*1.12);
        }
        mark(p,q,.90*ra,.83*rb,tone*.85,tone);
    }
    static V bez(V a,V b,V c,V d,double u){
        double v=1-u;return a*(v*v*v)+b*(3*v*v*u)+c*(3*v*u*u)+d*(u*u*u);
    }
    V anchor;double hip,body,face,travel,idle,pivot,push;
    bool left;
    double yaw(double t){return pi*(left?1-t:t);}
    // A tail supported by a moving centreline. Rotation and lateral flick reach
    // the tip after the base. Its cross section stays circular through a turn.
    V spine(double u){
        V p=u<.54?bez(new V(),new V(-96,-7),new V(-69,81),new V(-35,126),u/.54):
                    bez(new V(-35,126),new V(15,202),new V(-27,247),new V(-117,186),(u-.54)/.46);
        double delay=ss(.00,1,u),r=yaw(ss(.12+delay*.17,.88+delay*.12,pivot));
        double flex=3.55*idle-.68*u;
        double flick=ss(.02,.26,idle)*(1-ss(.64,.998,idle));
        double bend=(.20*wave(flex)+.054*wave(1.8*flex))*flick;
        double sweep=(left?-1:1)*(.35*wave(pivot)*u+.17*wave(flex+.3)*flick);
        double flow=push*(.32+.23*wave(2*travel-u*.46));
        p=p.lean(u*(bend+flow-.14*wave(pivot)));
        p.z+=29*u*wave(r/pi)*Math.Cos(pi*u*.8);
        return anchor+p.around(r+sweep);
    }
    void brush(){
        const int N=152;
        for(int i=0;i<N;i++){
            double u=(i+.5)/N;
            V mid=spine(u),t=(spine(u+.001)-spine(u-.001)).unit();
            // Follow the tail, rather than the camera, to keep roots registered
            // across the rear view where the tangent points towards the lens.
            double phase=yaw(ss(.12+.17*ss(0,1,u),.88+.12*ss(0,1,u),pivot));
            V x=V.Cross(t,new V(0,0,1).around(phase)).unit(),y=V.Cross(x,t).unit();
            double size=8+17*ss(0,.32,u)+5*ss(.57,.83,u)-29*ss(.79,1.002,u);
            for(int j=0;j<96;j++){
                double angle=2*pi*(j+.25*rng())/96;
                V dir=x*Math.Cos(angle)+y*Math.Sin(angle);
                double sh=2*rng()-1,n=rng(),l=rng();
                V root=mid+dir*(size+1.6*sh);
                double hair=(12+23*n)*(1-.45*ss(.92,1,u));
                V end=root+t*hair+dir*(4+6*l+2*sh)*(1-.70*ss(.86,1,u));
                V col=V.Mix(new V(78,36,20),new V(192,90,28),sat(u+.06+.32*dir.y));
                double glint=ss(.63,.97,sat(-.90*dir.x+.69*dir.y+.4*ss(.84,1,u)));
                col=V.Mix(col,new V(255,230,166),glint);
                V lit=light(col,dir,root.y)*(.74+.48*l);
                mark(root,end,2.4,.23,lit*.8,lit*1.28);
            }
        }
    }
    V jaw;double pitch;
    V skull(double x,double y,double z){return jaw+new V(x,y,z).lean(pitch).around(face);}
    void head(){
        for(int s=-1;s<=1;s+=2){
            V ear=skull(-16+s*3,33,s*21);
            oval(ear,new V(10,18,7),face,pitch+.15,russet,3,4);
            oval(skull(-14+s*3,32,s*26),new V(5,12,4),face,pitch+.12,new V(83,33,25),0,1.5);
            for(int j=0;j<6;++j){
                V a=skull(-16+rng()*5,43,s*21);
                mark(a,skull(-24+rng()*7,49+rng()*9,s*22),1.8,.24,burnt,new V(234,151,63));
            }
        }
        oval(jaw,new V(37,32,30),face,pitch,russet,2,3.1);
        oval(skull(25,-6,0),new V(24,18,21),face,pitch,russet,2,2.7);
        oval(skull(36,-14,0),new V(13,10,15),face,pitch,cream,0,2.4);
        for(int s=-1;s<=1;s+=2){
            oval(skull(9,6,s*28),new V(12,11,5),face,pitch-.15,cream,0,1.5);
            oval(skull(10,6,s*30),new V(9.6,9.2,6.7),face,pitch,black,6);
            V eye=skull(10,6,s*30);
            V dir=(new V(.44,.52,1)+new V(.34,0,s*.25).around(face)).unit();
            if(Math.Cos(face)*s>-.33){
                V rim=eye+dir*7;
                mark(rim,rim,2.43,2.43,shine,shine);
                V small=rim+new V(-3,-7,-.3);
                mark(small,small,.92,.92,cream,cream);
            }
            for(int j=0;j<4;++j){
                V start=skull(32+j,-10-j*2,s*16);
                mark(start,skull(69-j*6,-13-j*6,s*(39+j)),.57,.12,burnt,cream);
            }
            mark(skull(48,-11,0),skull(35,-16,s*16),.95,.7,black,black);
        }
        oval(skull(49,-8,0),new V(4,3.4,6),face,pitch,black,7);
        mark(skull(52,-7,1),skull(52,-7,2),.98,.8,cream,cream);
    }
    void pose(int frame){
        if(frame<=192)pivot=frame/192.0;
        else if(frame<=257)travel=(frame-193)/64.0;
        else idle=(frame-258)/108.0;
        push=Math.Pow(Math.Max(0,wave(travel)),1.65);
        double sitting=wave(pivot);
        double perk=wave(idle)*wave(2*idle);
        hip=yaw(ss(.12,.88,pivot));
        body=yaw(ss(.052,.82,pivot));
        face=yaw(ss(0,.726,pivot))+.18*perk;
        double up=9*sitting+2.5*perk;
        pitch=-.29-.15*push+.12*perk+.12*sitting;
        anchor=new V(-60,29+up+4*push,0).around(hip);
        brush();
        oval(new V(-14,56+up,0).around(hip),new V(57,53,47),hip,.30,russet,1,4.1);
        V front=new V(33+7*push,78+up-8*push,0).around(body);
        oval(front,new V(56,41,37),body,.40-.34*push,russet,1,4.1);
        V neck=front+new V(31,19+up,0).around(body);
        oval(neck,new V(33,35,32),body,.44,russet,1,4.1);
        jaw=neck+new V(34,26-14*push+4*perk,0).around(face);
        for(int s=-1;s<=1;s+=2){
            double step=ss(.025,.50,s<0?pivot:pivot-.425);
            double lifted=wave(step);
            double foot=yaw(step);
            V thigh=new V(-22-10*push,44+up,s*33).around(hip);
            V ankle=new V(-27-26*push,10+lifted*15+push*(7+5*s),s*30).around(foot);
            limb(thigh,ankle,20,8,burnt);
            oval(thigh,new V(32,39,19),hip,-.61,russet,5,3.3);
            V heel=ankle+new V(50,0,0).around(foot);
            limb(ankle,heel,6,4,toe);
            for(int j=-1;j<=1;++j){
                V end=heel+new V(15-j*j*4,-6,j*5).around(foot);
                mark(heel,end,3.2,1.3,new V(221,127,51),toe);
                mark(end,end+new V(3,-1,0).around(foot),1.3,.5,black,black);
            }
            V shoulder=front+new V(5,9,s*26).around(body);
            V elbow=front+new V(11,-16-12*push,s*30).around(body);
            V hand=front+new V(62+15*push,-12-push*(39+9*s),s*13).around(body);
            limb(shoulder,elbow,13,9,russet);
            oval(elbow,new V(11,10,10),body,.4,russet,0,1.8);
            limb(elbow,hand,9,5,russet);
            oval(hand,new V(9,6,5),body,.17,toe,0,1.4);
            for(int j=-1;j<=1;++j)
                mark(hand+new V(4,1,j*2.7).around(body),hand+new V(11-j*j,4-5*push,j*3.2).around(body),1.9,.65,russet,black);
        }
        head();
    }
    void bake(int index,int[] page,int start,int width) {
        pose(index);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int a=0,r=0,g=0,b=0;
            for(int j=0;j<S;j++)for(int i=0;i<S;i++){
                int u=(y*S+j)*X+x*S+i;
                if(depth[u]==0)continue;
                int c=color[u];a++;r+=c>>16;g+=(c>>8)&255;b+=c&255;
            }
            if(a>0)page[start+y*width+x]=((a*255/(S*S))<<24)+((r/a)<<16)+((g/a)<<8)+(b/a);
        }
    }
    static void Main(string[] args){
        bool sheet=args.Length>0;
        int[] examples={0,32,64,82,96,118,144,166,192,210,237,249,280,302,319,344};
        int cols=sheet?4:16,rows=sheet?4:23;
        for(int side=0;side< (sheet?1:2);side++){
        int[] atlas=new int[cols*W*rows*H];
        Parallel.For(0,sheet?examples.Length:367,new ParallelOptions{MaxDegreeOfParallelism=6},i=>{
            new RedSquirrel{left=side!=0}.bake(sheet?examples[i]:i,atlas,i%cols*W+i/cols*H*W*cols,W*cols);
        });
        using(var bmp=new Bitmap(cols*W,rows*H,PixelFormat.Format32bppArgb)){
            var bits=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            System.Runtime.InteropServices.Marshal.Copy(atlas,0,bits.Scan0,atlas.Length);
            bmp.UnlockBits(bits);
            bmp.Save(sheet?"qa/sq25.png":"assets/branch25"+side+".png",ImageFormat.Png);
        }
        }
    }
}
