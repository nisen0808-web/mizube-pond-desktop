using System;
using System.Threading;

// A process can exit without notifying the other desktop. Kernel objects
// disappear on last close, so neither side can leave a persistent pause flag.
internal sealed class SaverLease : IDisposable {
    readonly string saverName,drawingName,signalKey;
    EventWaitHandle saver,drawing;
    internal SaverLease(string key){
        signalKey=key;saverName=key+".saver";drawingName=key+".drawing";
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
        saver=handle;IdleSignals60.Notify(signalKey);return true;
    }
    internal bool TryDrawing(){
        if(drawing==null)drawing=new EventWaitHandle(false,EventResetMode.ManualReset,drawingName);
        // Register BEFORE checking the saver to cover two simultaneous starts.
        if(!SaverPresent())return true;
        LeaveDrawing();return false;
    }
    internal void LeaveDrawing(){
        if(drawing!=null){drawing.Dispose();drawing=null;}
    }
    public void Dispose(){
        LeaveDrawing();
        if(saver!=null){saver.Dispose();saver=null;IdleSignals60.Notify(signalKey);}
    }
}
