// From desktop after the normal build:
// csc @Build.rsp /target:exe /main:Renderer /out:obj\Reload67.exe src\*.cs obj\UniformTiles.cs qa\Reload67.cs
// No desktop attachment, user preferences, or hardware device required.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;

public sealed unsafe partial class Renderer {
    static void Require67(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static readonly Assembly Images67=typeof(Renderer).Assembly;

    static void ComparePlanes67(Decoded old,Decoded current){
        var a=old.data;var b=current.data;
        Require67(old.plan==current.plan && a.Width==b.Width && a.Height==b.Height,"layout "+current.id);
        for(int y=0;y<a.Height;y++){
            uint* src=(uint*)((byte*)a.Scan0+y*a.Stride);
            uint* dst=(uint*)((byte*)b.Scan0+y*b.Stride);
            for(int x=0;x<a.Width;x++)
                if(src[x]!=dst[x])throw new Exception("pixel "+current.id+" "+x+","+y);
        }
    }
    sealed class Stale67 : Assembly {
        readonly byte* p;
        readonly int size;
        internal int opens;
        internal Stale67(byte* ptr,int bytes){p=ptr;size=bytes;}
        public override Stream GetManifestResourceStream(string name){
            opens++;
            return new UnmanagedMemoryStream(p,size);
        }
    }
    static void CheckAtlas67(){
        int sheets=0,native=0;
        foreach(string id in plans.Keys){
            using(var old=new Decoded())
            using(var current=new Decoded()){
                old.Read(Images67,id+".png",true);
                current.ReadImage(Images67,id+".png",true);
                Require67(old.plan!=null,"expected atlas "+id);
                ComparePlanes67(old,current);
                if((IntPtr)typeof(Decoded).GetField("transfer",BindingFlags.Instance|BindingFlags.NonPublic)
                    .GetValue(current)!=IntPtr.Zero)native++;
                sheets++;
            }
        }
        Require67(sheets==6,"atlas count");
        // A late painted gutter must revert to the original plane. Earlier
        // rows have already been compacted when the bad pixel is reached.
        using(var pixels=new Bitmap(8,8,PixelFormat.Format32bppArgb))
        using(var png=new MemoryStream()){
            pixels.SetPixel(1,1,Color.OrangeRed);
            pixels.SetPixel(7,7,Color.DarkBlue);
            pixels.Save(png,ImageFormat.Png);
            byte[] bytes=png.ToArray();
            fixed(byte* p=bytes){
                var source=new Stale67(p,bytes.Length);
                plans.Add("changed67",new CellCrop(2,2,4,4,1,1,1,1));
                try{
                    using(var old=new Decoded())
                    using(var current=new Decoded()){
                        current.ReadImage(source,"changed67.png",true);
                        Require67(source.opens==2 && current.plan==null && current.data.Width==8,"must reopen stale image");
                        old.Read(source,"changed67.png",false);
                        ComparePlanes67(old,current);
                    }
                }finally{plans.Remove("changed67");}
            }
        }
        Console.WriteLine("PASS RC67 packed planes={0}, direct WIC={1}, original restored on late gutter mismatch",sheets,native);
    }
    static void CheckQueue67(){
        var names=new List<string>{"raillamp0.png","raillamp1.png","raillamp2.png","raillamp3.png","railpivot.png","awhead.png"};
        const long m=1024*1024;
        long[] bytes={5*m,25*m,49*m,31*m,81*m,1*m};
        int[] expected={3,2,2,1,1,1};
        for(int i=0;i<expected.Length;i++)Require67(BatchCount31(bytes,i,3)==expected[i],"sliding budget "+i);
        int owner=Thread.CurrentThread.ManagedThreadId;
        for(int workers=1;workers<=3;workers++){
            for(int limit=0;limit<=names.Count;limit++){
                int count=0;bool stopped=false;
                try{
                    LoadOrdinary67(Images67,names,bytes,false,workers,delegate{return count==limit;},delegate(Decoded image){
                        Require67(image.id+".png"==names[count] && Thread.CurrentThread.ManagedThreadId==owner,"upload order");
                        count++;
                    });
                }catch(OperationCanceledException){stopped=true;}
                Require67(count==limit && stopped==(limit<names.Count),"cancellation "+limit);
            }
        }
        bool failed=false;
        try{
            LoadOrdinary67(Images67,names,bytes,false,3,null,delegate(Decoded image){throw new InvalidOperationException("sentinel");});
        }catch(InvalidOperationException ex){failed=ex.Message=="sentinel";}
        Require67(failed,"upload failure");
        failed=false;
        names[1]="missing.png";
        try{LoadOrdinary67(Images67,names,bytes,false,3,null,delegate(Decoded image){});}
        catch(InvalidDataException ex){failed=ex.Message=="missing.png";}
        Require67(failed,"missing resource");
        names[1]="raillamp1.png";
        int retry=0;
        LoadOrdinary67(Images67,names,bytes,false,3,null,delegate(Decoded image){retry++;});
        Require67(retry==names.Count,"retry");
        Console.WriteLine("PASS RC67 ordinary sliding budget, ordered ownership, cancel at each slot, decode/upload failure and retry");
    }
    [STAThread] public static int Main(){
        try{CheckAtlas67();CheckQueue67();return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

