using System;
using System.Collections;
using System.IO;
using System.Reflection;

// Read the actual build. Optional --gpu checks offscreen hardware and the
// same output after restoring full mip chains on a monitor size change.
static class Efficient68 {
    const BindingFlags F=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly string[] names={"branch250","branch251","desk27type","perch25","house25east","house25down",
        "field0","field1","field2","gcan0","gcan1","gcan2","gcan3","gcan4","gcan5","gcan6"};
    static void Require(bool ok,string detail){if(!ok)throw new Exception("FAIL "+detail);}
    static int Number(object crop,string key){return (int)crop.GetType().GetField(key,F).GetValue(crop);}
    static int Dimension(BinaryReader input){
        int n=0;for(int j=0;j<4;j++)n=n*256+input.ReadByte();return n;
    }
    static void Policy(Assembly assembly,Type type){
        var choose=type.GetMethod("SpriteLevels68",F);
        var plans=(IDictionary)type.GetField("plans",F).GetValue(null);
        int[] keep={2,2,3,2,1,1,2,2,2,2,2,2,2,2,2,2};
        long bytes=0;
        for(int i=0;i<names.Length;i++){
            string name=names[i];
            int w,h;
            using(var input=new BinaryReader(assembly.GetManifestResourceStream(name+".png"))){
                input.ReadBytes(16);w=Dimension(input);h=Dimension(input);
            }
            object plan=plans[name];
            if(plan!=null){
                Require(w==Number(plan,"W")*Number(plan,"Cols") && h==Number(plan,"H")*Number(plan,"Rows"),name+" sheet");
                w=Number(plan,"Width")*Number(plan,"Cols");h=Number(plan,"Height")*Number(plan,"Rows");
            }
            Require((int)choose.Invoke(null,new object[]{name,w,h,plan!=null,false})==keep[i],name+" levels");
            Require((int)choose.Invoke(null,new object[]{name,w,h,plan!=null,true})==(plan!=null?0:keep[i]),name+" BC7");
            Require((int)choose.Invoke(null,new object[]{name,w+1,h,false,false})==0,name+" unexpected shape");
            for(int level=0;;level++){
                if(level>=keep[i])bytes+=4L*w*h;
                if(w==1&&h==1)break;
                w=Math.Max(1,w/2);h=Math.Max(1,h/2);
            }
        }
        Console.WriteLine("PASS RC68 native efficient 16 sheets, BC7 and shape guards, omitted BGRA bytes={0} before driver alignment",bytes);
    }
    static void Hardware(Type type){
        type.GetField("EfficientGraphics",F).SetValue(null,true);
        using(var gpu=(IDisposable)Activator.CreateInstance(type,F,null,new object[]{IntPtr.Zero,7680,2160,true},null)){
            var shortened=(IList)type.GetField("shortChains32",F).GetValue(gpu);
            foreach(string name in names)Require(shortened.Contains(name),name+" GPU");
            var draw=type.GetMethod("Draw",new Type[]{typeof(double),typeof(bool)});
            var capture=type.GetMethod("Capture",F);
            var resize=type.GetMethod("Resize",F);
            object[] scene={4.9,false};
            draw.Invoke(gpu,scene);
            byte[] first=(byte[])capture.Invoke(gpu,new object[]{null});
            resize.Invoke(gpu,new object[]{3840,1080});
            Require(shortened.Count==0,"chain restoration");
            resize.Invoke(gpu,new object[]{7680,2160});
            draw.Invoke(gpu,scene);
            byte[] full=(byte[])capture.Invoke(gpu,new object[]{null});
            Require(first.Length==7680*2160*4 && first.Length==full.Length,"frame dimensions");
            for(int i=0;i<first.Length;i++)if(first[i]!=full[i])throw new Exception("GPU frame mismatch at byte "+i);
            Console.WriteLine("PASS RC68 offscreen efficient native resized and restored, identical frame");
        }
    }
    static int Main(string[] args){
        try{
            var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            var type=assembly.GetType("Renderer",true);
            Policy(assembly,type);
            if(args.Length==2 && args[1]=="--gpu")Hardware(type);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
