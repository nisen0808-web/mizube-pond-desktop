using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Diagnostics;

// Exercise the shipping assembly, including both efficient and full layouts.
// No desktop, settings, adapter or screen saver is acquired by this CPU test.
internal static class Bc68 {
    static readonly Type T=typeof(Renderer);
    static readonly Assembly A=T.Assembly;
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
    static readonly MethodInfo decode=T.GetMethod("DecodeOrdinary67",F);
    static readonly MethodInfo encode=T.GetMethod("EncodeChain68",F);
    static readonly MethodInfo unpack=T.GetMethod("Unpack68",F);
    static object Field(object d,string key){return d.GetType().GetField(key).GetValue(d);}
    static void Check(bool value,string label){if(!value)throw new Exception(label);}
    static IDisposable Read(string id,bool crop,bool baked){
        return (IDisposable)decode.Invoke(null,new object[]{A,id+".png",crop,baked});
    }
    static void Reject(Stream stream,string id,bool crop,byte[] digest){
        object plan=((IDictionary)T.GetField("plans",F).GetValue(null))[id];
        Check(unpack.Invoke(null,new object[]{stream,A,id,crop,plan,digest})==null,"Accepted invalid "+id);
    }
    static void Damaged(){
        const string id="perch25";
        string path=Path.Combine(Path.GetDirectoryName(A.Location),"Mizube.bc7");
        byte[] stamp=null,entry=null;
        using(var index=new BinaryReader(A.GetManifestResourceStream("Mizube.bc7.index")))
        using(var data=new BinaryReader(File.OpenRead(path))){
            Check(index.ReadInt64()==data.BaseStream.Length,"Unexpected pack length");
            for(int i=0;i<12;i++){
                string name=index.ReadString();
                long offset=index.ReadInt64(),size=index.ReadInt64();
                var hash=index.ReadBytes(32);
                Check(A.GetManifestResourceInfo(name)==null && offset==data.BaseStream.Position &&
                    size>0 && size<=data.BaseStream.Length-offset && hash.Length==32,"Unexpected pair "+name);
                if(name==id+".full.bc68"){stamp=hash;entry=data.ReadBytes(checked((int)size));}
                else data.BaseStream.Position+=size;
            }
            Check(index.BaseStream.Position==index.BaseStream.Length && data.BaseStream.Position==data.BaseStream.Length,
                "Unexpected trailing bytes");
        }
        Check(entry!=null && stamp!=null,"Missing full layout");
        Reject(null,id,false,stamp);
        using(var data=new MemoryStream(entry)){
            Reject(data,id,true,stamp);
            using(var truncated=new MemoryStream(entry,0,entry.Length-1))Reject(truncated,id,false,stamp);
            stamp[0]^=1;data.Position=0;Reject(data,id,false,stamp);stamp[0]^=1;
            entry[entry.Length/2]^=1;data.Position=0;Reject(data,id,false,stamp);
        }
        using(var blocked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
        using(var d=Read(id,false,true))
            Check(Field(d,"data")!=null && Field(d,"bc68")==null,"blocked sidecar PNG fallback");
        using(var d=Read("fuji",false,true))
            Check(Field(d,"data")!=null && Field(d,"bc68")==null,"ordinary PNG fallback");
        Console.WriteLine("PASS RC70 one shared BC7 pack, 12 layouts, locked, missing, truncated, altered payload and index, PNG fallback");
    }
    // Make a non-uniform 16x16 source by expanding each reference pixel
    // into a 2x2 square. Its first child must be the standalone 8x8 image,
    // regardless of source row padding. This reference never reads a child
    // mip, so a shared stride error in the builder and loader cannot pass.
    static byte[] Grid(int repeat){
        int edge=8*repeat,pitch=edge+3;
        int[] plane=new int[pitch*edge];
        for(int y=0;y<edge;y++)for(int x=0;x<edge;x++)
            plane[y*pitch+x]=unchecked((int)0xff000000) | ((y/repeat)*31<<16) | ((x/repeat)*30<<8) | (x/repeat+y/repeat)*16;
        var pin=System.Runtime.InteropServices.GCHandle.Alloc(plane,System.Runtime.InteropServices.GCHandleType.Pinned);
        try{
            var type=encode.GetParameters()[0].ParameterType;
            object bitmap=Activator.CreateInstance(type);
            type.GetProperty("Width").SetValue(bitmap,edge,null);
            type.GetProperty("Height").SetValue(bitmap,edge,null);
            type.GetProperty("Stride").SetValue(bitmap,pitch*4,null);
            type.GetProperty("Scan0").SetValue(bitmap,pin.AddrOfPinnedObject(),null);
            return (byte[])encode.Invoke(null,new object[]{bitmap});
        }finally{pin.Free();}
    }
    static void RowPitch(){
        byte[] chain=Grid(2),reference=Grid(1);
        // 4x4 parent blocks, followed by two rows of two BC7 child blocks.
        for(int i=0;i<64;i++)Check(chain[256+i]==reference[i],"BC7 child row pitch at byte "+i);
        Console.WriteLine("PASS RC68 padded 16x16 to tight 8x8 matches independent base level across both block rows");
    }
    static void Main(){
        RowPitch();
        var baked=new Stopwatch();var runtime=new Stopwatch();
        foreach(bool crop in new[]{false,true}){
            long count=0;
            foreach(string id in new[]{"branch250","branch251","house25down","house25east","desk27type","perch25"}){
                baked.Start();
                using(var d=Read(id,crop,true)){
                    baked.Stop();
                    var bytes=(byte[])Field(d,"bc68");
                    Check(bytes!=null && Field(d,"data")==null,"Unexpected PNG decode "+id);
                    runtime.Start();
                    using(var pixels=Read(id,crop,false)){
                        var expected=(byte[])encode.Invoke(null,new object[]{Field(pixels,"data")});
                        runtime.Stop();
                        Check(Field(pixels,"plan")==Field(d,"plan") && expected.Length==bytes.Length,"Bad layout "+id);
                        for(int i=0;i<bytes.Length;i++)if(expected[i]!=bytes[i])throw new Exception("Bad block "+id);
                        count+=bytes.Length;
                    }
                }
            }
            Console.WriteLine("PASS RC68 six BC7 mip chains exact, crop={0} bytes={1} readMs={2} encodeMs={3}",
                              crop,count,baked.ElapsedMilliseconds,runtime.ElapsedMilliseconds);
            baked.Reset();runtime.Reset();
        }
        Damaged();
    }
}
