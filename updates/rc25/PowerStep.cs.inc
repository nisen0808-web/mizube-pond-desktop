// Keep session and power information current while a saver owns the lease.
            if(power!=null && (power.Changed || now>=powerPoll)){
                if(power.Changed)poll=0;
                power.Survey();powerPoll=now+.8;
            }
            if(YieldToSaver(now)){clock.Rest(.25);return;}
            ExpireInterrupted(now);
            if(power!=null && power.Hidden){
                if(releaseAt>0 || (renderer!=null && renderer.WindowDecodePending))PauseReload();
                Suspend(true);Hold(now,.25);return;
            }
