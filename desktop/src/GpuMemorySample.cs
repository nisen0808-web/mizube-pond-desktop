using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

// Called on sampling workers only. A fresh query picks up adapter changes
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

    // The diagnostics writer and active-render monitor both use this
    // process-wide entry point. Only workers call PDH. Never queue more
    // native queries behind a slow driver. Keep failed reads unavailable.
    static readonly object gate39=new object();
    static bool reading39,ok39;
    static int pid39;
    static long dedicated39,shared39;
    static double until39;
    internal static bool Snapshot39(int pid,out long d,out long s){
        lock(gate39){
            d=s=-1;
            if(!ok39 || pid39!=pid || Clock39()>=until39+40)return false;
            d=dedicated39;s=shared39;return true;
        }
    }
    // A diagnostic write never owns a native query. The cached sample may
    // be at most 45 s old. While parked, no render monitor is polling, so
    // request a refresh here as well. TryRead still coalesces both callers.
    static bool queued59;
    internal static bool ForLog59(int pid,out long d,out long s){
        lock(gate39){
            if(pid>0 && !queued59 && !reading39 && (pid39!=pid || Clock39()>=until39)){
                queued59=true;
                try{
                    if(!System.Threading.ThreadPool.QueueUserWorkItem(Refresh59,pid))queued59=false;
                }catch(NotSupportedException){queued59=false;}
            }
        }
        return Snapshot39(pid,out d,out s);
    }
    static void Refresh59(object boxed){
        try{
            long d,s;TryRead((int)boxed,out d,out s);
        }catch(Exception){/* An unavailable counter must not stop logging. */}
        finally{lock(gate39)queued59=false;}
    }
    static double Clock39(){return System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;}
#if PROBE41
    internal delegate bool Reader39(int pid,out long dedicated,out long shared);
    internal static Reader39 Fake39;
#endif
    internal static bool TryRead(int pid,out long dedicated,out long shared){
        dedicated=shared=0;
        if(pid<=0)return false;
        lock(gate39){
            if(reading39)System.Threading.Monitor.Wait(gate39,150);
            if(pid==pid39 && Clock39()<until39){
                if(ok39){dedicated=dedicated39;shared=shared39;}
                return ok39;
            }
            if(reading39)return false;
            reading39=true;
        }
        bool ok=false;
        long d=0,s=0;
        double start=Clock39();
        try{
#if PROBE41
            if(Fake39!=null)ok=Fake39(pid,out d,out s);
            else
#endif
            ok=ReadNative39(pid,out d,out s);
            ok=ok && Clock39()-start<15 && d>=0 && s>=0 && d<=long.MaxValue-s;
            if(ok){dedicated=d;shared=s;}
            return ok;
        }finally{
            lock(gate39){
                reading39=false;pid39=pid;ok39=ok;
                dedicated39=d;shared39=s;
                until39=Clock39()+(ok?5:1);
                System.Threading.Monitor.PulseAll(gate39);
            }
        }
    }
    static bool ReadNative39(int pid,out long dedicated,out long shared){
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
// Mizube RC41
