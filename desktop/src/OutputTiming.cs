using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    // A global DwmFlush does not select a particular scan-out. Request waits
    // only while drawing on a secondary; a null selection retains the primary
    // path. A failed secondary wait must NEVER fall through to the primary.
    OutputClock outputClock;
    internal string SelectedOutput {get;private set;}
    internal bool OutputSynced {get;private set;}

    internal void SetOutput(string deviceName){
        if(String.IsNullOrEmpty(deviceName))deviceName=null;
        if(String.Equals(SelectedOutput,deviceName,StringComparison.OrdinalIgnoreCase))return;
        ReleaseOutput();
        SelectedOutput=deviceName;
    }
    internal bool WaitForOutput(int sync){
        OutputSynced=false;
        if(SelectedOutput==null)return false;
        // Consume this frame's plan even on timeout/backoff. The worker may
        // still be in the driver when the host starts planning another frame.
        long deadline=lastWaitTick;
        lastWaitTick=0;
        if(sync>0){
            if(outputClock==null)outputClock=new OutputClock(SelectedOutput);
            OutputSynced=outputClock.Wait(sync,deadline);
        }
        return true;
    }
    internal void ReleaseOutput(){
        SelectedOutput=null;OutputSynced=false;
        if(outputClock!=null){outputClock.Stop();outputClock=null;}
    }

    // WaitForVBlank has no timeout. Keep all output COM pointers and their
    // lifetime on one background thread. Never join it from the UI thread:
    // display unplug, driver reset and sleep can all happen during a wait.
    sealed class OutputClock {
        [DllImport("dxgi.dll",ExactSpelling=true)]
        static extern int CreateDXGIFactory1(ref Guid iid,out IP factory);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct OutputDesc {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;
            public int left,top,right,bottom,attached,rotation;
            public IP monitor;
        }
        delegate int Enumerate(IP self,uint index,out IP item);
        delegate int Describe(IP self,out OutputDesc desc);
        delegate int Status(IP self);

        readonly string device;
        readonly object gate=new object();
        bool pending,success;
        volatile bool stopping;
        int count;
        long retryAt,checkAt,requestedDeadline;
        IP factory,output;
        Status blank;
        internal OutputClock(string name){
            device=name;
            new Thread(Loop){Name="Mizube output timing",IsBackground=true}.Start();
        }
        internal void Stop(){
            lock(gate){stopping=true;Monitor.PulseAll(gate);}
        }
        internal bool Wait(int sync,long deadline){
            lock(gate){
                if(stopping || pending || Stopwatch.GetTimestamp()<retryAt)return false;
                count=sync;requestedDeadline=deadline;pending=true;
                Monitor.Pulse(gate);
                if(!Monitor.Wait(gate,120) || pending || stopping){
                    // Leave the outstanding request to its owner; do not
                    // enqueue replacements while the driver is unresponsive.
                    retryAt=Stopwatch.GetTimestamp()+3*Stopwatch.Frequency;
                    return false;
                }
                return success;
            }
        }
        bool Matches(IP candidate){
            OutputDesc d;
            return Method<Describe>(candidate,7)(candidate,out d)==0 && d.attached!=0 &&
                String.Equals(device,d.name,StringComparison.OrdinalIgnoreCase);
        }
        bool BindOutput(){
            // Inspect every adapter, including displays driven by another GPU.
            Guid iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            if(CreateDXGIFactory1(ref iid,out factory)!=0 || factory==Nil)return false;
            var adapters=Method<Enumerate>(factory,12); // EnumAdapters1
            for(uint i=0;!stopping;i++){
                IP adapter=Nil;
                try{
                    if(adapters(factory,i,out adapter)!=0 || adapter==Nil)break;
                    var outputs=Method<Enumerate>(adapter,7); // EnumOutputs
                    for(uint j=0;!stopping;j++){
                        IP candidate=Nil;
                        try{
                            if(outputs(adapter,j,out candidate)!=0 || candidate==Nil)break;
                            if(!Matches(candidate))continue;
                            blank=Method<Status>(candidate,10); // IDXGIOutput::WaitForVBlank
                            output=candidate;candidate=Nil;
                            return true;
                        }finally{Drop(ref candidate);}
                    }
                }finally{Drop(ref adapter);}
            }
            return false;
        }
        void Clear(){
            blank=null;
            Drop(ref output);Drop(ref factory);
        }
        bool WaitBlanks(int n,long deadline){
            long now=Stopwatch.GetTimestamp();
            if(output!=Nil && now>=checkAt){
                // IsCurrent catches adapter changes; GetDesc also sees a
                // detached target or a reused GDI name after hotplug.
                if(Method<Status>(factory,13)(factory)==0 || !Matches(output))Clear();
            }
            if(output==Nil && !BindOutput())return false;
            if(now>=checkAt)checkAt=now+Stopwatch.Frequency;
            // Always obtain one real vblank. Slow drawing can already have
            // consumed part of a divided interval, just as on the DWM path.
            for(int i=0;i<n;i++){
                if(stopping || blank(output)!=0)return false;
                if(i+1<n && deadline!=0 && Stopwatch.GetTimestamp()>=deadline)break;
            }
            return true;
        }
        void Loop(){
            try{
                for(;;){
                    int n;long deadline;
                    lock(gate){
                        while(!pending && !stopping)Monitor.Wait(gate);
                        if(stopping)return;
                        n=count;deadline=requestedDeadline;
                    }
                    bool ok=false;
                    try{ok=WaitBlanks(n,deadline);}
                    catch(Exception ex){Trace.WriteLine("Mizube output: "+ex.Message);}
                    if(!ok)Clear();
                    lock(gate){
                        if(!ok)retryAt=Stopwatch.GetTimestamp()+3*Stopwatch.Frequency;
                        success=ok;pending=false;
                        Monitor.PulseAll(gate);
                    }
                }
            }finally{Clear();}
        }
    }
}
