using System;
using System.Runtime.InteropServices;
using System.Threading;
using IP=System.IntPtr;

public sealed unsafe partial class Renderer {
    delegate int RemovedReason(IP self);
    delegate int GetAdapter(IP dxgiDevice,out IP adapter);
    delegate int FactoryParent(IP adapter,ref Guid id,out IP factory);
    delegate int NewSwapChain(IP factory,IP d3dDevice,ref Swap desc,out IP chain);

    internal bool UsesEfficientGraphics {get{return efficient;}}
    internal bool RequestedBc7 {get{return requestBc7;}}
    internal bool MatchesSettings {get{return efficient==EfficientGraphics && requestBc7==UseBc7;}}
    internal bool DeviceHealthy {
        get{return device!=Nil && Method<RemovedReason>(device,39)(device)==0;}
    }

    // Explorer owns the parent HWND, not the D3D device. Release only the
    // targets that refer to the old window. Keep textures and shader bindings.
    internal void DetachWindow(){
        Method<SetTargets>(context,33)(context,0,null,Nil);
        // Discard derived render targets, retaining the original artwork.
        ReleaseOutput();
        DropSky32();
        Drop(ref readback);Drop(ref rt);Drop(ref screen);Drop(ref swap);
        Method<Reset>(context,111)(context); // ID3D11DeviceContext::Flush
        submit=null; width=height=0; Occluded=false;
    }

    delegate void TrimDevice(IP dxgi);
    // Release driver scratch only on a saver transition. Trim is optional:
    // a driver without IDXGIDevice3 uses the original complete teardown.
    bool TrimDetached(){
        var id=new Guid("6007896c-3244-4afd-bf18-a6d3beda5023");
        IP dxgi;
        if(Marshal.QueryInterface(device,ref id,out dxgi)!=0)return false;
        try{Method<TrimDevice>(dxgi,17)(dxgi);}
        finally{Drop(ref dxgi);}
        return DeviceHealthy;
    }
    // On a saver handoff the wallpaper can give up the entire texture
    // allocation and both output surfaces without destroying its virtual
    // tile layout. The old HWND belongs to Explorer and is never reused.
    internal bool DetachForSaver(){
        if(!Pooled || !MatchesSettings || !DeviceHealthy)return false;
        if(!Parked)Park();
        else DropPool(); // also cancels a partially decoded or mapped refill
        if(!Pooled || PoolLoading || !DeviceHealthy)return false;
        ReleaseOutput();
        UnbindSky();
        FreeSky();
        skyScreenWidth=skyScreenHeight=0;
        skyTick=-1;
        DetachWindow();
        return TrimDetached();
    }

    internal void AttachWindow(IP hwnd,int w,int h){
        if(hwnd==Nil || w<=0 || h<=0 || !DeviceHealthy)
            throw new InvalidOperationException("Invalid surface or lost Direct3D device.");
        if(swap!=Nil || screen!=Nil)DetachWindow();
        IP dxgi=Nil,adapter=Nil,factory=Nil;
        try {
            Guid dxgiId=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Guid factoryId=new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
            Check(Marshal.QueryInterface(device,ref dxgiId,out dxgi),"IDXGIDevice");
            Check(Method<GetAdapter>(dxgi,7)(dxgi,out adapter),"GetAdapter");
            Check(Method<FactoryParent>(adapter,6)(adapter,ref factoryId,out factory),"GetParent");
            var desc=new Swap{w=w,h=h,den=1,fmt=87,samples=1,usage=32,buffers=2,window=hwnd,windowed=1,effect=0};
            Check(Method<NewSwapChain>(factory,10)(factory,device,ref desc,out swap),"CreateSwapChain");
            submit=Method<Present>(swap,8);
            Resize(w,h);
        } catch {
            DetachWindow();
            throw;
        } finally {Drop(ref factory);Drop(ref adapter);Drop(ref dxgi);}
    }
}

// A fresh device is loaded offscreen on an independent worker. Its immediate
// context is never shared concurrently. Only the STA may attach an HWND and
// publish the replacement, and only after a successful first frame.
internal sealed class RendererChange {
    const double Interval=45;
    const double InterruptedInterval=2;
    readonly object gate=new object();
    int generation;
    bool working,interrupted;
    Renderer ready;
    Exception wakeFailure;
    internal bool Busy {get{lock(gate)return working;}}
    internal bool Pending {get{lock(gate)return working || ready!=null;}}
    internal volatile bool PreferTiles;
    double due,resumeDue;
    double qualityRetry=InterruptedInterval;

    internal void Invalidate(double now,bool defer){
        Cancel(defer?now+Interval:now);
    }

    // Shell changes and explicit selections replace the schedule. A pause
    // only interrupts an outstanding attempt, never a hardware failure's
    // backoff or a retry that has not started yet.
    internal void CancelForPause(){Cancel(null);}
    void Cancel(double? next){
        Renderer discard;
        lock(gate){
            discard=ready; ready=null; wakeFailure=null;
            if(next.HasValue){
                ++generation;
                due=next.Value;
                qualityRetry=InterruptedInterval;
            }else{
                interrupted=true;
                if(discard!=null)due=resumeDue;
            }
        }
        if(discard!=null)discard.Dispose();
    }

    // Called under gate on the worker, or on the STA during handoff.
    // A stale worker must never overwrite a newer selection's deadline.
    bool CanContinue(int ticket){
        if(ticket!=generation)return false;
        if(!interrupted)return true;
        due=resumeDue;
        return false;
    }

    void Prepare(int ticket,bool hardwareOnly,bool waking,int width,int height){
        lock(gate){
            if(!CanContinue(ticket)){working=false;return;}
        }
        Renderer fresh=null;
        try {
            fresh=new Renderer(IntPtr.Zero,4,4,hardwareOnly,delegate {
                lock(gate)return ticket!=generation || interrupted;
            },PreferTiles,width==7680 && height==2160);
        } catch(OperationCanceledException) {
            lock(gate)CanContinue(ticket);
        } catch(Exception e) {
            if(waking)lock(gate){if(CanContinue(ticket))wakeFailure=e;}
            System.Diagnostics.Trace.WriteLine("Mizube device retry: "+e.Message);
        }
        Complete(ticket,fresh);
    }
    void Complete(int ticket,Renderer fresh){
        lock(gate) {
            if(fresh==null){working=false;return;}
            if(CanContinue(ticket)){ready=fresh;working=false;return;}
        }
        // Do not start another full texture load while freeing this one.
        try{fresh.Dispose();}finally{lock(gate)working=false;}
    }

    // Wake is urgent, unlike an optional WARP/quality upgrade. Share the same
    // worker slot so two complete texture sets can never load concurrently.
    internal Renderer TryWake(IntPtr hwnd,int width,int height,string output,double sample,double sky){
        Renderer fresh;
        int ticket;
        lock(gate){
            if(working)return null;
            if(wakeFailure!=null)throw new InvalidOperationException("Scene reload failed",wakeFailure);
            ticket=generation;
            fresh=ready;ready=null;
            if(fresh==null){
                interrupted=false;
                working=ThreadPool.QueueUserWorkItem(delegate{Prepare(ticket,false,true,width,height);});
                if(!working)throw new InvalidOperationException("Cannot schedule scene reload");
                return null;
            }
        }
        try{
            if(!fresh.MatchesSettings)return null;
            fresh.AttachWindow(hwnd,width,height);
            fresh.SetOutput(output);
            if(!CanContinue(ticket))return null;
            fresh.Draw(sample,sky,false);
            if(!CanContinue(ticket))return null;
            if(!fresh.DeviceHealthy)throw new InvalidOperationException("Device lost while waking");
            // If occluded, hand off once and let the host probe visibility.
            // Discarding here would continuously re-decode the scene.
            var result=fresh;fresh=null;return result;
        }finally{if(fresh!=null)fresh.Dispose();}
    }

    internal Renderer TryFrame(Renderer original,double now,IntPtr hwnd,int width,int height,double sample,double sky){
        bool quality=!original.MatchesSettings;
        if(!quality && (!original.Software || Renderer.ForceSoftware))return null;
        Renderer fresh;
        int ticket;
        lock(gate){
            ticket=generation;
            fresh=ready; ready=null;
            if(fresh==null){
                if(!working && now>=due){
                    due=now+Interval;
                    // A cancelled quality change may already have decoded every
                    // texture. Back off only when another load actually starts.
                    // Repeated visibility changes never slide this deadline.
                    resumeDue=now+(quality?qualityRetry:InterruptedInterval);
                    if(quality)qualityRetry=Math.Min(Interval,qualityRetry*2);
                    interrupted=false;
                    // A quality change on WARP may stay on WARP. A hardware
                    // retry must never spend seconds constructing a second WARP.
                    bool hardwareOnly=!original.Software || !quality;
                    int request=ticket;
                    working=ThreadPool.QueueUserWorkItem(delegate{Prepare(request,hardwareOnly,false,width,height);});
                }
                return null;
            }
        }
        try{
            if(fresh.MatchesSettings){
                fresh.AttachWindow(hwnd,width,height);
                fresh.SetOutput(original.SelectedOutput);
                fresh.InheritPlan35(original);
                if(CanContinue(ticket)){
                    fresh.Draw(sample,sky,true);
                    if(CanContinue(ticket) && fresh.DeviceHealthy){
                        if(!fresh.Occluded){
                            due=now+Interval;
                            return fresh;
                        }
                        if(!quality)due=resumeDue;
                    }
                }
            }
        }catch(Exception e){
            System.Diagnostics.Trace.WriteLine("Mizube device handoff: "+e.Message);
        }
        fresh.Dispose();
        return null;
    }
}
