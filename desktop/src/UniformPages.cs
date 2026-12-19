using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;

public sealed unsafe partial class Renderer {
    // A stale optimization hint must not disable the whole tiled renderer.
    sealed class UniformMismatchException : InvalidOperationException {
        internal UniformMismatchException(string reason) : base(reason) {}
    }
    sealed partial class TileScene {
        // A capital letter owns one physical tile. Lowercase letters use
        // the preceding owner of that color in this image. All remaining
        // tiles, including the complete mip tail, have unique storage.
        static void PlanUniform(Image image,string cells){
            int[] page={-1,-1,-1},width=new int[3],height=new int[3];
            var flags=new List<int>();var starts=new List<int>();var lengths=new List<int>();
            int next=image.offset,cols=(image.w+127)/128;
            if(image.skip!=0){
                flags.Add(ReuseOne);starts.Add(next++);lengths.Add(image.skip);
            }
            for(int i=image.skip;i<image.count;i++){
                char code=i<cells.Length?cells[i]:'.';
                int g="zkr".IndexOf(code);
                int w=Math.Min(128,image.w-i%cols*128),h=Math.Min(128,image.h-i/cols*128);
                int flag=0,start=next;
                if(g>=0){
                    if(page[g]<0 || width[g]<w || height[g]<h)throw new UniformMismatchException("Invalid tile owner");
                    flag=ReuseOne;start=page[g];image.saved++;
                }else{
                    if(code!='.'){
                        g="ZKR".IndexOf(code);
                        if(g<0)throw new UniformMismatchException("Invalid tile index");
                        page[g]=next;width[g]=w;height[g]=h;
                    }
                    next++;
                }
                int last=flags.Count-1;
                if(last>=0 && flags[last]==flag && (flag==0 || starts[last]==start))lengths[last]++;
                else{flags.Add(flag);starts.Add(start);lengths.Add(1);}
            }
            image.cells=cells;image.flags=flags.ToArray();
            image.starts=starts.ToArray();image.lengths=lengths.ToArray();
        }

        // Reject stale build hints or a decoder disagreement before binding.
        // Clipped edge tiles are compared over their actual dimensions.
        internal static void CheckUniform(string cells,int skip,BitmapData data,int originY=0){
            if(originY<0 || originY>=16384 || data.Height<1 || data.Height>16384-originY)
                throw new InvalidDataException("Invalid decoded row range");
            int w=data.Width,h=data.Height+originY;
            if(w<1 || h<1 || w>16384 || h>16384 || data.Scan0==Nil || Math.Abs((long)data.Stride)<w*4)
                throw new InvalidDataException("Invalid tile bitmap");
            int cols=(w+127)/128;
            if(cells.Length!=cols*((h+127)/128) || skip<0 || skip>cells.Length || skip/cols*128<originY)
                throw new UniformMismatchException("Invalid tile grid");
            for(int i=skip;i<cells.Length;i++){
                char code=cells[i];
                if(code=='.')continue;
                uint color=code=='Z'||code=='z'?0u:code=='K'||code=='k'?0xff000000u:0xffff0000u;
                int x=i%cols*128,y=i/cols*128;
                int right=Math.Min(w,x+128),bottom=Math.Min(h,y+128);
                for(;y<bottom;y++){
                    uint* row=(uint*)((byte*)data.Scan0+(long)(y-originY)*data.Stride);
                    for(int j=x;j<right;j++)
                        if(row[j]!=color)throw new UniformMismatchException("Tile color mismatch");
                }
            }
        }
        void UploadUniform(Image image,BitmapData data,int originY){
            if(owner.flushCopies==null)owner.flushCopies=Method<Reset>(owner.context,111);
            int cols=(image.w+127)/128;
            // Upload each physical pixel once. Never issue a write through
            // a second alias, even in the last partial row or column.
            for(int i=image.skip;i<image.cells.Length;){
                if(image.cells[i]>='a'){i++;continue;}
                int first=i,y=i/cols*128,end=i-i%cols+cols;
                while(i<end && image.cells[i]<'a')i++;
                int left=first%cols*128;
                UploadRows(owner.context,image.texture,data,owner.update,owner.flushCopies,ref owner.queuedBytes,
                           y,left,Math.Min(image.w,left+(i-first)*128),Math.Min(image.h,y+128),true,originY);
            }
            barrier(c2,Nil,Nil);
        }
    }
}
