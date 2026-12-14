using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
class ShaderBuild {
    [DllImport("d3dcompiler_47.dll",ExactSpelling=true,CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] data,IntPtr size,string file,IntPtr defines,IntPtr include,
        string entry,string profile,int flags,int unused,out IntPtr code,out IntPtr errors);
    delegate IntPtr BlobMethod(IntPtr self);
    static IntPtr Blob(IntPtr ptr,int slot){
        return ((BlobMethod)Marshal.GetDelegateForFunctionPointer(
            Marshal.ReadIntPtr(Marshal.ReadIntPtr(ptr),slot*IntPtr.Size),typeof(BlobMethod)))(ptr);
    }
    static void Compile(BinaryWriter output,byte[] input,string name) {
        IntPtr code=IntPtr.Zero,error=IntPtr.Zero;
        try{
            int hr=D3DCompile(input,(IntPtr)input.Length,"Scene.hlsl",IntPtr.Zero,IntPtr.Zero,
                name,name=="Vertex"?"vs_4_0":"ps_4_0",1<<15,0,out code,out error);
            if(hr<0)throw new InvalidOperationException(error==IntPtr.Zero?name+" compilation failed":Marshal.PtrToStringAnsi(Blob(error,3)));
            byte[] data=new byte[Blob(code,4).ToInt32()];
            Marshal.Copy(Blob(code,3),data,0,data.Length);
            output.Write(name);output.Write(data.Length);output.Write(data);
        }finally{
            if(code!=IntPtr.Zero)Marshal.Release(code);
            if(error!=IntPtr.Zero)Marshal.Release(error);
        }
    }
    public static int Main(){
        try{
            byte[] input=File.ReadAllBytes("src/Scene.hlsl");
            using(var writer=new BinaryWriter(File.Create("obj/Scene.shaders"))){
                foreach(string name in new[]{"Vertex","SpritePixel","BackgroundPixel","CachedPixel","NativePixel","NativeCachedPixel",
                                            "SkyPixel","PupPixel","SwimPixel","ShorePixel","TrainPixel"})
                    Compile(writer,input,name);
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
}
