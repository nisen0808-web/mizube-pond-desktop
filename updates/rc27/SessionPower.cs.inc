// A session notification can be lost while the machine is suspended.
    // Reuse the WTS state reader. Never clear a physical display blocker here.
    internal void RecheckSession27(){
        if(!off && !sleeping && (locked || disconnected))ReadInitialLock();
    }
