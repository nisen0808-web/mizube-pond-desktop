using System;
using System.Collections.Generic;
public sealed partial class Renderer {
    const double Tau=2*Math.PI;
    double t;
    HashSet<string> seen=new HashSet<string>();
    void Sprite(string id, double x, double y, double w, double h) {
        if(id!="desk27room"||x!=12920||y!=944)throw new Exception("study");
    }
    void Atlas25(string id,double x,double y,double w,double h,double angle,double u,double v,double frame,int cols,int rows) {
        if(frame<0||frame>=cols*rows-1||double.IsNaN(frame))throw new Exception("frame");
        bool desk=id=="desk27type"&&x==12948&&y==944;
        bool wife=id=="house25east"&&x==13456&&y==852;
        bool boy=id=="house25down"&&x==13284&&y==1372;
        if(!(desk||wife||boy)||!seen.Add(id))throw new Exception("extra occupant at "+t);
    }
    static void Main(){new Renderer().Test();}
    void Test(){
        int together=0,limit=0,study=0,wife=0,boy=0;
        for(int i=0;i<36000;i++){
            seen.Clear();t=i/120.0;House(t);
            if(!seen.Contains("desk27type"))throw new Exception("desk empty");
            study++;
            if(seen.Contains("house25east"))wife++;
            if(seen.Contains("house25down"))boy++;
            if(seen.Count==3)together++;
            if(t==5.0&&seen.Count!=3)throw new Exception("preview missing");
            limit=Math.Max(limit,seen.Count);
        }
        if(wife==0||boy==0||together==0||limit!=3)throw new Exception("tracks");
        Console.WriteLine("PASS 300 s / 120 Hz. Desk submissions={0}, wife={1}, boy={2}, all 3 tracks active={3}, max occupants={4}",study,wife,boy,together,limit);
    }
}
