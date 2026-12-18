using System;

// No HWND or GPU required. These are elapsed seconds, not wall clock time.
static class DetachedSleepTest25 {
    static double deadline;
    static int assertions;
    static void Expect(double now,bool parked,bool hidden,double until,bool due){
        bool actual=DetachedSleep25.Due(ref deadline,now,30,parked,hidden);
        if(actual!=due || deadline!=until)
            throw new InvalidOperationException("at "+now+": due="+actual+" deadline="+deadline);
        ++assertions;
    }
    static void Main(){
        Expect(0,false,true,0,false);
        Expect(1,true,false,0,false);
        Expect(2,true,true,32,false);
        Expect(3,true,true,32,false);   // lease returned while still dark
        Expect(18,true,true,32,false);  // second saver, same parked device
        Expect(31.999,true,true,32,false);
        Expect(32,true,true,32,true);
        Expect(32.25,false,true,0,false);
        Expect(35,true,true,65,false);
        Expect(64.999,true,false,0,false);
        Expect(65,true,true,95,false);
        Expect(67,false,true,0,false); // stale renderer discarded
        Expect(90,true,true,120,false);
        Expect(150,true,true,120,true); // elapsed time jumps over the deadline
        Expect(151,false,false,0,false);
        Console.WriteLine("PASS detached desktop timer: "+assertions);
    }
}
