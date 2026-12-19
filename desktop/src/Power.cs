using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A hidden window that receives session and power notifications, so the
// desktop can stop drawing while locked, disconnected or with the display off,
// and lower its frame rate on battery or in energy saver.
internal sealed class Power : NativeWindow, IDisposable
{
    static readonly Guid Display=new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
    static readonly Guid Source=new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
    static readonly Guid BatterySaver=new Guid("e00958c0-c213-4ace-ac77-fecced2eeea5");
    static readonly Guid EnergySaver=new Guid("550e8400-e29b-41d4-a716-446655440000");
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr RegisterPowerSettingNotification(IntPtr h,ref Guid setting,int flags);
    [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr handle);
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr h,int flags);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    readonly IntPtr[] registrations=new IntPtr[4];
    bool session;

    public bool Locked {get;private set;}
    public bool Disconnected {get;private set;}
    public bool DisplayOff {get;private set;}
    public bool OnBattery {get;private set;}
    bool batterySaver,energySaver;
    public bool Saving {get{return batterySaver||energySaver;}}
    // Asleep: nothing on screen is visible to the user.
    public bool Asleep {get{return Locked||Disconnected||DisplayOff;}}
    public bool Economy {get{return OnBattery||Saving;}}
    public event Action Changed;

    public Power() {
        CreateHandle(new CreateParams{Caption="Mizube Desktop power",ExStyle=0x80});
        var ids=new[]{Display,Source,BatterySaver,EnergySaver};
        for(int i=0;i<ids.Length;i++) {
            Guid id=ids[i];
            // Unknown settings (energy saver before Windows 11) are refused, which is fine.
            try{registrations[i]=RegisterPowerSettingNotification(Handle,ref id,0);}catch(EntryPointNotFoundException){}
        }
        try{session=WTSRegisterSessionNotification(Handle,0);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }

    protected override void WndProc(ref Message m) {
        if(m.Msg==0x2B1) { // WM_WTSSESSION_CHANGE
            int code=m.WParam.ToInt32();
            if(code==7)Locked=true;
            else if(code==8)Locked=false;
            else if(code==2||code==4)Disconnected=true;
            else if(code==1||code==3)Disconnected=false;
            Raise();
        } else if(m.Msg==0x218 && m.WParam.ToInt64()==0x8013 && m.LParam!=IntPtr.Zero) { // PBT_POWERSETTINGCHANGE
            var id=(Guid)Marshal.PtrToStructure(m.LParam,typeof(Guid));
            int length=Marshal.ReadInt32(m.LParam,16);
            int value=length>=4?Marshal.ReadInt32(m.LParam,20):length>=1?Marshal.ReadByte(m.LParam,20):0;
            if(id==Display)DisplayOff=value==0;
            else if(id==Source)OnBattery=value!=0;
            else if(id==BatterySaver)batterySaver=value!=0;
            else if(id==EnergySaver)energySaver=value!=0;
            Raise();
            m.Result=new IntPtr(1);
            return;
        } else if(m.Msg==0x218 && m.WParam.ToInt64()==0x12) { // PBT_APMRESUMEAUTOMATIC
            Raise();
        }
        base.WndProc(ref m);
    }
    void Raise(){var h=Changed;if(h!=null)h();}

    public void Dispose() {
        for(int i=0;i<registrations.Length;i++)
            if(registrations[i]!=IntPtr.Zero){UnregisterPowerSettingNotification(registrations[i]);registrations[i]=IntPtr.Zero;}
        if(Handle!=IntPtr.Zero) {
            if(session){WTSUnRegisterSessionNotification(Handle);session=false;}
            DestroyHandle();
        }
    }
}
