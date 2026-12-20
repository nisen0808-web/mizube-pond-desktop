using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Standalone lease test. Only per-run keys are opened, never the live
// desktop, and no renderer, saver window or installed settings are needed.
static class Saver68 {
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("FAIL RC68 "+name);
    }
    static void Consume(SaverLease saver,EventWaitHandle probe){
        Check(saver.Wait68(0) && !probe.WaitOne(0),"notification consumed");
    }
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static void Cancelled(string file,string key){
        var assembly=Assembly.LoadFrom(Path.GetFullPath(file));
        var lease=assembly.GetType("SaverLease",true);
        var show=assembly.GetType("Host+SaverShow",true);
        using(var token=(IDisposable)Activator.CreateInstance(lease,F,null,new object[]{key},null)){
            Check((bool)lease.GetMethod("TrySaver",F).Invoke(token,null),"test lease");
            using(var probe=EventWaitHandle.OpenExisting(key+".prepare68")){
                var runner=(IDisposable)Activator.CreateInstance(show,F,null,new object[]{token},null);
                var work=show.GetField("work53",F).GetValue(runner);
                var prepare=show.GetMethod("Prepare",F);
                object size=Activator.CreateInstance(prepare.GetParameters()[0].ParameterType);
                // Enter Prepare with a stale ticket so no GPU can be created.
                // The worker must release its slot and wake an existing show.
                object[] ticket={0};
                using(runner){
                    Check((bool)work.GetType().GetMethod("Start",F).Invoke(work,ticket),"worker start");
                    work.GetType().GetMethod("Cancel",F).Invoke(work,null);
                    prepare.Invoke(runner,new object[]{size,ticket[0]});
                    Check(probe.WaitOne(0) && show.GetField("ready",F).GetValue(runner)==null,"cancelled wake");
                    Check((bool)work.GetType().GetMethod("Start",F).Invoke(work,ticket),"slot reused");
                }
                // Exit invalidates the second ticket before lease disposal.
                prepare.Invoke(runner,new object[]{size,ticket[0]});
                Check(!probe.WaitOne(0) && !(bool)work.GetType().GetField("busy",F).GetValue(work),"quiet late completion");
            }
        }
        Console.WriteLine("PASS RC68 actual saver cancellation, slot reuse and shutdown before completion");
    }
    [STAThread] static void Main(string[] args){
        string key=@"Local\Mizube.Saver68."+Guid.NewGuid().ToString("N");
        string name=key+".prepare68";
        using(var desk=new SaverLease(key)){
            for(int i=0;i<128;i++){
                Check(desk.TryDrawing(),"desktop ownership");
                using(var saver=new SaverLease(key)){
                    Check(saver.TrySaver() && saver.DrawingPresent(),"lease before release");
                    using(var probe=EventWaitHandle.OpenExisting(name)){
                        Check(!probe.WaitOne(0),"new listener not signalled");
                        saver.Prepared68();
                        Consume(saver,probe);
                        Check(saver.DrawingPresent(),"hint cannot grant ownership");
                        desk.LeaveDrawing();
                        Check(probe.WaitOne(0) && !saver.DrawingPresent(),"notify on release");
                        desk.LeaveDrawing();
                        Check(!probe.WaitOne(0),"no repeat notice");
                        Check(!desk.TryDrawing() && probe.WaitOne(0),"no double ownership");
                        saver.Prepared68();saver.Prepared68();
                        Check(probe.WaitOne(0) && !probe.WaitOne(0),"coalesced completion");
                        if(i==0){
                            using(var done=new ManualResetEvent(false)){
                                var sw=Stopwatch.StartNew();
                                Check(ThreadPool.QueueUserWorkItem(delegate{
                                    Thread.Sleep(20);lock(saver){saver.Prepared68();done.Set();}
                                }),"worker queued");
                                do{
                                    Check(saver.Wait68(3000),"worker listener");
                                    Application.DoEvents();
                                    lock(saver){if(done.WaitOne(0))break;}
                                }while(sw.ElapsedMilliseconds<2500);
                                Check(done.WaitOne(0) && sw.ElapsedMilliseconds<2500,"early wake");
                                Consume(saver,probe);
                                Console.WriteLine("PASS RC68 worker wake with 20 ms test delay, elapsedMs="+sw.ElapsedMilliseconds);
                            }
                        }
                    }
                }
                EventWaitHandle stale;
                Check(!EventWaitHandle.TryOpenExisting(name,out stale),"listener released");
            }
            using(var blocker=new EventWaitHandle(false,EventResetMode.ManualReset,name))
            using(var saver=new SaverLease(key)){
                Check(desk.TryDrawing() && saver.TrySaver() && !saver.Wait68(0),"listener collision fallback");
                desk.LeaveDrawing();
                Check(!saver.DrawingPresent() && !desk.TryDrawing(),"fallback ownership");
                saver.Prepared68();
            }
            Check(desk.TryDrawing(),"restored");
        }
        Console.WriteLine("PASS RC68 128 lease handoffs, coalescing, listener cleanup, fallback and exclusion");
        if(args.Length==1)Cancelled(args[0],key);
    }
}
