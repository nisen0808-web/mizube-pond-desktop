// Device lifetime belongs to the detached desktop, not to the saver lease.
// The caller is single threaded. A hidden edge between polls restarts the interval.
internal static class DetachedSleep25 {
    internal static bool Due(ref double deadline,double now,double delay,
                             bool detached,bool hidden) {
        if(!detached || !hidden) {
            if(deadline!=0)deadline=0;
            return false;
        }
        if(deadline==0)deadline=now+delay;
        return now>=deadline;
    }
}
