using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
public sealed unsafe partial class Renderer
{
    struct Bug {
        public double x,y,r;
        public string name;
    }
    delegate void Clear(IntPtr context,IntPtr rt,float* colour);
    bool inspectFront;
    readonly Bug[] insects=new Bug[16];
    int bugs=0;
    public static int Main(string[] args){
        try {
            int hz=args.Length>0?int.Parse(args[0]):6;
            double span=args.Length>1?double.Parse(args[1]):900, start=args.Length>2?double.Parse(args[2]):0;
            using(var r=new Renderer(IntPtr.Zero,960,704)){
                return r.Verify(hz,span,start);
            }
        } catch(Exception ex){
            Console.Error.WriteLine(ex); return 2;
        }
    }
    int Verify(int hz,double span,double start) {
        var clock=Stopwatch.StartNew();
        Console.WriteLine("GPU software={0}, 7680x2160 cropped to 960x704",Software);
        var clear=Method<Clear>(context,50);
        float* bg=stackalloc float[4];for(int k=0;k<4;k++)bg[k]=0;
        float* vp=stackalloc float[6];vp[0]=-1024;vp[1]=-1216;vp[2]=7680;vp[3]=2160;vp[4]=0;vp[5]=1;
        Method<Viewport>(context,44)(context,1,vp);
        scaleX=scaleY=1;lod=0;
        byte[] data=new byte[width*height*4];
        int total=(int)Math.Round(hz*span);
        int failures=0,near=0, intentional=0,most=0,landing=0,perched=0,leaving=0;
        double earliest=10,latest=-10;
        int[] checkedPixel=new int[width*height];
        double peakTime=0, furthest=0;
        long samplePixels=0, touched=0, valid=0;
        using(var csv=new StreamWriter("overlap.csv")){
            csv.WriteLine("seconds,ordinaryPixels,frontIllegal,frontEarPixels,nearestSprite,x7680,y7680,dx,dy,elapsed");
            for(int idx=0;idx<total;++idx){
                double seconds=idx/(double)hz+start;
                double t=Math.Round((seconds%300+300)%300,9)%300;
                double meadow=Math.Round((seconds%MeadowPeriod+MeadowPeriod)%MeadowPeriod,9)%MeadowPeriod;
                var p=SchnauzerAt(meadow);
                phase=(float)(Tau*(t/30%1));wind=(float)(seconds/1800);
                clear(context,rt,bg);
                bugs=0;
                Schnauzer(p);
                inspectFront=false;
                Butterflies(t,p,false);
                inspectFront=true;
                Butterflies(t,p,true);
                if(bugs!=6)throw new Exception("Missing or doubled butterfly: "+bugs);
                bool nearDog=false;
                for(int i=0;i<bugs;i++){
                    Bug z=insects[i];
                    if(z.x+z.r>2220&&z.x-z.r<3810&&z.y+z.r>2480&&z.y-z.r<3680)nearDog=true;
                }
                if(nearDog)near++;
                Capture(data);
                int ordinary=0, front=0, allowed=0, cx=0, cy=0, strength=0;
                if(idx%hz==0) {
                    int coatPixels=0;
                    for(int j=0;j<data.Length;j+=4) if(data[j]>50)coatPixels++;
                    if(coatPixels<20000)throw new Exception("No dog in crop: "+coatPixels);
                }
                for(int i=0;i<bugs;i++){
                    Bug z=insects[i];int minX=Math.Max(0,(int)((z.x-z.r)*.5)-1025), minY=Math.Max(0,(int)((z.y-z.r)*.5)-1217);
                    int maxX=Math.Min(width,(int)((z.x+z.r)*.5)-1022),maxY=Math.Min(height,(int)((z.y+z.r)*.5)-1214);
                    if(maxX<=minX||maxY<=minY)continue;
                    for(int y=minY;y<maxY;y++){
                        int j=(minX+y*width)*4;
                        for(int x=minX;x<maxX;x++,j+=4) {
                            if(data[j+1]<12&&data[j+2]<12)continue;
                            samplePixels++;
                            if(data[j]<12)continue;
                            // If rectangles overlap, count a pixel just once.
                            if(checkedPixel[j/4]==idx+1)continue;
                            checkedPixel[j/4]=idx+1;
                            int px=x+1024, py=y+1216;
                            if(data[j+2]>=12)ordinary++;
                            if(data[j+1]>=12){
                                double dx=px+.5-.5*p.EarX,dy=py+.5-.5*p.EarY;
                                double radius=Math.Sqrt(dx*dx+dy*dy);
                                earliest=Math.Min(earliest,p.elapsed);latest=Math.Max(latest,p.elapsed);
                                bool ear=EarVisit(p).contact>0 && radius<=32;
                                if(ear){allowed++;furthest=Math.Max(furthest,radius);}
                                else front++;
                                if(ear&&data[j+2]<12)continue;
                            }
                            int power=data[j]*Math.Max(data[j+2],data[j+1]);
                            if(power>strength){cx=px;cy=py;strength=power;}
                        }
                    }
                }
                if(allowed>0){
                    intentional++;valid+=allowed;
                    if(p.perched)perched++;else if(p.elapsed<0)landing++;else leaving++;
                }
                int count=ordinary+front;
                if(count>0) {
                    failures++; touched+=count;
                    if(count>most){most=count;peakTime=seconds;}
                    string closest="?";double best=1e10,bx=0,by=0;
                    for(int i=0;i<bugs;i++){
                        Bug z=insects[i];
                        double d=Math.Abs(cx-z.x/2)+Math.Abs(cy-z.y/2);
                        if(d<best){closest=z.name;best=d;bx=z.x*.5;by=z.y*.5;}
                    }
                    csv.WriteLine("{0:F6},{1},{2},{3},{4},{5},{6},{7:F1},{8:F1},{9:F4}",seconds,ordinary,front,allowed,closest,cx,cy,bx,by,p.elapsed);
                    if(failures<=4)Console.WriteLine("Overlap at t={0:F4}s: {1}+{2} px, closest {3} @ ({4:F1},{5:F1}), hit ({6},{7})",seconds,ordinary,front,closest,bx,by,cx,cy);
                }
                if((idx+1)%(hz*150)==0)Console.WriteLine("Elapsed {0:F1}s, frame={1}/{2}, issues={3}",clock.Elapsed.TotalSeconds,idx+1,total,failures);
            }
        }
        Console.WriteLine("Ear contact range {0:F4} to {1:F4} s, alighting={2}, fully perched={3}, lifting off={4}",earliest,latest,landing,perched,leaving);
        Console.WriteLine("Sampled {0} frames @ {1}Hz from t={2:F3}, {3} near dog, {4} butterfly pixels, intentional ear only {5} frames {6} pixels max radius {7:F2} px",total,hz,start,near,samplePixels,intentional,valid,furthest);
        Console.WriteLine("{0}: {1} overlapping frames, {2} pixels, peak {3} at t={4:F5}, elapsed {5:F1}s",failures>0?"FAIL":"PASS",failures,touched,most,peakTime,clock.Elapsed.TotalSeconds);
        if(span>=900 && (samplePixels==0 || intentional==0))throw new Exception("No valid butterfly detections");
        return failures>0?1:0;
    }
}
