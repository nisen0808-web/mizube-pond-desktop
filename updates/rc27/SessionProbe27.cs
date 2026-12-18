using System;
using System.Runtime.Serialization;

// Exercise production message handling and the new session recheck gate.
// The test generator substitutes only the native WTS snapshot reader.
static class SessionProbe27 {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Main(){
        var p=(DesktopPower)FormatterServices.GetUninitializedObject(typeof(DesktopPower));
        GC.SuppressFinalize(p);
        p.RecheckSession27();
        Check(p.TestReads==0,"polled while visible");
        p.Display(0);p.Session(7);p.Session(4);
        p.RecheckSession27();
        Check(p.TestReads==0 && p.Hidden,"lock overrode physical display");
        p.Display(1);p.TestSnapshot=1;p.RecheckSession27();
        Check(p.TestReads==1 && p.Hidden,"premature recovery on disconnect");
        p.TestSnapshot=-1;p.RecheckSession27();
        Check(p.TestReads==2 && p.Hidden,"invalid snapshot restored desktop");
        p.TestSnapshot=0;p.RecheckSession27();
        Check(p.TestReads==3 && !p.Hidden,"missed reconnect");
        p.Session(7);p.RecheckSession27();
        Check(p.TestReads==4 && !p.Hidden,"missed unlock");
        p.Session(7);p.TestSuspended=true;p.RecheckSession27();
        Check(p.TestReads==4 && p.Hidden,"cleared sleep");
        p.TestSuspended=false;p.RecheckSession27();
        Check(p.TestReads==5 && !p.Hidden,"resume");
        Console.WriteLine("PASS WTS gate: off, sleep, lock, invalid snapshot, missed unlock/reconnect");
    }
}
