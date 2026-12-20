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

    // DXGI reports this process's consumption on node 0 of its rendering
    // adapter. These segments are not PDH dedicated/shared memory. Publish
    // them separately and never query a different process or a guessed GPU.
    internal sealed class Adapter67 {
        internal readonly long Luid;
        internal Adapter67(long id){Luid=id;}
    }
    // DXGI_ADAPTER_DESC on x64. Only its final LUID is needed.
    [StructLayout(LayoutKind.Explicit,Size=304)]
    struct Desc67 { [FieldOffset(296)] internal long luid; }
    [StructLayout(LayoutKind.Sequential)]
    struct Info67 { internal ulong budget,usage,available,reservation; }
    delegate int GetAdapter67(IntPtr device,out IntPtr adapter);
    delegate int Describe67(IntPtr adapter,out Desc67 desc);
    delegate int FindAdapter67(IntPtr factory,long luid,ref Guid iid,out IntPtr adapter);
    delegate int Query67(IntPtr adapter,uint node,uint group,out Info67 info);
    [DllImport("dxgi.dll",ExactSpelling=true)]
    static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [DllImport("kernel32.dll",ExactSpelling=true)]
    static extern uint GetCurrentProcessId();
    static T Method67<T>(IntPtr obj,int slot) where T:class {
        IntPtr address=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(T));
    }
    // Called once during device setup, using the existing IDXGIDevice.
    // Only a value identifier survives. Workers never share device objects.
    internal static Adapter67 Identify67(IntPtr dxgi){
        if(dxgi==IntPtr.Zero || IntPtr.Size!=8)return null;
        IntPtr adapter=IntPtr.Zero;
        try{
            Desc67 desc;
            if(Method67<GetAdapter67>(dxgi,7)(dxgi,out adapter)!=0 || adapter==IntPtr.Zero ||
               Method67<Describe67>(adapter,8)(adapter,out desc)!=0 || desc.luid==0)return null;
            return new Adapter67(desc.luid);
        }catch(Exception){return null;}
        finally{if(adapter!=IntPtr.Zero)Marshal.Release(adapter);}
    }
    static Adapter67 target67;
    // Compare identities, not just a boolean "adapter available". A replacement
    // during a diagnostic query invalidates the interval, not the whole log.
    internal static Adapter67 Selected68 {get{lock(gate39)return target67;}}
    static bool valid67;
    static long local67,nonLocal67;
    static double sampleTime67;
    internal static void Select67(Adapter67 adapter){
        lock(gate39){
            if(target67==adapter)return;
            target67=adapter;
            valid67=false;
            if(!ok39)until39=0;
        }
    }
    internal static void Forget67(Adapter67 adapter){
        if(adapter==null)return;
        lock(gate39){
            if(target67==adapter){target67=null;valid67=false;}
        }
    }
    internal static bool Snapshot67(int pid,out long local,out long nonLocal){
        return Cached67(pid,45,out local,out nonLocal);
    }
    internal static bool Recent67(int pid,out long local,out long nonLocal){
        return Cached67(pid,5,out local,out nonLocal);
    }
    static bool Cached67(int pid,double seconds,out long local,out long nonLocal){
        lock(gate39){
            local=nonLocal=-1;
            if(!valid67 || pid!=pid39 || Clock39()-sampleTime67>=seconds)return false;
            local=local67;nonLocal=nonLocal67;return true;
        }
    }
#if PROBE67
    internal delegate bool Reader67(long luid,out long local,out long nonLocal);
    internal static Reader67 Fake67;
#endif
    static bool Dxgi67(long luid,out long local,out long nonLocal){
        local=nonLocal=-1;
        IntPtr factory=IntPtr.Zero,adapter=IntPtr.Zero;
        try{
#if PROBE67
            if(Fake67!=null)return Fake67(luid,out local,out nonLocal);
#endif
            var factoryId=new Guid("1bc6ea02-ef36-464f-bf0c-21ca39e5168a"); // IDXGIFactory4
            var adapterId=new Guid("645967a4-1392-4310-a798-8053ce3e93fd"); // IDXGIAdapter3
            if(CreateDXGIFactory1(ref factoryId,out factory)!=0 || factory==IntPtr.Zero ||
               Method67<FindAdapter67>(factory,26)(factory,luid,ref adapterId,out adapter)!=0 ||
               adapter==IntPtr.Zero)return false;
            var query=Method67<Query67>(adapter,14); // QueryVideoMemoryInfo
            Info67 a,b;
            if(query(adapter,0,0,out a)!=0 || query(adapter,0,1,out b)!=0 ||
               a.usage>long.MaxValue || b.usage>long.MaxValue)return false;
            local=(long)a.usage;nonLocal=(long)b.usage;
            return true;
        }catch(Exception){return false;}
        finally{
            if(adapter!=IntPtr.Zero)Marshal.Release(adapter);
            if(factory!=IntPtr.Zero)Marshal.Release(factory);
        }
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
        Adapter67 selected;
        lock(gate39){
            if(reading39)System.Threading.Monitor.Wait(gate39,150);
            if(pid==pid39 && Clock39()<until39){
                if(ok39){dedicated=dedicated39;shared=shared39;}
                return ok39;
            }
            if(reading39)return false;
            reading39=true;
            selected=target67;
        }
        bool ok=false,dxgi=false;
        long d=0,s=0,local=-1,nonLocal=-1;
        double start=Clock39();
        try{
#if PROBE41
            if(Fake39!=null)ok=Fake39(pid,out d,out s);
            else
#endif
            ok=ReadNative39(pid,out d,out s);
            ok=ok && Clock39()-start<15 && d>=0 && s>=0 && d<=long.MaxValue-s;
            if(ok){dedicated=d;shared=s;}
            else if(selected!=null && Clock39()-start<15 && (uint)pid==GetCurrentProcessId()){
                dxgi=Dxgi67(selected.Luid,out local,out nonLocal) && Clock39()-start<15 &&
                     local>=0 && nonLocal>=0 && local<=long.MaxValue-nonLocal;
            }
            return ok;
        }finally{
            lock(gate39){
                reading39=false;pid39=pid;ok39=ok;
                dedicated39=d;shared39=s;
                valid67=dxgi && selected==target67;
                local67=local;nonLocal67=nonLocal;sampleTime67=start;
                until39=Clock39()+((ok || valid67)?5:1);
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
