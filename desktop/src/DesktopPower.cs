using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The notification window is independent of the Explorer-owned parent.
// All notifications are consumed on the same STA as the animation clock.
internal sealed class DesktopPower : NativeWindow, IDisposable {
    static readonly Guid DisplayState=new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");
    const int WmSession=0x02B1, WmPower=0x0218, SettingChanged=0x8013;
    const int Suspend=4, ResumeCritical=6, ResumeSuspend=7, ResumeAutomatic=0x12;
    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus {
        public byte ac,battery,remaining,saver;
        public uint seconds,full;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr window,ref Guid id,uint flags);
    [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr token);
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr window,int scope);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int session,int info,out IntPtr data,out int size);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr data);
    IntPtr displayToken;
    bool registered,locked,disconnected,off,sleeping;
    internal Action OnSuspend;
    // Poll normally if either notification source failed registration.
    // A session notification can be lost while the machine is suspended.
    // Reuse the WTS state reader. Never clear a physical display blocker here.
    internal void RecheckSession27(){
        if(!off && !sleeping && (locked || disconnected))ReadInitialLock();
    }
    internal bool SaverSignalsReady26 {get{return registered && displayToken!=IntPtr.Zero;}}
    public bool Hidden {get{return locked || disconnected || off || sleeping;}}
    public bool Changed {get; private set;}
    // All reads and power notifications run on the desktop STA. Keep
    // session/registration checks eager. Collapse only periodic battery reads
    // while nobody needs a frame limit. Never retry a failed call per frame.
    int limit29;
    bool sampled29,limitDue29;
    public int Limit {
        get{
            if(limitDue29)ReadLimit29();
            return limit29;
        }
        private set{limit29=value;}
    }
    void ReadLimit29(){
        limitDue29=false;
        sampled29=true;
        PowerStatus s;
        if(GetSystemPowerStatus(out s))Limit=BatteryLimit(s.ac,s.saver);
    }
    public static int BatteryLimit(byte ac,byte saver) {
        return saver==1 ? 30 : ac==0 ? 60 : 0;
    }
    public static int EffectiveCap(int chosen,int limit){
        if(limit==0)return chosen;
        return chosen==0 ? limit : Math.Min(chosen,limit);
    }
    public DesktopPower(){
        CreateHandle(new CreateParams{Caption="Mizube Display Events",ExStyle=0x08000080,Style=unchecked((int)0x80000000)});
        Register();
        ReadInitialLock();
        Survey();
    }
    void Register(){
        if(!registered)registered=WTSRegisterSessionNotification(Handle,0);
        if(displayToken==IntPtr.Zero){
            Guid id=DisplayState;
            displayToken=RegisterPowerSettingNotification(Handle,ref id,0);
        }
    }
    void ReadInitialLock(){
        IntPtr data;int size;
        // WTSInfoEx, current session. x64 level-1 union starts at byte 8.
        if(!WTSQuerySessionInformationW(IntPtr.Zero,-1,25,out data,out size))return;
        try{
            if(size<20 || Marshal.ReadInt32(data)!=1)return;
            int flags=Marshal.ReadInt32(data,16);
            if(flags==0||flags==1)locked=flags==0;
            disconnected=Marshal.ReadInt32(data,12)==4;
        }finally{WTSFreeMemory(data);}
    }
    public void Survey(){
        bool urgent29=Changed || !sampled29;
        Changed=false;
        bool refreshSession=!registered;
        if(refreshSession || displayToken==IntPtr.Zero)Register();
        if(refreshSession)ReadInitialLock();
        limitDue29=true;
        if(urgent29)ReadLimit29();
    }
    // A suspend and its corresponding resume can both be dispatched before
    // Application.Idle runs. Freeze the clock on entry, but let the render
    // loop resume it only after all independent blockers are gone.
    void Notify(bool wasHidden){
        Changed=true;
        if(!wasHidden && Hidden && OnSuspend!=null)OnSuspend();
    }
    internal void Session(int code){
        bool wasHidden=Hidden;
        switch(code){
            case 1:case 3: disconnected=false;break;
            case 2:case 4: disconnected=true;break;
            case 7: locked=true;break;
            case 8: locked=false;break;
            default:return;
        }
        Notify(wasHidden);
    }
    internal void Display(int state){
        if(state<0 || state>2)return;
        bool wasHidden=Hidden;
        off=state==0;Notify(wasHidden);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==WmSession)Session(m.WParam.ToInt32());
        if(m.Msg==WmPower){
            int code=m.WParam.ToInt32();
            if(code==SettingChanged && m.LParam!=IntPtr.Zero){
                var id=(Guid)Marshal.PtrToStructure(m.LParam,typeof(Guid));
                if(id==DisplayState && Marshal.ReadInt32(m.LParam,16)==4)
                    Display(Marshal.ReadInt32(m.LParam,20));
            }else if(code==Suspend || code==ResumeCritical || code==ResumeSuspend || code==ResumeAutomatic){
                bool wasHidden=Hidden;
                sleeping=code==Suspend;
                Notify(wasHidden);
                m.Result=new IntPtr(1);return;
            }else if(code==10)Changed=true;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){
        OnSuspend=null;
        if(displayToken!=IntPtr.Zero)UnregisterPowerSettingNotification(displayToken);
        displayToken=IntPtr.Zero;
        if(registered)WTSUnRegisterSessionNotification(Handle);
        registered=false;
        if(Handle!=IntPtr.Zero)DestroyHandle();
    }
}
