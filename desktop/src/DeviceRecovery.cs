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
        Drop(ref readback);Drop(ref rt);Drop(ref screen);Drop(ref swap);
        Method<Reset>(context,111)(context); // ID3D11DeviceContext::Flush
        submit=null; width=height=0; Occluded=false;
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
    readonly object gate=new object();
    int generation;
    bool working,loadingSettings;
    Renderer ready;
    double due;

    internal void Invalidate(double now,bool defer){
        CancelForPause();
        due=defer?now+Interval:now;
    }

    // A hidden/paused desktop must not commit a queued renderer. Preserve
    // the hardware retry deadline across short pauses, even if it passes
    // while hidden. A cancelled user selection may restart at once instead.
    internal void CancelForPause(){
        Renderer discard;
        lock(gate){
            ++generation;
            discard=ready; ready=null;
            if(loadingSettings && (working || discard!=null))due=0;
            loadingSettings=false;
        }
        if(discard!=null)discard.Dispose();
    }

    void Prepare(int ticket,bool hardwareOnly){
        Renderer fresh=null;
        try {
            fresh=new Renderer(IntPtr.Zero,4,4,hardwareOnly);
        } catch(Exception e) {
            System.Diagnostics.Trace.WriteLine("Mizube device retry: "+e.Message);
        }
        lock(gate) {
            working=false;
            if(ticket==generation){ready=fresh;fresh=null;}
        }
        if(fresh!=null)fresh.Dispose();
    }

    internal Renderer TryFrame(Renderer original,double now,IntPtr hwnd,int width,int height,double sample,double sky){
        bool quality=!original.MatchesSettings;
        if(!quality && (!original.Software || Renderer.ForceSoftware))return null;
        Renderer fresh;
        lock(gate){
            fresh=ready; ready=null;
            if(fresh==null){
                if(!working && now>=due){
                    int ticket=generation;
                    due=now+Interval;
                    // A quality change on WARP may stay on WARP. A hardware
                    // retry must never spend seconds constructing a second WARP.
                    bool hardwareOnly=!original.Software || !quality;
                    loadingSettings=quality;
                    working=ThreadPool.QueueUserWorkItem(delegate{Prepare(ticket,hardwareOnly);});
                }
                return null;
            }
        }
        try{
            if(fresh.MatchesSettings){
                fresh.AttachWindow(hwnd,width,height);
                fresh.SyncInterval=original.SyncInterval;
                fresh.SetOutput(original.SelectedOutput);
                fresh.Draw(sample,sky,true);
                if(!fresh.Occluded && fresh.DeviceHealthy){
                    due=now+Interval;
                    return fresh;
                }
            }
        }catch(Exception e){
            System.Diagnostics.Trace.WriteLine("Mizube device handoff: "+e.Message);
        }
        fresh.Dispose();
        return null;
    }
}
