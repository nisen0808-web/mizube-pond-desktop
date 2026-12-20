// Build-time hints only. The renderer verifies the layout and decoded pixels.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// Built with src/AtlasPacking.cs to use exactly the renderer's crop plan.
public sealed unsafe partial class Renderer {
    static int ColorAt(BitmapData d,int x,int y,int w,int h){
        uint c=*(uint*)((byte*)d.Scan0+y*d.Stride+4*x);
        int group=c==0?0:c==0xff000000?1:c==0xffff0000?2:-1;
        if(group<0)return -1;
        for(int j=y;j<y+h;j++){
            uint* row=(uint*)((byte*)d.Scan0+j*d.Stride)+x;
            for(int i=0;i<w;i++)if(row[i]!=c)return -1;
        }
        return group;
    }
    static string Index(BitmapData data,bool matte){
        int[] widths=new int[3],heights=new int[3];
        var cells=new StringBuilder();
        int savings=0;
        for(int y=0;y<data.Height;y+=128)
            for(int x=0;x<data.Width;x+=128){
                int w=Math.Min(128,data.Width-x),h=Math.Min(128,data.Height-y);
                int g=matte && y<512?-1:ColorAt(data,x,y,w,h);
                char code='.';
                if(g>=0){
                    if(widths[g]==0 || w>widths[g] || h>heights[g]){
                        widths[g]=w;heights[g]=h;
                        code="ZKR"[g];
                    }else{
                        code="zkr"[g];savings++;
                    }
                }
                cells.Append(code);
            }
        return savings>=4?cells.ToString():null;
    }
    static string Probe70(Bitmap image,string id){
        var rect=new Rectangle(0,0,image.Width,image.Height);
        var data=image.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{return Index(data,id=="matte");}finally{image.UnlockBits(data);}
    }
    static void Main(){
        // Use the exact PNGs embedded by the response file, in stable order.
        using(var output=new StreamWriter(@"obj\UniformTiles.cs",false,Encoding.ASCII)){
            output.WriteLine("internal static class UniformTiles { internal static string Lookup(string id,int w,int h){switch(id){");
            foreach(string line in File.ReadAllLines("Build.rsp")){
                if(!line.StartsWith(@"/resource:assets\",StringComparison.Ordinal))continue;
                var parts=line.Substring(10).Split(',');
                if(parts.Length!=2 || !parts[1].EndsWith(".png",StringComparison.Ordinal))continue;
                string id=Path.GetFileNameWithoutExtension(parts[1]);
                if(id=="plate")continue;
                if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[a-zA-Z0-9_]+$"))throw new InvalidDataException(id);
                using(var image=new Bitmap(parts[0],false)){
                    string original=Probe70(image,id);
                    CellCrop crop;
                    using(var compact=CompactAtlas(id,image,out crop)){
                        string alt=compact==null?null:Probe70(compact,id);
                        if(original==null && alt==null)continue;
                        output.WriteLine("case \"{0}.png\":",id);
                        if(original!=null)output.WriteLine("if(w=={0} && h=={1})return \"{2}\";",image.Width,image.Height,original);
                        if(alt!=null)output.WriteLine("if(w=={0} && h=={1})return \"{2}\";",compact.Width,compact.Height,alt);
                        output.WriteLine("return null;");
                    }
                }
            }
            output.WriteLine("default:return null;}}}");
        }
    }
}
