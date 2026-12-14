// CPU only. Simulated wake times are independent of the schedule under test.
using System;
using System.Reflection;

class PhaseTest {
    delegate double Adjust(double next,double period,double wake,bool even,bool secondary,bool waited,double elapsed,double previous=0);
    static readonly Adjust Align=(Adjust)Delegate.CreateDelegate(typeof(Adjust),
        typeof(Host).GetMethod("AlignDeadline",BindingFlags.Static|BindingFlags.NonPublic));
    static void Check(bool valid,string label){ if(!valid)throw new Exception(label); }

    static double Exercise(double hz,int divisor,int ppm,bool jitter){
        double period=divisor/hz, actual=period/(1+ppm*1e-6);
        double deadline=0, maxError=0, previous=0;
        int frames=(int)Math.Round(1800/period);
        for(int i=1;i<=frames;i++){
            double ideal=actual*i;
            double disturbance=jitter?period*((i%2==0?.012:-.012)+(i%71==0?.32:0)):0;
            double wake=ideal+disturbance;
            bool complete=!jitter || i%171!=0;
            double elapsed=.88*actual+disturbance;
            double planned=deadline+period;
            deadline=Align(planned,period,wake,true,false,complete,elapsed,previous);
            previous=complete?wake:0;
            if(!complete)Check(deadline==planned,"failed wait changed deadline");
            Check(Math.Abs(deadline-planned)<=.0010001*period,"unbounded primary correction");
            maxError=Math.Max(maxError,Math.Abs(deadline-ideal)/period);
        }
        Check(maxError<(jitter?.025:.002),"excess primary phase error "+maxError+" at "+hz+" Hz");
        return maxError;
    }
    static void Reacquire(double initial,int ppm){
        const double period=1.0/120;
        double deadline=1,prev=0,wake=0;
        for(int i=1;i<=1800;i++){
            wake=1+period*(initial+i/(1+ppm*1e-6));
            double planned=deadline+period;
            double elapsed=Math.Min(1,1+(wake-planned)/period)*period-.0001;
            deadline=Align(planned,period,wake,true,false,true,elapsed,prev);
            if(i==1)Check(deadline==planned,"do not follow a single outlier");
            Check(Math.Abs(deadline-planned)<=.001001*period,"relock rate");
            prev=wake;
        }
        Check(Math.Abs(deadline-wake)<.002*period,"persistent phase offset");
    }
    static int Main(){
        const double p=.01;
        foreach(bool secondary in new[]{false,true}){
            Check(Align(1,p,1.001,false,secondary,true,p)==1,"fixed cadence");
            Check(Align(1,p,1.001,true,secondary,false,p)==1,"failed wait");
            Check(Align(1,p,1.004,true,secondary,true,p)==1,"outlier");
        }
        Check(Align(1,p,1.001,true,true,true,0)==1.001,"selected output");
        Check(Align(1,p,1.001,true,false,true,0)==1,"early return");
        Check(Align(1,p,1.001,true,false,true,2*p)==1,"stalled wait");
        foreach(double initial in new[]{-.90,-.54,-.31,.35,.60})
            foreach(int ppm in new[]{-50,50})Reacquire(initial,ppm);
        Console.WriteLine("PASS 10 shifted startup/recovery phase traces");
        double peak=0;int cases=0;
        foreach(double hz in new[]{59.94,60,119.88,119.997,120,144,165,240})
        foreach(int div in new[]{1,2,4})
        foreach(int ppm in new[]{-50,50})
        foreach(bool jitter in new[]{false,true}){
            peak=Math.Max(peak,Exercise(hz,div,ppm,jitter)); cases++;
        }
        Console.WriteLine("PASS phase: {0} simulated 30 minute traces, +/-50 ppm, peak error {1:P3} of a frame",cases,peak);
        return 0;
    }
}
