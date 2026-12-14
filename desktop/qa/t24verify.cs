using System;
public sealed partial class Renderer {
 float dogValue; int layer;
 double tx,ty,shellAngle,flag;
 int interpolated;
 void Atlas25(string id,double x,double y,double w,double h,double rotation,double px,double py,double index,int cols,int rows,double alpha){
  if((id!="akoi0" && id!="akoi1") || index<0 || index>48 || cols!=7 || rows!=7 ||
     px!=.5 || py!=.5 || alpha<0 || alpha>1) throw new Exception("koi atlas bounds");
  if(index!=Math.Floor(index))interpolated++;
 }
 void Sprite(string id,double x,double y,double width,double height,double alpha=1,double angle=0,double pivotX=0,double pivotY=0,double u=0,double v=0,double uw=1,double vh=1){
 if (id=="awshell" && layer==17) {tx=x;ty=y;shellAngle=angle;flag=alpha;if(Math.Abs(width)!=346 || height!=88) throw new Exception("distortion");}
 }
 static void Main(){
 Renderer r = new Renderer();
 SwimPose old=SwimAt(-1/240.0);
 double minX=1e6,maxX=-1e6,minY=1e6,maxY=-1e6,maxV=0,minV=1e6,maxVert=0, maxStep=0,maxAlpha=0;
 int reversals=0,count=0;
 for(int i=0;i<72000;i++){
 double t=i/240.0;
 SwimPose p=SwimAt(t);
 if(old.dir!=p.dir){reversals++; if(p.show+old.show>0)throw new Exception("flip");}
 if(p.show>.001){
 r.Aquatic(t);
 if(r.tx!=p.x||r.ty!=p.y||r.flag!=p.show ||r.shellAngle!=p.tilt||r.dogValue!=0||r.layer!=0) throw new Exception("registration");
 count++; minX=Math.Min(minX,p.x);maxX=Math.Max(maxX,p.x);minY=Math.Min(minY,p.y);maxY=Math.Max(maxY,p.y);
 double v=(old.x-p.x)*p.dir*240, u=Math.Abs(old.y-p.y)*240;
 minV=Math.Min(minV,v);maxV=Math.Max(maxV,v);maxVert=Math.Max(maxVert,u);maxStep=Math.Max(maxStep, Math.Sqrt(v*v+u*u)/480);
 if(v<0)throw new Exception("backslide");
 }
 maxAlpha=Math.Max(maxAlpha,Math.Abs(old.show-p.show));
 SwimPose copy=SwimAt(t+300);
 if(Math.Abs(copy.x-p.x)>1e-6||Math.Abs(copy.y-p.y)>1e-6||Math.Abs(copy.tilt-p.tilt)>1e-6||Math.Abs(Math.Sin(copy.phase)-Math.Sin(p.phase))>1e-6)throw new Exception("cycle");
 old=p;
 }
 if(r.interpolated<100000)throw new Exception("koi motion quantized");
 Console.WriteLine("PASS {0} blended koi poses",r.interpolated);
 Console.WriteLine("PASS 72000 steps 240Hz, {0} visible, {1} hidden turns. Center min/max XY {2:F2}..{3:F2} {4:F2}..{5:F2}, forward V {6:F2}..{7:F2} and vertical peak {8:F2} scene units/s. Max native step {9:F3} px, alpha step {10:F4}", count,reversals,minX,maxX,minY,maxY,minV,maxV,maxVert,maxStep,maxAlpha);
 }
}
