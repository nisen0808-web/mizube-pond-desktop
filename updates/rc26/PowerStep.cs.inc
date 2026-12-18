// No periodic battery query is needed without a device on a
            // subscribed desktop. Never suppress a delivered state change.
            bool dormant26=yielding && !preview && layer==null && renderer==null &&
                           power!=null && power.SaverSignalsReady26;
            bool surveyed26=false;
            if(power!=null && (power.Changed || (!dormant26 && now>=powerPoll))){
                if(power.Changed){
                    poll=0;
                    if(yielding)leasePoll=0;
                }
                power.Survey();powerPoll=now+.8;surveyed26=true;
            }
            if(YieldToSaver(now)){
                if(saverMayRest26 && !preview && renderer==null && layer==null &&
                   power!=null && power.Hidden && power.SaverSignalsReady26 &&
                   !power.Changed && !waking && !replacement.Pending &&
                   SaverRest26.Wait(stop))return;
                clock.Rest(.25);return;
            }
            // The saver just left. Refresh before any hidden/restore decision.
            if(dormant26 && !surveyed26){
                power.Survey();powerPoll=now+.8;
            }
            ExpireInterrupted(now);
            if(power!=null && power.Hidden){
                if(releaseAt>0 || (renderer!=null && renderer.WindowDecodePending))PauseReload();
                Suspend(true);Hold(now,.25);return;
            }
