using System;
using System.Runtime.InteropServices;

// A GDI monitor names the SOURCE of a display path. The refresh fraction is
// on its target. Use the driver's current path instead of guessing from 59/119.
internal static class DisplayTiming {
    const uint ActivePaths=2, GetSourceName=1;
    const int BufferTooSmall=122;

    [StructLayout(LayoutKind.Sequential)]
    struct Luid { public uint low; public int high; }
    [StructLayout(LayoutKind.Explicit, Size=72)]
    struct PathInfo {
        [FieldOffset(0)] public Luid adapter;
        [FieldOffset(8)] public uint source;
        [FieldOffset(48)] public uint numerator;
        [FieldOffset(52)] public uint denominator;
    }
    [StructLayout(LayoutKind.Explicit, Size=64)]
    struct ModeInfo { [FieldOffset(0)] public uint type; }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct SourceName {
        public uint type,size;
        public Luid adapter;
        public uint source;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
    }

    [DllImport("user32.dll", ExactSpelling=true)]
    static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll", ExactSpelling=true)]
    static extern int QueryDisplayConfig(uint flags,ref uint paths,[Out] PathInfo[] info,
        ref uint modes,[Out] ModeInfo[] modeData,IntPtr topology);
    [DllImport("user32.dll", ExactSpelling=true)]
    static extern int DisplayConfigGetDeviceInfo(ref SourceName info);

    internal static double Fraction(string wanted,string path,uint n,uint d) {
        if(d==0 || String.IsNullOrEmpty(wanted) ||
           !String.Equals(wanted,path,StringComparison.OrdinalIgnoreCase))return 0;
        double hz=n/(double)d;
        return hz>1 && hz<=1000 ? hz : 0;
    }
    public static double PathRate(string device,int mode) {
        // During hotplug the two API calls can see different generations.
        // Retry once. Unsupported paths (e.g. remote sessions) use Host.Hz.
        for(int attempt=0;attempt<2;attempt++){
            uint count,modeCount;
            if(GetDisplayConfigBufferSizes(ActivePaths,out count,out modeCount)!=0 ||
               count==0 || count>4096 || modeCount==0 || modeCount>16384)return 0;
            var paths=new PathInfo[count];
            int status=QueryDisplayConfig(ActivePaths,ref count,paths,ref modeCount,
                new ModeInfo[modeCount],IntPtr.Zero);
            if(status==BufferTooSmall)continue;
            if(status!=0)return 0;
            double selected=0;
            for(int i=0;i<count;i++){
                var p=paths[i];
                var request=new SourceName{type=GetSourceName,size=(uint)Marshal.SizeOf(typeof(SourceName)),
                    adapter=p.adapter,source=p.source};
                if(DisplayConfigGetDeviceInfo(ref request)!=0)continue;
                double rate=Fraction(device,request.name,p.numerator,p.denominator);
                // Clones can share the same source. Prefer the target whose
                // refresh is closest to the source's active GDI mode.
                if(rate>0 && (selected==0 || Math.Abs(rate-mode)<Math.Abs(selected-mode)))selected=rate;
            }
            return selected;
        }
        return 0;
    }
}
