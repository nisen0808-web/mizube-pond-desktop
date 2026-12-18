    // All reads and power notifications run on the desktop STA. Keep
    // session/registration checks eager. Collapse only periodic battery reads
    // while nobody needs a frame limit. Never retry a failed call per frame.
    int limit29;
    bool sampled29,limitDue29;
    public int Limit {
        get{
            if(limitDue29)ReadLimit29();
            return limit29;
        }
        private set{limit29=value;}
    }
    void ReadLimit29(){
        limitDue29=false;
        sampled29=true;
        PowerStatus s;
        if(GetSystemPowerStatus(out s))Limit=BatteryLimit(s.ac,s.saver);
    }