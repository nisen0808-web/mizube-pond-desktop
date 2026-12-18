using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// Inputs for the paired scanners. NativeName uses the same private native
// window for the two class-name calls. Geometry and DWM data are scripted.
class WindowInputs {
    protected const int Layered=0x80000, NoRedirect=0x200000, Transparent=0x20, NoActivate=0x08000000;
    protected static readonly IntPtr Z=IntPtr.Zero, Root=new IntPtr(-1);
    protected struct RC {public int l,t,r,b;}
    protected struct W {
        public string name;
        public int style,flags,region;
        public Rectangle box,frame,shape;
    }
    protected static W[] windows;
    protected static IntPtr NativeName;
    protected static int reads,classes,dwm,clip,surfaces,alphaReads;
    protected static int failAt,nestAt;
    protected static Action nested;
    protected static readonly Rectangle Work=new Rectangle(-120,45,768,216);
    protected static W Make(Rectangle r,int style){
        return new W{name="App",box=r,frame=r,style=style,shape=new Rectangle(Point.Empty,r.Size)};
    }
    static RC Rect(Rectangle r){return new RC{l=r.Left,t=r.Top,r=r.Right,b=r.Bottom};}
    static int Id(IntPtr h){return (int)h-1;}
    protected static IntPtr GetWindow(IntPtr h,int direction){
        if(direction!=3)throw new Exception("direction");
        int next=h==Root?1:(int)h+1;
        return next<=windows.Length?new IntPtr(next):Z;
    }
    protected static bool IsWindowVisible(IntPtr h){
        reads++;
        if((int)h==failAt)throw new InvalidOperationException("injected");
        if((int)h==nestAt){nestAt=0;nested();}
        return (windows[Id(h)].flags&1)==0;
    }
    protected static bool IsIconic(IntPtr h){return (windows[Id(h)].flags&2)!=0;}
    protected static bool GetWindowRect(IntPtr h,out RC r){
        r=Rect(windows[Id(h)].box);return (windows[Id(h)].flags&4)==0;
    }
    protected static int GetWindowLong(IntPtr h,int index){return windows[Id(h)].style;}
    [DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int OldName(IntPtr h,StringBuilder s,int length);
    [DllImport("user32.dll",EntryPoint="GetClassNameW",ExactSpelling=true)]
    static extern unsafe int NewName(IntPtr h,char* s,int length);
    protected static string Class(IntPtr h){
        classes++;
        if(NativeName!=Z){var s=new StringBuilder(128);OldName(NativeName,s,s.Capacity);return s.ToString();}
        string name=windows[Id(h)].name;
        return name==null || name.Length<128?name:name.Substring(0,127);
    }
    protected static unsafe int ReadClass28(IntPtr h,char* s,int length){
        classes++;
        if(NativeName!=Z)return NewName(NativeName,s,length);
        string name=windows[Id(h)].name;
        int n=name==null?0:Math.Min(name.Length,length-1);
        for(int i=0;i<n;i++)s[i]=name[i];
        s[n]='\0';
        return n;
    }
    protected static int CloakState(IntPtr h,int key,out int value,int bytes){
        dwm++;int f=windows[Id(h)].flags;value=f&8;return f&16;
    }
    protected static int WindowFrame(IntPtr h,int key,out RC r,int bytes){
        dwm++;r=Rect(windows[Id(h)].frame);return windows[Id(h)].flags&32;
    }
    protected static int GetWindowRgnBox(IntPtr h,out RC r){
        clip++;r=Rect(windows[Id(h)].shape);return windows[Id(h)].region;
    }
    protected static uint GetCurrentProcessId(){return 1;}
    protected static uint Pid(IntPtr h){
        surfaces++;int f=windows[Id(h)].flags;return (f&64)!=0?1u:(f&128)!=0?0u:2u;
    }
    protected static bool GetLayeredWindowAttributes(IntPtr h,out uint key,out byte alpha,out uint flags){
        alphaReads++;int f=windows[Id(h)].flags;key=0;alpha=(byte)((f&256)!=0?0:255);
        flags=(f&512)!=0?0u:2u;return (f&1024)==0;
    }
}

sealed class Compare28 : WindowInputs {
    const int Tool=0x80,ForceApp=0x40000;
    delegate bool Scan(IntPtr root,Rectangle rect,bool apps,bool quit,out bool mostly,out bool any);
    static readonly Scan Old=Before.ScanWindows, New=After.ScanWindows;
    static int pairs;
    static void Check(bool pass,string msg){if(!pass)throw new Exception(msg);}
    static int Read(Scan scan,bool apps,bool quit){
        bool mostly,any;
        bool full=scan(Root,Work,apps,quit,out mostly,out any);
        return (full?1:0)|(mostly?2:0)|(any?4:0);
    }
    static void Pair(){
        for(int mask=0;mask<4;mask++){
            bool apps=(mask&1)!=0,quit=(mask&2)!=0;
            reads=classes=dwm=clip=surfaces=alphaReads=0;
            int a=Read(Old,apps,quit);
            int v=reads,c=classes,d=dwm,r=clip,p=surfaces,t=alphaReads;
            reads=classes=dwm=clip=surfaces=alphaReads=0;
            int b=Read(New,apps,quit);
            if(reads!=v || classes>c || dwm>d || clip>r || surfaces!=p || alphaReads!=t)
                throw new Exception("query count regression at "+pairs);
            if(a!=b)throw new Exception("mismatch at pair "+pairs+" "+a+" vs "+b);
            pairs++;
        }
    }
    static void Decisions(){
        string[] names={null,"","WorkerW","Progman","SHELLDLL_DefView","Shell_TrayWnd",
            "Shell_SecondaryTrayWnd","#32768","tooltips_class32","App","App","App","App","App",
            "Shell_TrayWndX","workerw","工具窗口☀",new string('A',180)};
        int[] styles={0,Tool,Layered,Layered|Tool,Tool|ForceApp,ForceApp|Tool|Layered,NoRedirect,Transparent,NoActivate,Tool|NoRedirect};
        foreach(var name in names)foreach(int style in styles)foreach(int f in new[]{0,1,2,4,8,16,32,64,128,256,768,1280}){
            windows=new W[]{Make(Work,style)};
            windows[0].name=name;windows[0].flags=f;Pair();
        }
        var rnd=new Random(281203);
        for(int trial=0;trial<10000;trial++){
            windows=new W[rnd.Next(1,65)];
            for(int i=0;i<windows.Length;i++){
                Rectangle box=new Rectangle(rnd.Next(-900,900),rnd.Next(-180,350),rnd.Next(0,880),rnd.Next(0,280));
                var w=Make(box,styles[rnd.Next(styles.Length)]);
                w.name=names[rnd.Next(names.Length)];
                w.region=rnd.Next(4);w.flags=rnd.Next(4)==0?rnd.Next(2048):0;
                if(i%3==0)w.frame.Inflate(-5,-4);
                if(i%5==0)w.shape.Inflate(-6,-6);
                windows[i]=w;
            }
            Pair();
        }
        // An opaque tool preceding a small app can determine whether the
        // clear-confirmation timer starts. Do not reorder these windows.
        var small=new Rectangle(0,80,200,100);
        windows=new[]{Make(Work,Tool),Make(small,0)};
        Pair();Check(Read(New,true,true)==1,"fully covered tool before application");
        Array.Reverse(windows);Pair();Check(Read(New,true,true)==4,"application first");
        windows=new[]{Make(new Rectangle(Work.Left,Work.Top,Work.Width-1,Work.Height),Tool)};
        Pair();Check(Read(New,true,true)==2,"one pixel gap");
        windows=new[]{Make(new Rectangle(Work.Right,Work.Top,1,1),0)};Pair();
        windows[0].box=windows[0].frame=new Rectangle(Work.Right-1,Work.Top,1,1);
        Pair();Check(Read(New,true,true)==4,"one visible pixel");
        windows=new W[513];
        for(int i=0;i<512;i++)windows[i]=Make(small,Layered|Tool);
        windows[512]=Make(Work,0);
        Pair();Check(Read(New,true,true)==0,"512-window bound");
        // Exactly one cut over the fragment cap. No windows remain.
        windows=new W[256];
        for(int i=0;i<windows.Length;i++)windows[i]=Make(new Rectangle(Work.Left+1+i*2,Work.Top,1,Work.Height),Tool);
        Pair();windows=new W[0];Pair();
        Console.WriteLine("PASS identical full/mostly/app results, paired scans="+pairs);
    }
    // The earlier scanner stopped all work once the 257th fragment was made.
    // Keep this intentional difference separate from the paired equivalence set.
    static void Overflow(){
        windows=new W[301];
        for(int i=0;i<300;i++)windows[i]=Make(new Rectangle(Work.Left+1+i*2,Work.Top,1,Work.Height),Tool);
        var pixel=new Rectangle(Work.Right-1,Work.Bottom-1,1,1);
        windows[300]=Make(pixel,0);
        for(int q=0;q<2;q++){
            bool quit=q!=0;
            reads=0;
            Check(Read(Old,true,quit)==0 && reads==256,"reproduce missed application");
            reads=classes=dwm=surfaces=0;
            Check(Read(New,true,quit)==4 && reads==301 && classes==257 && dwm==514 && surfaces==1,"app after cap");
            reads=0;
            Check(Read(New,false,quit)==0 && reads==256,"no extra coverage-only work");
        }
        windows[300]=Make(Work,Tool);
        Check(Read(New,true,true)==0,"no coverage from discarded region data");
        windows[300]=Make(pixel,Layered);windows[300].flags=256;
        Check(Read(New,true,true)==0,"alpha zero after cap");
        windows[300].flags=8;
        Check(Read(New,true,true)==0,"cloaked after cap");
        windows[300]=Make(pixel,Tool|ForceApp);
        Check(Read(New,true,true)==4,"forced application after cap");
        windows[300]=Make(pixel,0);windows[300].name="#32768";
        Check(Read(New,true,true)==0,"menu after cap");
        Array.Resize(ref windows,513);
        for(int i=300;i<512;i++)windows[i]=Make(pixel,Tool);
        windows[512]=Make(pixel,0);
        reads=0;
        Check(Read(New,true,true)==0 && reads==512,"bound even after overflow");
        windows[511]=Make(pixel,0);
        Check(Read(New,true,true)==4,"last permitted window");
        // A grid can hit the budget with far fewer than 256 windows.
        windows=new W[32];
        for(int i=0;i<16;i++)windows[i]=Make(new Rectangle(Work.Left+5+30*i,Work.Top,2,Work.Height),Tool);
        for(int i=0;i<15;i++)windows[16+i]=Make(new Rectangle(Work.Left,Work.Top+3+10*i,Work.Width,2),Tool);
        windows[31]=Make(pixel,0);
        Check(Read(Old,true,false)==0 && Read(New,true,false)==4,"grid hides late application");
        windows=new W[0];
        Check(Read(New,true,true)==0,"empty after overflow");
        Console.WriteLine("PASS fragment limit: grid and stripe layouts reproduced old miss, found 1px app, filtered tools/menu/cloaked/alpha, 512 cap");
    }
    static void Storage(){
        var a=Make(new Rectangle(Work.Left,Work.Top,380,Work.Height),Tool);
        var b=Make(new Rectangle(Work.Left+380,Work.Top,388,Work.Height),Tool);
        windows=new[]{a,b};
        nestAt=2;
        nested=delegate{
            var saved=windows;
            try{windows=new[]{b};Check(Read(New,true,false)==0,"nested result");}
            finally{windows=saved;}
        };
        Check(Read(New,true,false)==1,"nested list sharing");
        failAt=2;
        try{Read(New,true,false);throw new Exception("missing failure");}
        catch(InvalidOperationException e){Check(e.Message=="injected","wrong exception");}
        finally{failAt=0;}
        var field=typeof(After).GetField("freeRegions28",BindingFlags.NonPublic|BindingFlags.Static);
        var parts=(System.Collections.Generic.List<Rectangle>)field.GetValue(null);
        Check(parts!=null && parts.Count==0 && parts.Capacity<=512,"dirty scratch list");
        windows=new[]{b};Pair();
        Check(Read(New,true,false)==0,"stale regions");
        Console.WriteLine("PASS nested query, exception, 512-window cap, bounded/empty scratch storage");
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWindowExW(int style,string name,string caption,int ws,int x,int y,
                                         int w,int h,IntPtr parent,IntPtr menu,IntPtr app,IntPtr p);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    static Func<long> allocated;
    static int sink;
    static long Run(string label,Scan scan,int loops){
        for(int i=0;i<500;i++)sink+=Read(scan,true,true);
        reads=classes=dwm=clip=surfaces=alphaReads=0;
        long before=allocated();
        for(int i=0;i<loops;i++)sink+=Read(scan,true,true);
        long bytes=allocated()-before;
        Console.WriteLine("{0} loops={1} windowVisits={2} classes={3} dwm={4} regions={5} pid={6} alpha={7} managedBytes={8}",
            label,loops,reads,classes,dwm,clip,surfaces,alphaReads,bytes);
        return bytes;
    }
    static void Measure(string label,int loops){
        Pair();
        long oldBytes=Run("RC27 "+label,Old,loops);
        int visits=reads,prior=dwm,pids=surfaces,attrs=alphaReads;
        long newBytes=Run("RC28 "+label,New,loops);
        Check(reads==visits && dwm<=prior && surfaces==pids && alphaReads==attrs,"additional queries");
        if(label=="mixed")Check(dwm<prior,"no skipped calls");
        Check(oldBytes>0 && newBytes<oldBytes/10,"allocation regression: "+label);
    }
    static void Benchmark(){
        // The same real Win32 class name and the same geometry are used by
        // both scans. This message-only HWND has no pixels and no visible UI.
        NativeName=CreateWindowExW(0,"STATIC","",0,0,0,1,1,new IntPtr(-3),Z,Z,Z);
        Check(NativeName!=Z,"message-only window creation");
        try{
            Check(Class(Root).Length>0,"class name read failed");
            var m=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",BindingFlags.Public|BindingFlags.Static);
            if(m!=null)allocated=(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),m);
            else{
                AppDomain.MonitoringIsEnabled=true;
                allocated=delegate{return AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;};
            }
            Console.WriteLine(m==null?"Counter: allocated bytes in isolated AppDomain":"Counter: thread allocated bytes");
            var frame=new Rectangle(0,50,96,84);
            windows=new[]{Make(frame,0)};
            Check(Read(New,true,true)==4 && Read(Old,true,true)==4,"native name");
            Measure("single",12000);
            windows=new W[13];
            for(int i=0;i<12;i++){
                windows[i]=Make(frame,i%3==0?Tool:i%3==1?Tool|Layered:Layered);
                if(i%3==2)windows[i].flags=256;
            }
            windows[12]=Make(frame,0);
            Measure("mixed",12000);
            for(int i=0;i<12;i++){windows[i]=Make(frame,Layered);windows[i].flags=8;}
            Measure("cloaked",12000);
            windows[0]=Make(Work,Tool);
            Check(Read(New,true,true)==1 && Read(Old,true,true)==1,"opaque tool");
            Measure("opaque",12000);
            Console.WriteLine("PASS isolated scanner measurements; no CPU or power extrapolation, sink="+sink);
        }finally{DestroyWindow(NativeName);NativeName=Z;}
    }
    [STAThread]static void Main(){
        Decisions();Overflow();Storage();Benchmark();
    }
}
