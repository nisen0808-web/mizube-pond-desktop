using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

// Called on the diagnostics worker only. A fresh query picks up adapter changes
// and does not retain counters for processes that have since exited.
internal static class GpuMemorySample {
    const uint MoreData=0x800007D2, LargeNoScale=0x400|0x1000;
    const string Path=@"\GPU Process Memory(*)\";

    [DllImport("pdh.dll",ExactSpelling=true)]
    static extern uint PdhOpenQueryW(IntPtr source,IntPtr user,out IntPtr query);
    [DllImport("pdh.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
    [DllImport("pdh.dll",ExactSpelling=true)]
    static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll",ExactSpelling=true)]
    static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr items);
    [DllImport("pdh.dll",ExactSpelling=true)]
    static extern uint PdhCloseQuery(IntPtr query);

    // PDH_FMT_COUNTERVALUE_ITEM_W with the PDH_FMT_LARGE union member.
    [StructLayout(LayoutKind.Sequential)]
    struct Item {
        internal IntPtr name;
        internal uint status;
        internal long value;
    }

    static bool Sum(IntPtr counter,string prefix,HashSet<string> adapters,bool first,out long total){
        total=0;
        uint bytes=0,count;
        if(PdhGetFormattedCounterArrayW(counter,LargeNoScale,ref bytes,out count,IntPtr.Zero)!=MoreData ||
           bytes==0 || bytes>int.MaxValue)return false;
        IntPtr buffer=Marshal.AllocHGlobal((int)bytes);
        try{
            if(PdhGetFormattedCounterArrayW(counter,LargeNoScale,ref bytes,out count,buffer)!=0)return false;
            int stride=Marshal.SizeOf(typeof(Item));
            if(count>bytes/stride)return false;
            for(int i=0;i<count;++i){
                Item item=(Item)Marshal.PtrToStructure(IntPtr.Add(buffer,i*stride),typeof(Item));
                string name=Marshal.PtrToStringUni(item.name);
                if(name==null || !name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
                // PDH_CSTATUS_VALID_DATA and PDH_CSTATUS_NEW_DATA are usable.
                if(item.status>1 || item.value<0 || item.value>long.MaxValue-total)return false;
                if(!(first?adapters.Add(name):adapters.Remove(name)))return false;
                total+=item.value;
            }
            return first?adapters.Count>0:adapters.Count==0;
        }finally{Marshal.FreeHGlobal(buffer);}
    }

    internal static bool TryRead(int pid,out long dedicated,out long shared){
        dedicated=shared=0;
        if(pid<=0)return false;
        try{
            IntPtr query,d,s;
            if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)!=0)return false;
            try{
                if(PdhAddEnglishCounterW(query,Path+"Dedicated Usage",IntPtr.Zero,out d)!=0 ||
                   PdhAddEnglishCounterW(query,Path+"Shared Usage",IntPtr.Zero,out s)!=0 ||
                   PdhCollectQueryData(query)!=0)return false;
                string prefix="pid_"+pid.ToString(CultureInfo.InvariantCulture)+"_";
                var adapters=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long dedicatedBytes,sharedBytes;
                if(!Sum(d,prefix,adapters,true,out dedicatedBytes) ||
                   !Sum(s,prefix,adapters,false,out sharedBytes))return false;
                dedicated=dedicatedBytes;
                shared=sharedBytes;
                return true;
            }finally{PdhCloseQuery(query);}
        }catch(DllNotFoundException){return false;}
        catch(EntryPointNotFoundException){return false;}
        catch(System.Security.SecurityException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
}
