using System;
using System.IO;
using System.IO.Compression;
using System.IO.MemoryMappedFiles;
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
    static byte[] Unpack68(Stream stream,Assembly assembly,string id,bool pack,CellCrop c,byte[] expected){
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
            if(!Matches68(stream,digest) || expected==null || expected.Length!=digest.Length)return null;
            for(int i=0;i<digest.Length;i++)if(expected[i]!=digest[i])return null;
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
            string name=PackedName68(id,pack);
            using(var table=assembly.GetManifestResourceStream("Mizube.bc7.index")){
                if(table==null || String.IsNullOrEmpty(assembly.Location))return false;
                // Only the embedded index supplies offsets, sizes and expected hashes.
                // The shared file is optional data. Never resolve it via the CWD.
                string path=Path.Combine(Path.GetDirectoryName(assembly.Location),"Mizube.bc7");
                if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
                using(var index=new BinaryReader(table)){
                    long total=index.ReadInt64();
                    while(table.Position<table.Length){
                        string key=index.ReadString();
                        long offset=index.ReadInt64(),size=index.ReadInt64();
                        byte[] expected=index.ReadBytes(32);
                        if(key!=name)continue;
                        if(size<=0 || offset<0 || offset>total-size || expected.Length!=32)return false;
                        using(var input=File.OpenRead(path)){
                            if(input.Length!=total)return false;
                            // Map one compressed atlas without an extra managed copy.
                            using(var map=MemoryMappedFile.CreateFromFile(input,null,0,MemoryMappedFileAccess.Read,null,HandleInheritability.None,true))
                            using(var view=map.CreateViewStream(offset,size,MemoryMappedFileAccess.Read)){
                                byte[] bytes=Unpack68(view,assembly,id,pack,c,expected);
                                if(bytes==null)return false;
                                item.id=id;item.plan=pack?c:null;item.bc68=bytes;
                                return true;
                            }
                        }
                    }
                    return false;
                }
            }
        }catch(InvalidDataException){return false;}
         catch(IOException){return false;}
         catch(UnauthorizedAccessException){return false;}
         catch(System.Security.SecurityException){return false;}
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
