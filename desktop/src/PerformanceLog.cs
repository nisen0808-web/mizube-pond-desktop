using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Per-run opt-in. The STA tracks a bounded histogram only. The worker never
// touches the renderer, windows or user content. Missing counters stay NA.
internal sealed class PerformanceLog {
    const int Limit=512*1024;
    const string Header="utc,pid,seconds,state,mode,width,height,capFPS,submittedFPS,p95ms,maxms,processCPU,systemCPU,privateMiB,workingMiB,peakWorkingMiB,handles,threads,availableMiB,commitFreeMiB,gpuDedicatedMiB,gpuSharedMiB";
    readonly string path;
    readonly int[] buckets=new int[1001];
    double start,last,max,priorPoll;
    int count,gaps,framesInDay;
    bool mixed;
    string state,lastMode;
    int lastWidth,lastHeight;
    double lastRate;
    static int pending;
    internal volatile bool Failed,Done66;
    Soak66 soak;
    internal string Detail42=String.Empty;
    internal static bool Writing { get{return Volatile.Read(ref pending)!=0;} }
    int failures;
    double previousCpu,previousTime;
    long previousIdle,previousKernel,previousUser;
    [StructLayout(LayoutKind.Sequential)]
    struct Memory {
        public int bytes;
        public UIntPtr commit,limit,peak,physical,available,cache,kernel,paged,nonpaged,page;
        public uint handles,processes,threads;
    }
    [DllImport("psapi.dll")] static extern bool GetPerformanceInfo(out Memory m,int bytes);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    internal PerformanceLog(string file,double now){path=file;start=now;}

    internal void Break(){last=0;if(soak!=null)soak.Interrupt67();}
    internal void Frame(double now){
        count++;
        if(soak!=null && now<=soak.Deadline)framesInDay++;
        if(last>0 && now>last){
            double ms=(now-last)*1000;
            buckets[(int)Math.Min(1000,Math.Ceiling(ms*4))]++;
            max=Math.Max(max,ms);gaps++;
            if(ms>=500 && soak!=null)soak.LongFrame67(now,ms);
        }
        last=now;
    }
    string Percentile(){
        if(gaps==0)return "NA";
        int n=(int)Math.Ceiling(gaps*.95);
        for(int i=0;i<buckets.Length;i++){
            n-=buckets[i];
            if(n<=0)return i==1000?">249.75":Number(i*.25);
        }
        return "NA";
    }
    static string Number(double x){return x.ToString("0.##",CultureInfo.InvariantCulture);}
    static string MiB(double x){return Number(x/1048576.0);}
    internal void Poll(double now,string status,string mode,int w,int h,double fps){
        if(Failed || Done66)return;
        if(soak==null)soak=new Soak66(now);
        double rate=Math.Round(fps,2);
        if(state!=null){
            bool changed=state!=status || lastMode!=mode || w!=lastWidth || h!=lastHeight;
            if(changed || lastRate!=rate)mixed=true;
            if(changed || now-priorPoll>3)Break();
            // Ordinary adaptive rate changes affect frame timing, but keep the
            // same scene and its memory. Do not restart its growth baseline.
            else if(lastRate!=rate){last=0;soak.ResetCadence67();}
        }
        priorPoll=now;
        soak.Observe(now,status,framesInDay,fps);
        state=status;lastMode=mode;lastWidth=w;lastHeight=h;lastRate=rate;
        double duration=now-start;
        if(duration<30)return;
        bool interrupted=duration>45;
        string frames=String.Join(",",Number(duration),interrupted?"gap":mixed?"mixed":state,
            mode+Detail42,w.ToString(),h.ToString(),Number(fps),
            interrupted?"NA":Number(count/duration),interrupted?"NA":Percentile(),
            interrupted || gaps==0?"NA":Number(max));
        var snapshot=soak.Capture();
        start=now;count=gaps=framesInDay=0;max=0;mixed=false;
        Array.Clear(buckets,0,buckets.Length);
        if(interrupted)Break();
        // At most one asynchronous write. Never queue work behind slow I/O.
        if(Interlocked.CompareExchange(ref pending,1,0)!=0)return;
        try{
            if(ThreadPool.QueueUserWorkItem(delegate{
                try{
                    if(!Done66)Write(frames,interrupted,snapshot);
                    failures=0;
                }
                catch(IOException){Failed=++failures>=3;} // a reader may briefly hold the previous file
                catch(Exception e){Trace.WriteLine("Mizube performance log: "+e.Message);Failed=true;}
                finally{Interlocked.Exchange(ref pending,0);}
            }))return;
        }catch(Exception e){Trace.WriteLine("Mizube diagnostics worker: "+e.Message);}
        Failed=true;Interlocked.Exchange(ref pending,0);
    }
    void Write(string frames,bool interrupted,Soak66.Sample snapshot){
        string row;
        using(var p=Process.GetCurrentProcess()){
            double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
            double cpu=p.TotalProcessorTime.TotalSeconds;
            double dt=now-previousTime;
            bool valid=!interrupted && previousTime!=0 && dt>=15 && dt<=45;
            string cpuText=valid?Number(100*(cpu-previousCpu)/dt/Environment.ProcessorCount):"NA";
            previousCpu=cpu;previousTime=now;
            long idle,kernel,user;
            string system="NA";
            if(GetSystemTimes(out idle,out kernel,out user)){
                long total=kernel-previousKernel+user-previousUser;
                if(valid && previousKernel>0 && total>0)
                    system=Number(Math.Min(100,Math.Max(0,100.0*(total-(idle-previousIdle))/total)));
                previousIdle=idle;previousKernel=kernel;previousUser=user;
            }else previousKernel=0;
            Memory m;
            string free="NA",commitFree="NA";
            if(GetPerformanceInfo(out m,Marshal.SizeOf(typeof(Memory)))){
                double page=m.page.ToUInt64();
                free=MiB(page*m.available.ToUInt64());
                commitFree=MiB(page*Math.Max(0,(double)m.limit.ToUInt64()-m.commit.ToUInt64()));
            }
            long dedicated,shared;
            var adapter68=GpuMemorySample.Selected68;
            bool gpu=GpuMemorySample.ForLog59(p.Id,out dedicated,out shared);
            // Never label DXGI local/non-local usage as PDH dedicated/shared.
            long local=-1,nonLocal=-1;
            if(!gpu && !GpuMemorySample.Snapshot67(p.Id,out local,out nonLocal))local=nonLocal=-1;
            long bytes66=p.PrivateMemorySize64;
            int handles66=p.HandleCount;
            soak.Record(snapshot,bytes66,handles66,gpu?dedicated:-1,gpu?shared:-1,local,nonLocal,
                adapter68,adapter68==GpuMemorySample.Selected68);
            row=String.Join(",",DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),
                p.Id.ToString(),frames,cpuText,system,MiB(bytes66),MiB(p.WorkingSet64),
                MiB(p.PeakWorkingSet64),handles66.ToString(),p.Threads.Count.ToString(),free,commitFree,
                gpu?MiB(dedicated):"NA",gpu?MiB(shared):"NA");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        long bytes=File.Exists(path)?new FileInfo(path).Length:0;
        if(bytes+row.Length+2>Limit){
            string previous=Path.ChangeExtension(path,"previous.csv");
            if(File.Exists(previous))File.Replace(path,previous,null);
            else File.Move(path,previous);
            bytes=0;
        }
        File.AppendAllText(path,(bytes==0?Header+Environment.NewLine:"")+row+Environment.NewLine);
        soak.Save(path,snapshot);
        if(snapshot.Ended)Done66=true;
    }
}
