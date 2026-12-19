using System;
using System.Reflection;

public sealed unsafe partial class Renderer {
    static void VerifyPlate65(string name,bool mask){
        using(var image=new Decoded()){
            image.ReadImage(Assembly.GetExecutingAssembly(),name,false);
            var b=image.data;
            Require37(b.Width==7680 && b.Height==2160,"Layer dimensions "+name);
            for(int y=Bank64;y<b.Height;y++){
                byte* row=(byte*)b.Scan0+y*b.Stride;
                int end=y<WaterY64?b.Width:WaterX64;
                for(int x=0;x<end;x++){
                    if(mask?(y>=960 && row[4*x+2]!=0):row[4*x+3]!=255)
                        throw new InvalidOperationException("Non-static bank at "+x+","+y+" in "+name);
                }
            }
        }
    }
    internal static void TestLayers65(){
        VerifyPlate65("plate.png",false);
        VerifyPlate65("matte.png",true);
        Require37(Protect64(6) && Protect64(74) && Protect64(48) && !Protect64(25),"Train, gate, shore protection");
        var c=new WaterClock64();
        int reused=0;
        for(int i=0;i<120;i++){
            double s=25+i/120.0;
            if(c.Next(s,s,false)==Water64.Reuse)reused++;
        }
        Require37(reused==58,"120 Hz water cadence");
        Require37(c.Next(26,26,true)==Water64.Live && c.Next(25,25,false)==Water64.Live,"Protected or reversed clock");
        for(int i=0;i<60;i++)
            Require37(c.Next(26+i/60.0,26+i/60.0,false)==Water64.Live,"60 Hz water cache should stay off");
        bool hardware=ForceSoftware,old=EfficientGraphics,bc=UseBc7;
        try{
            ForceSoftware=true;EfficientGraphics=true;UseBc7=false;
            using(var r=new Renderer(IntPtr.Zero,7680,2160,false,null,false)){
                r.Software=false;
                try{
                    r.Draw(25,false);
                    byte[] reference=r.Capture();
                    Require37(r.plate64==Nil && r.water64==Nil,"Export must bypass layers");
                    r.forceLayers64=true;
                    for(int j=4;j>0;j--)r.clock64.Next(25-j/120.0,25-j/120.0,false);
                    r.Draw(25,false);
                    byte[] frame=r.Capture();
                    Require37(r.banks64==1 && r.water64!=Nil && Same41(reference,frame),"Fresh layer pixels");
                    double next=25+1.0/120;
                    r.Draw(next,false);r.Capture(frame);
                    Require37(r.hits64==1,"Water reuse");
                    r.Draw(next+.005,next+.018,false);
                    Require37(r.hits64==1,"Weather seek");
                    r.forceLayers64=false;
                    r.Draw(next,false);r.Capture(reference);
                    Require37(r.water64==Nil && r.plate64==Nil,"Layer release");
                    int changed=0;
                    for(int i=0;i<frame.Length;i++){
                        if(frame[i]==reference[i])continue;
                        int pixel=i/4;
                        if(pixel/7680<WaterY64 || pixel%7680<WaterX64 || i%4==3)
                            throw new InvalidOperationException("Water reuse escaped its bounds at "+pixel);
                        changed++;
                    }
                    Require37(changed>0,"Expected a measurable water update");
                    r.Draw(7,false);r.Capture(reference);
                    r.forceLayers64=true;
                    r.Draw(7,false);r.Capture(frame);
                    Require37(Same41(reference,frame) && r.water64==Nil,"Train and mirror pixels");
                    Console.WriteLine("PASS RC64 native bank, sky and train byte equality; 120 Hz water reuses="+reused+"; changed water channels="+changed);
                }finally{r.Software=true;}
            }
        }finally{ForceSoftware=hardware;EfficientGraphics=old;UseBc7=bc;}
    }
}
