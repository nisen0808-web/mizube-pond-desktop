// Re-read session state only for a lingering lock/disconnect. This
            // cannot infer a display-on event from battery information.
            if(darkIdle27 && power!=null && power.Hidden && !power.Changed &&
               now>=sessionCheck27){
                sessionCheck27=now+30;
                power.RecheckSession27();
            }
