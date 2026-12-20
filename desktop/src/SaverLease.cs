using System;
using System.Threading;

// A process can exit without notifying the other desktop. Kernel objects
// disappear on last close, so neither side can leave a persistent pause flag.
internal sealed class SaverLease : IDisposable {
    readonly string saverName,drawingName,signalKey,wakeName68;
    EventWaitHandle saver,drawing,wake68;
    internal SaverLease(string key){
        signalKey=key;saverName=key+".saver";drawingName=key+".drawing";wakeName68=key+".prepare68";
    }
    static bool Exists(string name){
        EventWaitHandle h;
        if(!EventWaitHandle.TryOpenExisting(name,out h))return false;
        h.Dispose();return true;
    }
    internal bool SaverPresent(){return Exists(saverName);}
    internal bool DrawingPresent(){return Exists(drawingName);}
    internal bool TrySaver(){
        if(saver!=null)return true;
        bool first;
        var handle=new EventWaitHandle(false,EventResetMode.ManualReset,saverName,out first);
        if(!first){handle.Dispose();return false;}
        saver=handle;
        // A hint only. Never use a signal to decide who may draw. An older
        // desktop or a pre-existing listener still works via the timed poll.
        try{
            var listener=new EventWaitHandle(false,EventResetMode.AutoReset,wakeName68,out first);
            if(first)wake68=listener;else listener.Dispose();
        }catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
        IdleSignals60.Notify(signalKey);return true;
    }
    internal bool Wait68(uint ms){return SaverRest26.WaitIdle31(wake68,ms);}
    // Called under SaverShow's publication lock, before lease disposal.
    internal void Prepared68(){if(wake68!=null)wake68.Set();}
    internal bool TryDrawing(){
        if(drawing==null)drawing=new EventWaitHandle(false,EventResetMode.ManualReset,drawingName);
        // Register BEFORE checking the saver to cover two simultaneous starts.
        if(!SaverPresent())return true;
        LeaveDrawing();return false;
    }
    internal void LeaveDrawing(){
        if(drawing==null)return;
        drawing.Dispose();drawing=null;
        // Signal *after* the last drawing handle is closed. The saver
        // rechecks DrawingPresent on wake, even across a desktop restart.
        try{
            EventWaitHandle h;
            if(EventWaitHandle.TryOpenExisting(wakeName68,out h))using(h)h.Set();
        }catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
    }
    public void Dispose(){
        LeaveDrawing();
        if(wake68!=null){wake68.Dispose();wake68=null;}
        if(saver!=null){saver.Dispose();saver=null;IdleSignals60.Notify(signalKey);}
    }
}
