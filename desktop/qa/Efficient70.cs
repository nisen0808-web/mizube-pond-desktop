// Compile with @Build.rsp /define:PROBE49 /target:exe /main:Renderer
// /out:obj\Efficient70.exe src\*.cs obj\UniformTiles.cs qa\Efficient70.cs
// No window. The default path needs no GPU. --gpu requires hardware tiling.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    static void Require70(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);}
    Renderer(bool nativePlan){nativeTiles=nativePlan;}
    sealed partial class TileScene {
        internal void CheckPlan70(){
            Require70(Plan(null),"tile plan");
            int count=0,aliases=0;
            foreach(var slot in order){
                var t=slot.image;
                var id=slot.file.Substring(0,slot.file.Length-4);
                var crop=plans[id];
                Require70(t.crop && t.w==crop.Cols*crop.Width && t.h==crop.Rows*crop.Height &&
                    slot.bytes==4L*crop.Cols*crop.W*crop.Rows*crop.H,"GPU shape and full decoder budget "+id);
                var hints=UniformTiles.Lookup(slot.file,t.w,t.h);
                if(hints==null)continue;
                t.count=(t.w+127)/128*((t.h+127)/128);
                PlanUniform(t,hints);
                aliases+=t.saved;
            }
            LoadFirst(delegate(Decoded d,bool first){
                var t=images[d.id];
                Require70(first && d.plan==plans[d.id] && d.data.Width==t.w && d.data.Height==t.h,"verified crop "+d.id);
                count++;
            },null);
            Require70(count==6 && aliases>0 && reserved==0 && active.Count==0,"crop coverage, aliases and clean drain");
            Console.WriteLine("PASS RC70 six cropped tiled sheets, source reservations, verified uniform aliases="+aliases);
        }
    }
    static string Frame70(Renderer r,double t){
        r.Draw(t,t,false);
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(r.Capture()));
    }
    static void Gpu70(){
        string first,water,small;
        const double dt=1.0/120;
        using(var reference=new Renderer(IP.Zero,7680,2160,true,null,false)){
            Require70(!reference.Pooled,"ordinary control");
            reference.forceLayers64=true;
            first=Frame70(reference,6);
            for(int i=4;i>0;i--)reference.clock64.Next(25-i*dt,25-i*dt,false);
            Frame70(reference,25);
            water=Frame70(reference,25+dt);
            Require70(reference.hits64==1,"ordinary water reuse");
            reference.Resize(3840,1080);
            small=Frame70(reference,65.2);
        }
        using(var r=new Renderer(IP.Zero,7680,2160,true,null,true)){
            Require70(r.Pooled && r.nativeTiles && r.croppedCells.Count==6,"efficient native tiling");
            r.forceLayers64=true;
            Require70(Frame70(r,6)==first,"layered train");
            for(int i=4;i>0;i--)r.clock64.Next(25-i*dt,25-i*dt,false);
            Frame70(r,25);
            Require70(Frame70(r,25+dt)==water && r.hits64==1 && r.water64!=Nil,"layered water");
            for(int cycle=0;cycle<3;cycle++){
                r.Park();
                Require70(r.Parked && r.Pooled && r.skyView==Nil && r.nextSkyView==Nil &&
                    r.water64==Nil && r.plate64==Nil && r.readback==Nil && !r.PoolLoading,"idle GPU release");
                Require70(r.PrimeWindowDecode(),"prime");
                if(cycle==0)r.CancelWindowDecode();
                var clock=Stopwatch.StartNew();
                while(!r.Refill()){
                    Require70(r.Pooled && clock.Elapsed.TotalSeconds<45,"refill timeout");
                    Thread.Sleep(1);
                }
                Require70(Frame70(r,6)==first && r.croppedCells.Count==6,"restored crop and sky");
            }
            r.Resize(3840,1080);
            Require70(!r.Pooled && !r.nativeTiles && r.croppedCells.Count==6 &&
                Frame70(r,65.2)==small,"full mip fallback");
            r.Resize(7680,2160);
            Require70(!r.Pooled && Frame70(r,6)==first,"full chains retained");
        }
        Console.WriteLine("PASS RC70 offscreen tiled efficient bank, train, water, 3 parks/refills, resize and return");
    }
    public static void Main(string[] args){
        EfficientGraphics=true;
        var files=new List<string>();
        foreach(string id in plans.Keys)files.Add(id+".png");
        using(var scene=new TileScene(new Renderer(true),files))scene.CheckPlan70();
        if(Array.IndexOf(args,"--gpu")>=0)Gpu70();
    }
}
