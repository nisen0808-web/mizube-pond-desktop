// Compile against Mizube.exe. No wall attachment, login changes or OS power changes.
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Power31 {
    const BindingFlags Any=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance;
    static readonly Type Power=typeof(Host).Assembly.GetType("DesktopPower");
    const int Occluded=0x087A0001;
    static int checks,submits,flags,result;
    static int FakePresent(IntPtr chain,int sync,int options){
        Check(sync==0,"immediate");
        flags=options;++submits;return result;
    }
    static void Check(bool ok,string test){
        if(!ok)throw new Exception(test);
        ++checks;
    }
    static object Call(object target,string name,params object[] args){
        var t=target as Type??target.GetType();
        return t.GetMethod(name,Any).Invoke(target is Type?null:target,args);
    }
    static object Field(object target,string name){
        return target.GetType().GetField(name,Any).GetValue(target);
    }
    static void Put(object target,string name,object value){
        target.GetType().GetField(name,Any).SetValue(target,value);
    }
    static bool Covers(Rectangle box,int style=0,bool cloaked=false){
        return (bool)Call(typeof(Host),"CoversWorkArea",new Rectangle(-1920,0,1920,1040),box,style,cloaked);
    }
    static bool Hidden(object power){ return (bool)Power.GetProperty("Hidden").GetValue(power,null); }
    static void Session(NativeWindow window,int code){
        var m=Message.Create(window.Handle,0x02B1,new IntPtr(code),IntPtr.Zero);
        Call(window,"WndProc",m);
    }
    static void ScreenState(NativeWindow window,int code){
        var p=Marshal.AllocHGlobal(24);
        try{
            Marshal.StructureToPtr(new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47"),p,false);
            Marshal.WriteInt32(p,16,4);Marshal.WriteInt32(p,20,code);
            var m=Message.Create(window.Handle,0x0218,new IntPtr(0x8013),p);
            Call(window,"WndProc",m);
        }finally{Marshal.FreeHGlobal(p);}
    }
    [STAThread] static void Main(){
        var area=new Rectangle(-1920,0,1920,1040);
        Check(Covers(area),"maximized");
        Check(Covers(new Rectangle(-1920,0,1920,1080)),"full");
        Check(!Covers(new Rectangle(0,0,1920,1080)),"wrong monitor");
        Check(!Covers(new Rectangle(-1920,0,1919,1040)),"gap");
        foreach(int style in new[]{0x80000,0x20,0x8000000})Check(!Covers(area,style),"overlay");
        Check(!Covers(area,0,true),"cloaked");
        foreach(int ac in new[]{0,1,255})foreach(int saver in new[]{0,1})foreach(int cap in new[]{0,60,120,144,240}){
            int lim=(int)Call(Power,"BatteryLimit",(byte)ac,(byte)saver);
            int effective=(int)Call(Power,"EffectiveCap",cap,lim);
            int expected=saver==1?30:ac==0?60:cap;
            Check(effective==expected,"temporary cap");
        }
        var type=typeof(Host).GetNestedType("Runner",Any);
        var player=typeof(Host).GetNestedType("Player",Any);
        using(var run=(IDisposable)Activator.CreateInstance(type,Any,null,new object[]{true,null,null},null)){
            var win=(Form)Activator.CreateInstance(player,Any,null,new object[]{run},null);
            Put(run,"win",win);
            var view=(Panel)Field(win,"surface");
            view.Dock=DockStyle.None;view.Size=new Size(640,180);
            Call(run,"Load",view.Handle,640,180);
            var r=Field(run,"renderer");
            var method=typeof(Renderer).GetField("submit",Any);
            method.SetValue(r,Delegate.CreateDelegate(method.FieldType,typeof(Power31).GetMethod("FakePresent",Any)));
            var power=(NativeWindow)Activator.CreateInstance(Power);
            Put(run,"power",power);
            Console.WriteLine("WTS registered={0}, display registered={1}",Field(power,"registered"),(IntPtr)Field(power,"displayToken")!=IntPtr.Zero);
            Session(power,8);ScreenState(power,1);
            Check(!Hidden(power),"awake");
            Call(run,"Toggle");
            Session(power,7);ScreenState(power,0);Session(power,8);
            Call(run,"Step");
            Check(Hidden(power) && (bool)Field(run,"suspended") && submits==0,"display still off");
            double t=(double)Field(run,"position");
            Session(power,7);ScreenState(power,1);Call(run,"Step");
            Check(Hidden(power) && submits==0,"locked on lit monitor");
            Session(power,8);ScreenState(power,2);Call(run,"Step");
            Check(!Hidden(power) && (bool)Field(run,"paused") && !(bool)Field(run,"suspended"),"preserve pause");
            Check((double)Field(run,"position")==t && submits==1,"single refresh");
            Call(run,"Step");Check(submits==1,"still paused");
            Call(run,"Toggle");
            result=Occluded;Call(run,"Step");
            Check(submits==2 && flags==0 && (bool)Field(run,"suspended"),"enter idle");
            Put(run,"nextProbe",Double.MaxValue);Call(run,"Step");
            Check(submits==2,"probe deadline");
            Put(run,"nextProbe",0.0);Call(run,"Step");
            Check(submits==3 && flags==1 && (bool)Field(run,"suspended"),"test only");
            Put(run,"covered",true);Put(run,"poll",Double.MaxValue);Put(run,"nextProbe",0.0);
            Call(run,"Step");Check(submits==3,"no test behind cover");
            Put(run,"covered",false);result=0;Call(run,"Step");
            Check(submits==5 && flags==0 && !(bool)Field(run,"suspended"),"test then resume");
            // Drive the desktop pause gate on our private test surface. No
            // system focus changes, simulated window pause and Present counter.
            int start=submits;
            Put(run,"windowPaused",true);
            Call(run,"Step");
            double still=(double)Field(run,"position"),sky=(double)Field(run,"skyPosition");
            Put(run,"baseTime",(double)Field(run,"baseTime")-600);
            for(int i=0;i<4;i++)Call(run,"Step");
            Check(submits==start && (bool)Field(run,"suspended"),"window pause stops all submissions");
            Check((double)Field(run,"position")==still && (double)Field(run,"skyPosition")==sky,"both clocks held");
            Put(run,"needsStill",true);Put(run,"covered",true);
            Call(run,"Step");
            Check(submits==start,"no first frame under full cover");
            Put(run,"covered",false);Call(run,"Step");Call(run,"Step");
            Check(submits==start+1 && (bool)Field(run,"suspended"),"one still on newly exposed surface");
            Put(run,"windowPaused",false);Call(run,"Step");
            Check(submits==start+2 && !(bool)Field(run,"suspended"),"back to desktop resumes");
            Check((double)Field(run,"position")==still && (double)Field(run,"skyPosition")==sky,"no jump");
            Call(run,"Toggle");Put(run,"windowPaused",true);Call(run,"Step");
            Put(run,"windowPaused",false);Call(run,"Step");Call(run,"Step");
            Check((bool)Field(run,"paused") && submits==start+3,"manual pause preserved");
            Call(run,"Toggle");
            Console.WriteLine("PASS window pause gate: 0 submissions while held, 1 still on exposure, 600s freeze, manual pause");
            result=Occluded;Put(run,"dirty",true);Call(run,"Step");
            result=unchecked((int)0x887A0005);Put(run,"nextProbe",0.0);
            bool failed=false;
            try{Call(run,"Step");}catch(TargetInvocationException ex){failed=ex.InnerException is InvalidOperationException;}
            Check(failed,"device failure must reach recovery");
        }
        Console.WriteLine("PASS Power31: {0} checks",checks);
    }
}
