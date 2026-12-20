using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

internal static class BuildBc68 {
    static void Main(){Renderer.BuildPacked68();}
}

public sealed unsafe partial class Renderer {
    static void WritePacked68(Assembly assembly,string id,bool pack,CellCrop crop,FileStream cache,BinaryWriter index){
        string name=PackedName68(id,pack);
        using(var raw=new Decoded()){
            raw.ReadImage(assembly,id+".png",pack);
            if(raw.plan!=(pack?crop:null) || raw.data.Width!=crop.Cols*(pack?crop.Width:crop.W)
                || raw.data.Height!=crop.Rows*(pack?crop.Height:crop.H)
                || !Eligible(id,raw.data.Width,raw.data.Height))throw new InvalidDataException("Unexpected atlas "+name);
            byte[] data=EncodeChain68(raw.data);
            using(var stream=new MemoryStream())
            using(var sha=new SHA256CryptoServiceProvider()){
                byte[] header=PackedHeader68(assembly,id,pack,crop);
                stream.Write(header,0,header.Length);
                stream.Position=header.Length+32;
                using(var deflate=new DeflateStream(stream,CompressionLevel.Optimal,true))
                    deflate.Write(data,0,data.Length);
                stream.Position=header.Length+32;
                byte[] digest=sha.ComputeHash(stream);
                stream.Position=header.Length;
                stream.Write(digest,0,digest.Length);
                index.Write(name);index.Write(cache.Position);index.Write(stream.Length);index.Write(digest);
                stream.Position=0;stream.CopyTo(cache);
                Console.WriteLine("{0} {1} -> {2}",name,data.Length,stream.Length);
            }
        }
    }
    internal static void BuildPacked68(){
        var assembly=Assembly.GetExecutingAssembly();
        using(var cache=File.Create(@"obj\Mizube.bc7"))
        using(var index=new BinaryWriter(File.Create(@"obj\Bc70.idx"))){
            index.Write(0L);
            foreach(string id in new[]{"branch250","branch251","house25down","house25east","desk27type","perch25"}){
                WritePacked68(assembly,id,false,plans[id],cache,index);
                WritePacked68(assembly,id,true,plans[id],cache,index);
            }
            index.BaseStream.Position=0;index.Write(cache.Length);
            Console.WriteLine("RC70 shared BC7 bytes={0}",cache.Length);
        }
    }
}
