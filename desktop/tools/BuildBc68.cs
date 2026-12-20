using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

internal static class BuildBc68 {
    static void Main(){Renderer.BuildPacked68();}
}

public sealed unsafe partial class Renderer {
    static void WritePacked68(Assembly assembly,string id,bool pack,CellCrop crop,TextWriter rsp){
        string name=PackedName68(id,pack),file=Path.Combine("obj",name);
        using(var raw=new Decoded()){
            raw.ReadImage(assembly,id+".png",pack);
            if(raw.plan!=(pack?crop:null) || raw.data.Width!=crop.Cols*(pack?crop.Width:crop.W)
                || raw.data.Height!=crop.Rows*(pack?crop.Height:crop.H)
                || !Eligible(id,raw.data.Width,raw.data.Height))throw new InvalidDataException("Unexpected atlas "+name);
            byte[] data=EncodeChain68(raw.data);
            using(var stream=File.Create(file))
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
                Console.WriteLine("{0} {1} -> {2}",name,data.Length,stream.Length);
            }
        }
        rsp.WriteLine("/resource:"+file+","+name);
    }
    internal static void BuildPacked68(){
        var assembly=Assembly.GetExecutingAssembly();
        using(var rsp=new StreamWriter(@"obj\Bc68.rsp",false,System.Text.Encoding.ASCII)){
            foreach(string id in new[]{"branch250","branch251","house25down","house25east","desk27type","perch25"}){
                WritePacked68(assembly,id,false,plans[id],rsp);
                WritePacked68(assembly,id,true,plans[id],rsp);
            }
        }
    }
}
