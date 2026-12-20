using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    public int PackedBc68Textures {get;private set;}
    static string PackedName68(string id,bool pack){return id+(pack?".crop.bc68":".full.bc68");}

    // Both layouts retain the original PArgb premultiplication and mip rules.
    // Dimensions are always derived from the trusted plan, never the payload.
    static byte[] PackedHeader68(Assembly assembly,string id,bool pack,CellCrop c){
        using(var source=assembly.GetManifestResourceStream(id+".png"))
        using(var hash=new SHA256CryptoServiceProvider())
        using(var buffer=new MemoryStream())
        using(var w=new BinaryWriter(buffer)){
            if(source==null)throw new InvalidDataException(id);
            w.Write("MizubeBC68/1");w.Write(id);w.Write(pack);
            w.Write(c.Cols);w.Write(c.Rows);w.Write(c.W);w.Write(c.H);
            w.Write(c.Left);w.Write(c.Top);w.Write(c.Width);w.Write(c.Height);
            w.Write(hash.ComputeHash(source));
            w.Flush();return buffer.ToArray();
        }
    }
    static bool Matches68(Stream stream,byte[] expected){
        foreach(byte b in expected)if(stream.ReadByte()!=b)return false;
        return true;
    }
    static byte[] Unpack68(Stream stream,Assembly assembly,string id,bool pack,CellCrop c){
        if(stream==null || !stream.CanSeek)return null;
        int w=c.Cols*(pack?c.Width:c.W),h=c.Rows*(pack?c.Height:c.H);
        if(!Eligible(id,w,h) || !Matches68(stream,PackedHeader68(assembly,id,pack,c)))return null;
        int levels;long before;
        int size=Layout68(w,h,out levels,out before);
        long stamp=stream.Position,start=stamp+32;
        if(stream.Length<=start || stream.Length-start>size+65536)return null;
        stream.Position=start;
        using(var sha=new SHA256CryptoServiceProvider()){
            var digest=sha.ComputeHash(stream);
            stream.Position=stamp;
            if(!Matches68(stream,digest))return null;
        }
        byte[] result=new byte[size];
        using(var inflater=new DeflateStream(stream,CompressionMode.Decompress,true)){
            for(int i=0;i<size;){
                int n=inflater.Read(result,i,size-i);
                if(n==0)return null;
                i+=n;
            }
            if(inflater.ReadByte()!=-1)return null;
        }
        return result;
    }
    // Called only by low-memory decode workers after the D3D thread has
    // confirmed native support. The ordinary PNG budget bounds these jobs too.
    static bool ReadPacked68(Decoded item,Assembly assembly,string file,bool pack){
        string id=file.Substring(0,file.Length-4);
        CellCrop c;
        if(!plans.TryGetValue(id,out c))return false;
        try{
            using(var stream=assembly.GetManifestResourceStream(PackedName68(id,pack))){
                byte[] bytes=Unpack68(stream,assembly,id,pack,c);
                if(bytes==null)return false;
                item.id=id;item.plan=pack?c:null;item.bc68=bytes;
                return true;
            }
        }catch(InvalidDataException){return false;}
         catch(IOException){return false;}
         catch(CryptographicException){return false;}
    }
    // Keep all device calls on the owning thread. On device refusal use
    // the original PNG path and its normal memory-pressure handling.
    bool StorePacked68(Decoded item){
        CellCrop c=plans[item.id];
        bool pack=item.plan!=null;
        IP view=UploadChain68(c.Cols*(pack?c.Width:c.W),c.Rows*(pack?c.Height:c.H),item.bc68);
        item.bc68=null;
        if(view==Nil){
            item.plan=null;
            item.ReadImage(Assembly.GetExecutingAssembly(),item.id+".png",pack);
            return false;
        }
        try{textures.Add(item.id,view);}
        catch{Drop(ref view);throw;}
        if(pack)croppedCells.Add(item.id,c);
        PackedBc68Textures++;
        return true;
    }
}
