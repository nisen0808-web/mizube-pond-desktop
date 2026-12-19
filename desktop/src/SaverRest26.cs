using System;
using System.Runtime.InteropServices;
using System.Threading;

// Sleep on the existing manual-reset Stop event and the GUI message queue.
// No thread, secondary timer or named kernel object is created here.
internal static class SaverRest26 {
    const uint AllInput=0x04FF, InputAvailable=4;
    const uint TimedOut=258;
    [DllImport("user32.dll",ExactSpelling=true)]
    static extern uint MsgWaitForMultipleObjectsEx(uint count,ref IntPtr handle,
                                                   uint ms,uint mask,uint flags);

    // Only used by the wallpaper STA. The menu event auto-resets and must
    // remain for Step to consume. Stop stays signalled until the host exits.
    internal static bool Wait(EventWaitHandle stop){return WaitCore(stop,1000);}
    internal static bool WaitDark27(EventWaitHandle stop){return WaitCore(stop,5000);}
    internal static bool WaitIdle31(EventWaitHandle stop,uint ms){return WaitCore(stop,ms);}
    static bool WaitCore(EventWaitHandle stop,uint timeoutMs){
        if(stop==null)return false;
        try{
            var safe=stop.SafeWaitHandle;
            bool held=false;
            try{
                safe.DangerousAddRef(ref held);
                if(!held || safe.IsInvalid)return false;
                IntPtr raw=safe.DangerousGetHandle();
                uint result=MsgWaitForMultipleObjectsEx(1,ref raw,timeoutMs,AllInput,InputAvailable);
                return result==0 || result==1 || result==TimedOut;
            }finally{
                if(held)safe.DangerousRelease();
            }
        }catch(ObjectDisposedException){return false;}
    }
}
