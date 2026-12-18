// When the desktop has no device, the saver need not coordinate
        // with it. Keep drawing unowned until visibility actually returns.
        bool darkIdle27;
        double sessionCheck27;
        bool HoldDark27(double now){
            if(!preview && desktopLease!=null && stop!=null && power!=null &&
               power.Hidden && power.SaverSignalsReady26 && !power.Changed &&
               renderer==null && layer==null && !waking && !replacement.Pending){
                if(!darkIdle27){
                    Suspend(true);
                    desktopLease.LeaveDrawing();
                    yielding=true;
                    saverMayRest26=false;
                    darkIdle27=true;
                    sessionCheck27=now+30;
                }
                // The normal Step entry tests the manual-reset stop event.
                // WM_POWERBROADCAST and WTS notifications also interrupt this wait.
                if(!SaverRest26.WaitDark27(stop))clock.Rest(.25);
                return true;
            }
            if(darkIdle27){
                if(desktopLease==null){clock.Rest(.25);return true;}
                // Never restore based on the old ownership or poll deadline.
                // Force the ordinary TryDrawing handshake on this very step.
                darkIdle27=false;yielding=true;leasePoll=0;poll=0;
            }
            return false;
        }
