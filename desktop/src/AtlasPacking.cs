using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

// Frame positions stay in the original scene coordinates. Only the completely
// transparent border shared by ALL poses in one animation may be discarded.
public sealed unsafe partial class Renderer {
    sealed class CellCrop {
        public readonly int Cols,Rows,W,H,Left,Top,Width,Height;
        public CellCrop(int cols,int rows,int w,int h,int l,int t,int r,int b){
            Cols=cols;Rows=rows;W=w;H=h;Left=l;Top=t;Width=w-l-r;Height=h-t-b;
        }
        public void Fit(ref double w,ref double h,ref double px,ref double py) {
            px=(px*W-Left)/Width; py=(py*H-Top)/Height;
            w*=Width/(double)W; h*=Height/(double)H;
        }
    }
    // Crop edges in multiples of eight source pixels to preserve texel phase
    // at the first three mip levels. Retain a transparent filtering gutter.
    static readonly Dictionary<string,CellCrop> plans=new Dictionary<string,CellCrop>(StringComparer.Ordinal) {
        {"branch250",new CellCrop(16,23,304,176,8,0,40,0)},
        {"branch251",new CellCrop(16,23,304,176,40,0,8,0)},
        {"perch25",new CellCrop(16,18,184,184,16,16,16,8)},
        {"desk27type",new CellCrop(36,36,96,112,0,8,0,8)},
        {"house25east",new CellCrop(24,24,148,120,0,16,0,0)},
        {"house25down",new CellCrop(24,20,180,128,8,16,0,0)}
    };
    readonly Dictionary<string,CellCrop> croppedCells=new Dictionary<string,CellCrop>(StringComparer.Ordinal);
    void FitAtlas(string id,ref double w,ref double h,ref double px,ref double py) {
        CellCrop crop;
        if(croppedCells.TryGetValue(id,out crop))crop.Fit(ref w,ref h,ref px,ref py);
    }
    static bool Clear(uint* p,int n){
        uint mask=0;
        for(int i=0;i<n;i++) mask|=p[i];
        return (mask&0xff000000u)==0;
    }
    static bool CopyCells(CellCrop c,BitmapData src,BitmapData dst){
        for(int j=0;j<c.Rows;j++)for(int y=0;y<c.H;y++){
            uint* line=(uint*)((byte*)src.Scan0+(j*c.H+y)*src.Stride);
            if(y<c.Top||y>=c.Top+c.Height){
                if(!Clear(line,c.W*c.Cols))return false;
                continue;
            }
            uint* dest=(uint*)((byte*)dst.Scan0+(j*c.Height+y-c.Top)*dst.Stride);
            for(int i=0;i<c.Cols;i++){
                uint* p=line+i*c.W;
                if(!Clear(p,c.Left)||!Clear(p+c.Left+c.Width,c.W-c.Left-c.Width))return false;
                p+=c.Left;
                for(int x=0;x<c.Width;x++)dest[x]=p[x];
                dest+=c.Width;
            }
        }
        return true;
    }
    // Refuse a stale plan when a replacement PNG has changed dimensions or
    // a single newly painted texel would be lost. Never edit the source file.
    static Bitmap CompactAtlas(string id,Bitmap source,out CellCrop crop){
        if(!plans.TryGetValue(id,out crop) || source.Width!=crop.Cols*crop.W || source.Height!=crop.Rows*crop.H)return null;
        PixelFormat format=PixelFormat.Format32bppPArgb;
        Bitmap target=new Bitmap(crop.Cols*crop.Width,crop.Rows*crop.Height,format);
        bool done=false;
        try {
            var src=source.LockBits(new Rectangle(Point.Empty,source.Size),ImageLockMode.ReadOnly,format);
            try {
                var dst=target.LockBits(new Rectangle(Point.Empty,target.Size),ImageLockMode.WriteOnly,format);
                try {if(!CopyCells(crop,src,dst))return null;}
                finally {target.UnlockBits(dst);}
            } finally {source.UnlockBits(src);}
            done=true;
            return target;
        } finally {if(!done)target.Dispose();}
    }
}
