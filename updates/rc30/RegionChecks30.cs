using System;
using System.Drawing;
using System.Collections.Generic;

// Each fake handle has its own mutable contents, just like an HRGN.
// Successful copies replace the old shape. A failed copy leaves stale data.
class RegionInputs30 : WindowInputs {
    protected static int created,deleted,copies,hits,peak;
    protected static int failCopy,emptyCopy;
    protected static bool failCreate,failHit;
    protected static Action reenter;
    protected static Rectangle[][] shapes;
    static Dictionary<IntPtr,Rectangle[]> handles=new Dictionary<IntPtr,Rectangle[]>();
    protected static IntPtr NewRegion30(int l,int t,int r,int b){
        if(failCreate)return Z;
        IntPtr id=new IntPtr(++created);
        handles.Add(id,null);
        peak=Math.Max(peak,handles.Count);
        return id;
    }
    protected static int CopyRegion30(IntPtr h,IntPtr dest){
        copies++;
        int index=(int)h-1;
        if(!handles.ContainsKey(dest))throw new Exception("invalid region destination");
        if((int)h==failCopy)return 0;
        if((int)h==emptyCopy)return 1;
        var pieces=shapes==null?new[]{windows[index].shape}:shapes[index];
        handles[dest]=pieces;
        if(reenter!=null){var f=reenter;reenter=null;f();}
        return pieces.Length==1?2:3;
    }
    protected static bool IntersectsRegion30(IntPtr region,ref RC query){
        hits++;
        if(failHit)throw new InvalidOperationException("injected region exception");
        var q=Rectangle.FromLTRB(query.l,query.t,query.r,query.b);
        foreach(var rect in handles[region])if(rect.IntersectsWith(q))return true;
        return false;
    }
    protected static bool DeleteRegion30(IntPtr h){
        if(!handles.Remove(h))throw new Exception("double free");
        deleted++;
        return true;
    }
}

sealed partial class Compare29 {
    static Rectangle R(int x,int y,int w,int h){return new Rectangle(x,y,w,h);}
    static int Query(Scan scan,Rectangle area,bool apps,bool early){
        bool mostly,any;
        bool full=scan(Root,area,apps,early,out mostly,out any);
        return (full?1:0)|(mostly?2:0)|(any?4:0);
    }
    static void HolesAndLifetime(){
        var outer=R(Work.Left-30,Work.Top-20,Work.Width+60,Work.Height+40);
        var left=R(0,0,30,outer.Height);
        var right=R(outer.Width-30,0,30,outer.Height);
        var gap=new[]{left,right};
        var dot=new[]{left,right,R(30,20,1,1)};
        var w=Make(outer,0);w.region=3;
        windows=new[]{w};shapes=new[]{gap};
        Check(Read(Old,true,true)==4,"legacy false pause not reproduced");
        int initial=created;
        Check(Read(New,true,true)==0 && Read(New,true,false)==0,"gap or tangent");
        Check(created==initial+2 && deleted==created,"scratch on hole");
        shapes[0]=dot;
        Check(Read(New,true,true)==4 && Read(New,true,false)==4,"one pixel");
        shapes[0]=gap;
        windows[0].frame=R(Work.Left-1,Work.Top-1,Work.Width+2,Work.Height+2);
        Check(Read(New,true,true)==0,"DWM clipped frame is not region origin");
        windows[0].flags=32;
        Check(Read(New,true,true)==0,"failed DWM still respects actual region");
        windows[0]=w;
        initial=created;
        Check(Query(New,outer,true,false)==4,"whole complex shape");
        Check(Read(New,false,false)==0,"no app check");
        foreach(int style in new[]{Tool,Transparent,NoActivate}){
            windows[0].style=style;Check(Read(New,true,true)==0,"excluded style");
        }
        windows[0].style=0x00400000;
        Check(Read(New,true,true)==4,"mirrored fallback");
        windows[0].style=Layered;
        foreach(int f in new[]{1,2,8,16,64,128,256}){
            windows[0].flags=f;Check(Read(New,true,true)==0,"hidden, own PID or alpha zero");
        }
        Check(created==initial,"fast path allocated");
        windows[0]=w;failCreate=true;
        Check(Read(New,true,true)==4,"allocation fallback");
        failCreate=false;emptyCopy=1;
        Check(Read(New,true,true)==0,"became empty");
        emptyCopy=0;failCopy=1;
        Check(Read(New,true,true)==4,"copy fallback");
        failCopy=0;
        windows=new[]{w,w};shapes=new[]{gap,dot};
        int oldCopies=copies;initial=created;
        Check(Read(New,true,true)==4 && created==initial+1 && copies==oldCopies+2,"one scratch for two apps");
        shapes[1]=gap;failCopy=2;int checkedAt=hits;
        Check(Read(New,true,true)==4 && hits==checkedAt+1,"copy failure reused stale data");failCopy=0;
        windows=new[]{w};shapes=new[]{gap};
        reenter=delegate{
            shapes[0]=dot;
            try{Check(Read(New,true,true)==4,"nested dot");}
            finally{shapes[0]=gap;}
        };
        Check(Read(New,true,true)==0 && peak==2,"nested query corrupted region");
        failHit=true;
        try{Read(New,true,true);throw new Exception("fault injection missed");}
        catch(InvalidOperationException e){Check(e.Message=="injected region exception","unexpected exception");}
        finally{failHit=false;}
        Check(created==deleted,"leak on exceptional return");
        // Clear the app check only if the actual screen region is empty,
        // including after the rectangle fragmentation limit has been hit.
        windows=new W[258];shapes=new Rectangle[258][];
        for(int i=0;i<256;i++)windows[i]=Make(R(Work.Left+1+i*2,Work.Top,1,Work.Height),Tool);
        windows[256]=windows[257]=w;
        shapes[256]=shapes[257]=gap;
        Check(Read(New,true,false)==0,"hole after fragment limit");
        shapes[257]=dot;Check(Read(New,true,true)==4,"one pixel after fragment limit");
        windows=new[]{w,Make(Work,Tool)};shapes=new[]{gap,gap};
        Check(Read(New,true,true)==1,"continue to full coverage behind empty region");
        Check(created==deleted,"scratch count mismatch");
        Console.WriteLine("PASS RC30 gap reproduced and fixed, one pixel, fragment cap, reentry, copy failure, cleanup");
    }
    static void Oracle(){
        // The reference decides visibility by enumerating integer pixels,
        // independently of the scanner's coordinate and bounds operations.
        var rng=new Random(301218);
        int changed=0,positive=0;
        for(int i=0;i<20000;i++){
            int x=rng.Next(-30000,2000),y=rng.Next(-18000,2000);
            var w=Make(R(x,y,40,30),i%2==0?0:Layered);
            w.frame.Inflate(-rng.Next(0,6),-rng.Next(0,6));w.region=3;
            var p=R(rng.Next(0,8),rng.Next(0,16),rng.Next(1,11),rng.Next(1,14));
            var q=R(rng.Next(23,31),rng.Next(0,16),rng.Next(1,10),rng.Next(1,14));
            w.shape=Rectangle.Union(p,q);
            var area=R(x+rng.Next(-5,42),y+rng.Next(-5,32),rng.Next(1,14),rng.Next(1,12));
            bool seen=false;
            for(int u=area.Left;!seen && u<area.Right;u++)
                for(int v=area.Top;v<area.Bottom;v++)
                    if(w.frame.Contains(u,v) && (p.Contains(u-x,v-y)||q.Contains(u-x,v-y))){seen=true;break;}
            windows=new[]{w};shapes=new[]{new[]{p,q}};
            int prev=Query(Old,area,true,true);
            int actual=Query(New,area,true,true);
            Check(actual==(seen?4:0) && Query(New,area,true,false)==actual,"pixel mismatch "+i);
            if(prev!=actual){Check(prev==4 && !seen,"lost real pixel");changed++;}
            if(seen)positive++;
        }
        Check(positive>0 && changed>0 && created==deleted,"insufficient coverage");
        Console.WriteLine("PASS RC30 pixel oracle layouts=20000 visible={0} oldFalsePauses={1} newMismatches=0 allocated={2} freed={3}",positive,changed,created,deleted);
    }
    static void Main(){
        Common30();
        HolesAndLifetime();
        Oracle();
    }
}
