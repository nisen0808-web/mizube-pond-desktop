bool YieldToSaver(double now){
            if(desktopLease==null)return false;
            if(now>=leasePoll){
                leasePoll=now+.25;
                if(desktopLease.SaverPresent()){
                    if(!yielding){
                        Suspend(true);
                        // Re-entry while continuously hidden can find exactly the
                        // same empty device. A partial refill must still be dropped.
                        if(saverSleepUntil==0 || power==null || !power.Hidden ||
                           layer!=null || renderer==null || !renderer.Parked ||
                           renderer.PoolLoading || waking || replacement.Pending)
                            LeaveForSaver();
                        yielding=true;
                    }
                    if(!replacement.Busy)desktopLease.LeaveDrawing();
                }else if(yielding && !replacement.Busy && desktopLease.TryDrawing()){
                    yielding=false;
                    poll=retry=0;
                    dirty=true;
                }
            }
            // A saver can leave long before the display or session returns.
            // A second saver does not restart the same hidden interval.
            // Do not poll the worker or power state on ordinary frames.
            if(layer==null || saverSleepUntil!=0){
                bool parked=layer==null && renderer!=null && renderer.Parked;
                if(DetachedSleep25.Due(ref saverSleepUntil,now,ParkDelay,parked,
                                        power!=null && power.Hidden) && !waking && !replacement.Busy)
                    Release();
            }
            return yielding;
        }
