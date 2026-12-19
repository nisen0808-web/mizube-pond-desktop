using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// This test process has no window, browser, desktop bindings or real release hash.
internal static class Fixture {
    static int Main(string[] args) {
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string root=Path.GetFullPath(Path.Combine(dir,".."));
        string id;
        using(var sha=SHA256.Create())id=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToUpperInvariant()))).Replace("-","").Substring(0,20);
        string key=args[0]+id;
        bool owner;
        using(var mutex=new Mutex(true,key+"-host",out owner))
        using(var flag=new EventWaitHandle(false,EventResetMode.ManualReset,key+"-ready"))
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,key+"-stop"))
        using(var finish=new EventWaitHandle(false,EventResetMode.ManualReset,key+"-fixture-cleanup")) {
            if(!owner)return 2;
            flag.Set();
            for(int j=0;j<1600;j++) {
                if(finish.WaitOne(25))break;
                if(args.Length==1&&stop.WaitOne(0)) {File.WriteAllText(Path.Combine(dir,"graceful.txt"),"stop-event");break;}
            }
            flag.Reset();
            return 0;
        }
    }
}
